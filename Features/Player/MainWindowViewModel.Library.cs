using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.Data.Sqlite;

using Tsuki.Core.Audio;
using Tsuki.Core.Library;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindowViewModel
{
    private readonly ConcurrentDictionary<MusicTrack, byte> _durationJobs = new();
    private readonly List<MusicTrack> _shuffleHistory = [];
    private readonly HashSet<MusicTrack> _shufflePlayedTracks = [];
    private int _shuffleHistoryIndex = -1;
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Reliability",
        "CA2213:Disposable fields should be disposed",
        Justification = "The background workers are canceled during VM shutdown; disposing the semaphore can race with workers releasing it.")]
    private readonly SemaphoreSlim _durationWorkers = new(2, 2);

    private void StartDurationResolution(MusicTrack[] tracks, int folderLoadVersion)
    {
        if (_durationResolver is null || Volatile.Read(ref _disposed) != 0) return;
        var source = new CancellationTokenSource();
        _durationResolutionCts = source;
        _ = ResolveFolderDurationsAsync(tracks, folderLoadVersion, source.Token);
    }

    private async Task ResolveFolderDurationsAsync(MusicTrack[] tracks, int folderLoadVersion, CancellationToken token)
    {
        foreach (var track in tracks)
        {
            if (token.IsCancellationRequested) return;
            await ResolveTrackDurationAsync(track, folderLoadVersion, token).ConfigureAwait(false);
        }
    }

    private async Task ResolveTrackDurationAsync(MusicTrack track, int folderLoadVersion, CancellationToken token)
    {
        if (_durationResolver is null || track.Duration is not null || !_durationJobs.TryAdd(track, 0)) return;
        try
        {
            await _durationWorkers.WaitAsync(token).ConfigureAwait(false);
            try
            {
                var duration = await _durationResolver.ResolveAsync(track.FilePath, token).ConfigureAwait(false);
                if (duration is not { } value || token.IsCancellationRequested) return;
                if (!TrackDurationValidator.IsPlausible(track.FilePath, value)) return;
                var info = new FileInfo(track.FilePath);
                if (!info.Exists) return;
                if (_durationCache is not null)
                {
                    try
                    {
                        await _durationCache.SetDurationAsync(track.FilePath, info.Length, info.LastWriteTimeUtc.Ticks, value).ConfigureAwait(false);
                    }
                    catch (SqliteException)
                    {
                        // Keep the resolved duration visible even if persistence is unavailable.
                    }
                }
                _mainThreadDispatcher.Post(() =>
                {
                    if (Volatile.Read(ref _disposed) == 0 && !token.IsCancellationRequested && folderLoadVersion == Volatile.Read(ref _folderLoadVersion))
                        track.Duration = value;
                });
            }
            finally { _ = _durationWorkers.Release(); }
        }
        catch (OperationCanceledException) { }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (SqliteException) { }
        finally { _ = _durationJobs.TryRemove(track, out _); }
    }

    private void ScheduleVisibleTracksRefresh()
    {
        if (Volatile.Read(ref _disposed) != 0)
            return;

        _searchDebouncer.Schedule(() =>
        {
            if (Volatile.Read(ref _disposed) == 0)
                RefreshVisibleTracks();
        });
    }

    private void RefreshVisibleTracks()
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            VisibleTracks.ReplaceAll(_tracks);
            return;
        }

        var matches = new List<MusicTrack>();
        foreach (var track in _tracks)
        {
            if (MatchesSearch(track))
                matches.Add(track);
        }

        VisibleTracks.ReplaceAll(matches);
    }

    private bool MatchesSearch(MusicTrack track)
    {
        return track.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
               track.DisplayName.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
               track.Artist.Contains(SearchText, StringComparison.OrdinalIgnoreCase);
    }

    private async Task MoveTrackAsync(int offset)
    {
        if (VisibleTracks.Count == 0)
            return;

        var nextTrack = IsShuffleEnabled
            ? SelectShuffleTrack(offset)
            : SelectSequentialTrack(offset);

        if (nextTrack is null)
            return;

        SelectedTrack = nextTrack;
        await StartTrackAsync(_currentTrackIndex).ConfigureAwait(true);
    }

    private MusicTrack SelectSequentialTrack(int offset)
    {
        var visibleIndex = _currentTrackIndex >= 0 && _currentTrackIndex < _tracks.Count
            ? VisibleTracks.IndexOf(_tracks[_currentTrackIndex])
            : -1;

        var nextVisibleIndex = visibleIndex < 0
            ? (offset < 0 ? VisibleTracks.Count - 1 : 0)
            : (visibleIndex + offset + VisibleTracks.Count) % VisibleTracks.Count;

        return VisibleTracks[nextVisibleIndex];
    }

    private MusicTrack? SelectShuffleTrack(int offset)
    {
        if (VisibleTracks.Count == 1)
            return VisibleTracks[0];

        var currentTrack = _currentTrackIndex >= 0 && _currentTrackIndex < _tracks.Count
            ? _tracks[_currentTrackIndex]
            : null;

        var step = offset < 0 ? -1 : 1;
        if (TryStepShuffleHistory(step, currentTrack) is { } historyTrack)
            return historyTrack;

        if (step < 0)
            return PickRandomVisibleTrack(currentTrack, excludePlayed: false);

        if (currentTrack is not null)
        {
            if (_shuffleHistory.Count == 0)
                _shuffleHistory.Add(currentTrack);

            _ = _shufflePlayedTracks.Add(currentTrack);
        }

        var nextTrack = PickRandomVisibleTrack(currentTrack, excludePlayed: true);
        _ = _shufflePlayedTracks.Add(nextTrack);
        _shuffleHistory.Add(nextTrack);
        _shuffleHistoryIndex = _shuffleHistory.Count - 1;
        return nextTrack;
    }

    private MusicTrack? TryStepShuffleHistory(int step, MusicTrack? currentTrack)
    {
        while (_shuffleHistoryIndex + step is var nextIndex && nextIndex >= 0 && nextIndex < _shuffleHistory.Count)
        {
            _shuffleHistoryIndex = nextIndex;
            var candidate = _shuffleHistory[nextIndex];
            if (!ReferenceEquals(candidate, currentTrack) && VisibleTracks.Contains(candidate))
                return candidate;
        }

        return null;
    }

    private MusicTrack PickRandomVisibleTrack(MusicTrack? currentTrack, bool excludePlayed)
    {
        var candidates = new List<MusicTrack>(VisibleTracks.Count);
        foreach (var track in VisibleTracks)
        {
            if (!ReferenceEquals(track, currentTrack) && (!excludePlayed || !_shufflePlayedTracks.Contains(track)))
                candidates.Add(track);
        }

        if (candidates.Count > 0)
            return candidates[_nextRandomIndex(candidates.Count)];

        if (excludePlayed)
        {
            _shufflePlayedTracks.Clear();
            if (currentTrack is not null)
                _ = _shufflePlayedTracks.Add(currentTrack);

            return PickRandomVisibleTrack(currentTrack, excludePlayed: false);
        }

        return VisibleTracks[0];
    }

    private void ResetShuffleState()
    {
        _shuffleHistory.Clear();
        _shufflePlayedTracks.Clear();
        _shuffleHistoryIndex = -1;
    }
}