using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Tsuki.Core.Audio;
using Tsuki.Core.Library;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindowViewModel
{
    private MusicTrack? _playingTrack;

    private async Task StartTrackAsync(int index)
    {
        CancelPendingSeek();
        var track = Tracks[index];
        var requestVersion = Interlocked.Increment(ref _playRequestVersion);
        NowPlayingTrack = track;
        PlaybackStatus = FormatPlaybackStatus("Loading", track.Name);

        await _playbackSemaphore.WaitAsync(CancellationToken.None).ConfigureAwait(true);
        try
        {
            if (requestVersion != Volatile.Read(ref _playRequestVersion))
                return;

            var started = await Task.Run(() => _musicPlayer.Play(track.FilePath, track.Duration), CancellationToken.None).ConfigureAwait(true);
            if (requestVersion != Volatile.Read(ref _playRequestVersion))
                return;

            if (!started)
            {
                _loadedTrackIndex = -1;
                ClearPlayingTrack();
                NowPlayingTrack = null;
                IsPlaying = false;
                PlaybackStatus = TruncateStatus($"Could not play {track.Name}");
                return;
            }

            _loadedTrackIndex = index;
            SetPlayingTrack(track);
            UpdateTrackDurationAfterPlayback(track);
            IsPlaying = true;
            PlaybackStatus = FormatPlaybackStatus("Playing", track.Name);
        }
        catch (Exception exception) when (exception is IOException
                                           or UnauthorizedAccessException
                                           or InvalidOperationException
                                           or ArgumentException
                                           or NotSupportedException)
        {
            if (requestVersion != Volatile.Read(ref _playRequestVersion))
                return;

            _loadedTrackIndex = -1;
            ClearPlayingTrack();
            NowPlayingTrack = null;
            IsPlaying = false;
            PlaybackStatus = TruncateStatus($"Could not play {track.Name}: {exception.Message}");
        }
        finally
        {
            _ = _playbackSemaphore.Release();
        }
    }

    private void UpdateTrackDurationAfterPlayback(MusicTrack track)
    {
        if (TrackDurationValidator.IsPlausible(track.FilePath, _musicPlayer.Duration)
            && track.Duration != _musicPlayer.Duration)
        {
            track.Duration = _musicPlayer.Duration;
            _ = CacheTrackDurationAsync(track, _musicPlayer.Duration);
        }
    }

    private async Task CacheTrackDurationAsync(MusicTrack track, TimeSpan duration)
    {
        if (_durationCache is null) return;
        try
        {
            var info = new FileInfo(track.FilePath);
            if (info.Exists)
                await _durationCache.SetDurationAsync(track.FilePath, info.Length, info.LastWriteTimeUtc.Ticks, duration).ConfigureAwait(false);
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        catch (Microsoft.Data.Sqlite.SqliteException) { }
    }

    private static string GetPlaybackBadge(string status)
    {
        return status switch
        {
            var value when value.StartsWith("Playing:", StringComparison.Ordinal) => "Playing",
            var value when value.StartsWith("Paused:", StringComparison.Ordinal) => "Paused",
            var value when value.StartsWith("Loading:", StringComparison.Ordinal) => "Loading",
            var value when value.StartsWith("Could not", StringComparison.Ordinal) => "Error",
            "No supported music files found" => "Empty",
            "Choose a folder to load music" or "Load a folder with supported music files first" => "No folder",
            _ => "Ready",
        };
    }

    private static string FormatPlaybackStatus(string prefix, string trackName)
    {
        return TruncateStatus($"{prefix}: {trackName}");
    }

    private static string TruncateStatus(string status)
    {
        const int maximumLength = 70;
        return status.Length <= maximumLength
            ? status
            : $"{status[..(maximumLength - 3)]}...";
    }

    private void PausePlayback()
    {
        _musicPlayer.Pause();
        IsPlaying = false;
        PlaybackStatus = FormatPlaybackStatus("Paused", Tracks[_loadedTrackIndex].Name);
    }

    private void ResumePlayback()
    {
        _musicPlayer.Resume();
        IsPlaying = true;
        PlaybackStatus = FormatPlaybackStatus("Playing", Tracks[_loadedTrackIndex].Name);
    }

    private void SetPlayingTrack(MusicTrack track)
    {
        ClearPlayingTrack();
        _playingTrack = track;
        track.IsPlaying = true;
    }

    private void ClearPlayingTrack()
    {
        if (_playingTrack is { } track)
        {
            track.IsPlaying = false;
            _playingTrack = null;
        }
    }

    private void MusicPlayer_EndReached(object? sender, EventArgs e)
    {
        _mainThreadDispatcher.Post(() =>
        {
            if (_loadedTrackIndex == _currentTrackIndex)
                _ = MoveTrackAsync(1);
        });
    }
}