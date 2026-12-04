using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Tsuki.Core.Library;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindowViewModel
{
    private async Task StartTrackAsync(int index)
    {
        var track = Tracks[index];
        var requestVersion = Interlocked.Increment(ref _playRequestVersion);
        NowPlayingTrack = track;
        PlaybackStatus = FormatPlaybackStatus("Loading", track.Name);

        await _playbackSemaphore.WaitAsync().ConfigureAwait(true);
        try
        {
            if (requestVersion != Volatile.Read(ref _playRequestVersion))
            {
                return;
            }

            var started = await Task.Run(() => _musicPlayer.Play(track.FilePath)).ConfigureAwait(true);
            if (requestVersion != Volatile.Read(ref _playRequestVersion))
            {
                return;
            }

            if (!started)
            {
                _loadedTrackIndex = -1;
                ClearPlayingTrack();
                NowPlayingTrack = null;
                PlayButtonText = "Play";
                PlaybackStatus = TruncateStatus($"Could not play {track.Name}");
                return;
            }

            _loadedTrackIndex = index;
            SetPlayingTrack(track);
            PlayButtonText = "Pause";
            PlaybackStatus = FormatPlaybackStatus("Playing", track.Name);
        }
        catch (Exception exception) when (exception is IOException
                                           or UnauthorizedAccessException
                                           or InvalidOperationException
                                           or ArgumentException
                                           or NotSupportedException)
        {
            if (requestVersion != Volatile.Read(ref _playRequestVersion))
            {
                return;
            }

            _loadedTrackIndex = -1;
            ClearPlayingTrack();
            NowPlayingTrack = null;
            PlayButtonText = "Play";
            PlaybackStatus = TruncateStatus($"Could not play {track.Name}: {exception.Message}");
        }
        finally
        {
            _ = _playbackSemaphore.Release();
        }
    }

    private static string GetPlaybackBadge(string status)
    {
        return status switch
        {
            var value when value.StartsWith("Playing:", StringComparison.Ordinal) => "Playing",
            var value when value.StartsWith("Paused:", StringComparison.Ordinal) => "Paused",
            var value when value.StartsWith("Loading:", StringComparison.Ordinal) => "Loading",
            _ => status,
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

    private void SetPlayingTrack(MusicTrack track)
    {
        ClearPlayingTrack();
        track.IsPlaying = true;
    }

    private void ClearPlayingTrack()
    {
        foreach (var track in Tracks)
        {
            track.IsPlaying = false;
        }
    }

    private void MusicPlayer_EndReached(object? sender, EventArgs e)
    {
        _mainThreadDispatcher.Post(() =>
        {
            if (_loadedTrackIndex == _currentTrackIndex)
            {
                _ = MoveTrackAsync(1);
            }
        });
    }
}
