using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Concurrent;
using System.IO;

using Microsoft.Data.Sqlite;

using Tsuki.Core.Audio;
using Tsuki.Core.Library;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindowViewModel
{
    private readonly ConcurrentDictionary<MusicTrack, byte> _durationJobs = new();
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
        finally { _durationJobs.TryRemove(track, out _); }
    }

    private void ScheduleVisibleTracksRefresh()
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        _searchDebouncer.Schedule(() =>
        {
            if (Volatile.Read(ref _disposed) == 0)
            {
                RefreshVisibleTracks();
            }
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
            {
                matches.Add(track);
            }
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
        {
            return;
        }

        var visibleIndex = _currentTrackIndex >= 0 && _currentTrackIndex < _tracks.Count
            ? VisibleTracks.IndexOf(_tracks[_currentTrackIndex])
            : -1;

        var nextVisibleIndex = visibleIndex < 0
            ? (offset < 0 ? VisibleTracks.Count - 1 : 0)
            : (visibleIndex + offset + VisibleTracks.Count) % VisibleTracks.Count;

        var nextTrack = VisibleTracks[nextVisibleIndex];
        SelectedTrack = nextTrack;
        await StartTrackAsync(_currentTrackIndex).ConfigureAwait(true);
    }
}
