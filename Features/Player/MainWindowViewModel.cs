using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Tsuki.Common.Threading;
using Tsuki.Core.Audio;
using Tsuki.Core.Library;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly IMusicLibrary _musicLibrary;
    private readonly IAudioPlayerService _musicPlayer;
    private readonly IMainThreadDispatcher _mainThreadDispatcher;
    private readonly SemaphoreSlim _playbackSemaphore = new(1, 1);
    private int _currentTrackIndex = -1;
    private int _loadedTrackIndex = -1;
    private int _playRequestVersion;
    private readonly Timer _positionTimer;
    private bool _isUpdatingPosition;

    public ObservableCollection<MusicTrack> Tracks { get; } = [];
    public ObservableCollection<MusicTrack> VisibleTracks { get; } = [];

    [ObservableProperty]
    private string _folderStatus = "No folder loaded";

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _playbackStatus = "Choose a folder to load music";

    [ObservableProperty]
    private string _storageStatus = string.Empty;

    [ObservableProperty]
    private string _playButtonText = "Play";

    [ObservableProperty]
    private bool _showPlayIcon = true;

    [ObservableProperty]
    private bool _showPauseIcon;

    [ObservableProperty]
    private bool _showVolumeIcon = true;

    [ObservableProperty]
    private bool _showMuteIcon;

    [ObservableProperty]
    private double _positionSeconds;

    [ObservableProperty]
    private double _durationSeconds;

    [ObservableProperty]
    private string _positionText = "0:00";

    [ObservableProperty]
    private string _durationText = "0:00";

    [ObservableProperty]
    private bool _isSeekEnabled;

    [ObservableProperty]
    private double _volume = 100;

    [ObservableProperty]
    private bool _isMuted;

    [ObservableProperty]
    private string _previousShortcut = "Ctrl+Left";

    [ObservableProperty]
    private string _playPauseShortcut = "Ctrl+P";

    [ObservableProperty]
    private string _nextShortcut = "Ctrl+Right";

    [ObservableProperty]
    private MusicTrack? _selectedTrack;

    public MainWindowViewModel(
        IMusicLibrary musicLibrary,
        IAudioPlayerService musicPlayer,
        IMainThreadDispatcher mainThreadDispatcher)
    {
        _musicLibrary = musicLibrary;
        _musicPlayer = musicPlayer;
        _mainThreadDispatcher = mainThreadDispatcher;
        _musicPlayer.EndReached += MusicPlayer_EndReached;
        _positionTimer = new Timer(
            callback: UpdatePosition,
            state: null,
            dueTime: TimeSpan.Zero,
            period: TimeSpan.FromMilliseconds(250));
    }

    public async Task<bool> LoadFolderAsync(string folderPath)
    {
        FolderStatus = "Scanning folder...";

        try
        {
            var files = await _musicLibrary.ScanAsync(folderPath).ConfigureAwait(true);

            _musicPlayer.Stop();
            ClearPlayingTrack();
            _loadedTrackIndex = -1;
            _currentTrackIndex = -1;
            SelectedTrack = null;
            Tracks.Clear();
            ResetPosition();

            foreach (var track in files)
            {
                Tracks.Add(track);
            }

            RefreshVisibleTracks();
            FolderStatus = folderPath;
            PlaybackStatus = files.Length == 0
                ? "No supported music files found"
                : "Select a track, then press Play";
            PlayButtonText = "Play";
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            FolderStatus = "Could not read folder";
            PlaybackStatus = exception.Message;
            return false;
        }
    }

    public void RestoreSelectedTrack(string? trackPath)
    {
        if (string.IsNullOrWhiteSpace(trackPath))
        {
            return;
        }

        var track = Tracks.FirstOrDefault(item =>
            string.Equals(item.FilePath, trackPath, StringComparison.OrdinalIgnoreCase));
        if (track is not null)
        {
            SelectedTrack = track;
        }
    }

    [RelayCommand]
    private async Task Previous()
    {
        await MoveTrackAsync(-1).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task Next()
    {
        await MoveTrackAsync(1).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task TogglePlay()
    {
        if (_currentTrackIndex < 0 && Tracks.Count > 0)
        {
            SelectedTrack = Tracks[0];
        }

        if (_currentTrackIndex < 0)
        {
            PlaybackStatus = "Load a folder with supported music files first";
            return;
        }

        if (_musicPlayer.IsPlaying && _loadedTrackIndex == _currentTrackIndex)
        {
            _musicPlayer.Pause();
            PlayButtonText = "Play";
            PlaybackStatus = FormatPlaybackStatus("Paused", Tracks[_currentTrackIndex].Name);
        }
        else if (_musicPlayer.IsPaused && _loadedTrackIndex == _currentTrackIndex)
        {
            _musicPlayer.Resume();
            PlayButtonText = "Pause";
            PlaybackStatus = FormatPlaybackStatus("Playing", Tracks[_currentTrackIndex].Name);
        }
        else
        {
            await StartTrackAsync(_currentTrackIndex).ConfigureAwait(true);
        }
    }

    [RelayCommand]
    private async Task ToggleTrack(MusicTrack? track)
    {
        if (track is null)
        {
            return;
        }

        SelectedTrack = track;
        await TogglePlay().ConfigureAwait(true);
    }

    partial void OnSelectedTrackChanged(MusicTrack? value)
    {
        if (value is not null)
        {
            _currentTrackIndex = Tracks.IndexOf(value);
        }
    }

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

    partial void OnSearchTextChanged(string value) => RefreshVisibleTracks();

    partial void OnPlayButtonTextChanged(string value)
    {
        ShowPlayIcon = string.Equals(value, "Play", StringComparison.Ordinal);
        ShowPauseIcon = !ShowPlayIcon;
    }

    [RelayCommand]
    private void ToggleMute()
    {
        IsMuted = !IsMuted;
    }

    partial void OnVolumeChanged(double value) => ApplyAudioVolume();

    partial void OnIsMutedChanged(bool value) => ApplyAudioVolume();

    private void ApplyAudioVolume()
    {
        _musicPlayer.Volume = IsMuted ? 0f : (float)Math.Clamp(Volume / 100d, 0d, 1d);
        var showMuted = IsMuted || Volume <= 0;
        ShowVolumeIcon = !showMuted;
        ShowMuteIcon = showMuted;
    }

    private async Task StartTrackAsync(int index)
    {
        var track = Tracks[index];
        var requestVersion = Interlocked.Increment(ref _playRequestVersion);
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
            PlayButtonText = "Play";
            PlaybackStatus = TruncateStatus($"Could not play {track.Name}: {exception.Message}");
        }
        finally
        {
            _ = _playbackSemaphore.Release();
        }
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

    public void Dispose()
    {
        _ = Interlocked.Increment(ref _playRequestVersion);
        _musicPlayer.EndReached -= MusicPlayer_EndReached;
        _positionTimer.Dispose();
        _musicPlayer.Stop();
        _ = DisposeMusicPlayerAsync();
        GC.SuppressFinalize(this);
    }

    private async Task DisposeMusicPlayerAsync()
    {
        await _playbackSemaphore.WaitAsync().ConfigureAwait(false);
        try
        {
            _musicPlayer.Dispose();
        }
        finally
        {
            _ = _playbackSemaphore.Release();
            _playbackSemaphore.Dispose();
        }
    }
}
