#if ENABLE_PLAYBACK_API
using System.Threading.Tasks;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindowViewModel
{
    internal bool IsApiPlaying => _musicPlayer.IsPlaying;

    internal bool IsApiPaused => _musicPlayer.IsPaused;

    internal async Task<bool> PlayFromApiAsync(int? trackIndex)
    {
        if (trackIndex.HasValue &&
            (uint)trackIndex.Value >= (uint)Tracks.Count)
        {
            return false;
        }

        if (trackIndex.HasValue)
        {
            SelectedTrack = Tracks[trackIndex.Value];
        }
        else if (_currentTrackIndex < 0 && Tracks.Count > 0)
        {
            SelectedTrack = Tracks[0];
        }

        if (_currentTrackIndex < 0)
        {
            return true;
        }

        if (_loadedTrackIndex == _currentTrackIndex)
        {
            if (_musicPlayer.IsPlaying)
            {
                return true;
            }

            if (_musicPlayer.IsPaused)
            {
                _musicPlayer.Resume();
                PlayButtonText = "Pause";
                PlaybackStatus = FormatPlaybackStatus("Playing", Tracks[_currentTrackIndex].Name);
                return true;
            }
        }

        await StartTrackAsync(_currentTrackIndex).ConfigureAwait(true);
        return true;
    }

    internal void PauseFromApi()
    {
        if (!_musicPlayer.IsPlaying || _loadedTrackIndex < 0)
        {
            return;
        }

        _musicPlayer.Pause();
        PlayButtonText = "Play";
        PlaybackStatus = FormatPlaybackStatus("Paused", Tracks[_loadedTrackIndex].Name);
    }

    internal Task NextFromApiAsync()
    {
        return MoveTrackAsync(1);
    }

    internal Task PreviousFromApiAsync()
    {
        return MoveTrackAsync(-1);
    }

    internal void SeekFromApi(double positionSeconds)
    {
        PositionSeconds = positionSeconds;
    }

    internal void SetVolumeFromApi(double volume)
    {
        Volume = volume * 100;
    }
}
#endif
