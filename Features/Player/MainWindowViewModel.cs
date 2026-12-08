using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Tsuki.Common.Collections;
using Tsuki.Common.Threading;
using Tsuki.Core.Audio;
using Tsuki.Core.Input;
using Tsuki.Core.Library;
using Tsuki.Core.Settings;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly IMusicLibrary _musicLibrary;
    private readonly IAudioPlayerService _musicPlayer;
    private readonly IMainThreadDispatcher _mainThreadDispatcher;
    private readonly ISettingsStore _settingsStore;
    private readonly IGlobalHotkeyService _globalHotkeyService;
    private readonly IStartupRegistrationService _startupRegistrationService;
    private readonly ITrackDurationCache? _durationCache;
    private readonly ITrackDurationResolver? _durationResolver;
    [SuppressMessage(
        "Reliability",
        "CA2213:Disposable fields should be disposed",
        Justification = "CancelDurationResolution atomically cancels and disposes this source during folder replacement and shutdown.")]
    private CancellationTokenSource? _durationResolutionCts;

    [SuppressMessage(
        "Reliability",
        "CA2213:Disposable fields should be disposed",
        Justification = "SemaphoreSlim owns no unmanaged resources, and disposing it can race with in-flight playback cleanup.")]
    private readonly SemaphoreSlim _playbackSemaphore = new(1, 1);

    private readonly SearchDebouncer _searchDebouncer;
    private readonly SearchDebouncer _seekDebouncer;
    private readonly Func<int, int> _nextRandomIndex;
    private readonly List<MusicTrack> _tracks = [];
    private readonly ReadOnlyCollection<MusicTrack> _tracksView;
    private int _currentTrackIndex = -1;
    private int _loadedTrackIndex = -1;
    private int _playRequestVersion;
    private int _folderLoadVersion;
    private int _disposed;
    private bool _isUpdatingPosition;
    private bool _isUserSeeking;
    private bool _isSeekPending;
    private bool _isApplyingPreferences;

    public IReadOnlyList<MusicTrack> Tracks => _tracksView;
    public BulkObservableCollection<MusicTrack> VisibleTracks { get; } = [];

    [ObservableProperty]
    private string _folderStatus = "No folder loaded";

    [ObservableProperty]
    private string _searchText = string.Empty;

    [ObservableProperty]
    private string _playbackStatus = "Choose a folder to load music";

    [ObservableProperty]
    private string _playbackBadge = "No folder";

    [ObservableProperty]
    private string _storageStatus = string.Empty;

    [ObservableProperty]
    private bool _isPlaying;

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
    private bool _isShuffleEnabled;

    [ObservableProperty]
    private bool _isLoopEnabled;

    [ObservableProperty]
    private string _previousShortcut = ShortcutSettings.DefaultPrevious;

    [ObservableProperty]
    private string _playPauseShortcut = ShortcutSettings.DefaultPlayPause;

    [ObservableProperty]
    private string _nextShortcut = ShortcutSettings.DefaultNext;

    [ObservableProperty]
    private MusicTrack? _selectedTrack;

    [ObservableProperty]
    private MusicTrack? _nowPlayingTrack;

    public string CurrentTrackDisplayName => NowPlayingTrack?.DisplayName ?? "Nothing playing";

    public bool HasSearchText => !string.IsNullOrEmpty(SearchText);

    public bool HasStorageStatus => !string.IsNullOrEmpty(StorageStatus);

    public MainWindowViewModel(
        IMusicLibrary musicLibrary,
        IAudioPlayerService musicPlayer,
        IMainThreadDispatcher mainThreadDispatcher,
        ISettingsStore settingsStore,
        IGlobalHotkeyService globalHotkeyService,
        ITrackDurationCache? durationCache = null,
        ITrackDurationResolver? durationResolver = null,
        Func<int, int>? nextRandomIndex = null,
        IStartupRegistrationService? startupRegistrationService = null)
    {
        _musicLibrary = musicLibrary;
        _musicPlayer = musicPlayer;
        _mainThreadDispatcher = mainThreadDispatcher;
        _settingsStore = settingsStore;
        _globalHotkeyService = globalHotkeyService;
        _startupRegistrationService = startupRegistrationService ?? new NoOpStartupRegistrationService();
        _durationCache = durationCache;
        _durationResolver = durationResolver;
        _nextRandomIndex = nextRandomIndex ?? RandomNumberGenerator.GetInt32;
        _searchDebouncer = new SearchDebouncer(
            mainThreadDispatcher,
            TimeSpan.FromMilliseconds(120));
        _seekDebouncer = new SearchDebouncer(
            mainThreadDispatcher,
            TimeSpan.FromMilliseconds(150));
        _tracksView = _tracks.AsReadOnly();
        _parsedPreviousShortcut = PlayerShortcut.Parse(PreviousShortcut);
        _parsedPlayPauseShortcut = PlayerShortcut.Parse(PlayPauseShortcut);
        _parsedNextShortcut = PlayerShortcut.Parse(NextShortcut);
        _musicPlayer.EndReached += MusicPlayer_EndReached;
        _musicPlayer.PositionChanged += MusicPlayer_PositionChanged;
    }

    public async Task<bool> LoadFolderAsync(string folderPath)
    {
        var folderLoadVersion = Interlocked.Increment(ref _folderLoadVersion);
        CancelDurationResolution();
        CancelPendingSeek();
        FolderStatus = "Scanning folder...";

        try
        {
            var files = await _musicLibrary.ScanAsync(folderPath).ConfigureAwait(true);
            if (folderLoadVersion != Volatile.Read(ref _folderLoadVersion)) return false;
            await LoadCachedDurationsAsync(files).ConfigureAwait(true);
            if (folderLoadVersion != Volatile.Read(ref _folderLoadVersion)) return false;

            _ = Interlocked.Increment(ref _playRequestVersion);
            await _playbackSemaphore.WaitAsync(CancellationToken.None).ConfigureAwait(true);
            try
            {
                _musicPlayer.Stop();
                ClearPlayingTrack();
                _loadedTrackIndex = -1;
                _currentTrackIndex = -1;
                SelectedTrack = null;
                NowPlayingTrack = null;
                _tracks.Clear();
                _tracks.AddRange(files);
                ResetShuffleState();
                ResetPosition();

                RefreshVisibleTracks();
                FolderStatus = folderPath;
                if (files.Length == 0)
                    SetPlaybackState("Empty", "No supported music files found");
                else
                    SetPlaybackState("Ready", "Select a track, then press Play");
                IsPlaying = false;
                StartDurationResolution(files, folderLoadVersion);
            }
            finally
            {
                _ = _playbackSemaphore.Release();
            }

            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            FolderStatus = "Could not read folder";
            SetPlaybackState("Error", exception.Message);
            return false;
        }
    }

    private async Task LoadCachedDurationsAsync(MusicTrack[] files)
    {
        if (_durationCache is null)
            return;

        try
        {
            var unresolvedPaths = files.Where(track => track.Duration is null)
                .Select(track => track.FilePath)
                .ToArray();
            if (unresolvedPaths.Length == 0)
                return;

            var cached = await _durationCache.GetDurationsAsync(unresolvedPaths).ConfigureAwait(true);
            foreach (var track in files)
            {
                if (track.Duration is null
                    && cached.TryGetValue(track.FilePath, out var duration)
                    && TrackDurationValidator.IsPlausible(track.FilePath, duration))
                {
                    track.Duration = duration;
                }
            }
        }
        catch (Microsoft.Data.Sqlite.SqliteException)
        {
            // Duration persistence is optional; the folder scan can still be displayed.
        }
    }

    public void RestoreSelectedTrack(string? trackPath)
    {
        if (string.IsNullOrWhiteSpace(trackPath))
            return;

        var track = _tracks.FirstOrDefault(item =>
            string.Equals(item.FilePath, trackPath, StringComparison.OrdinalIgnoreCase));
        if (track is not null)
            SelectedTrack = track;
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
            SelectedTrack = Tracks[0];

        if (_currentTrackIndex < 0)
        {
            SetPlaybackState("No folder", "Load a folder with supported music files first");
            return;
        }

        if (_musicPlayer.IsPlaying && _loadedTrackIndex == _currentTrackIndex)
            PausePlayback();
        else if (_musicPlayer.IsPaused && _loadedTrackIndex == _currentTrackIndex)
            ResumePlayback();
        else
            await StartTrackAsync(_currentTrackIndex).ConfigureAwait(true);
    }

    [RelayCommand]
    private async Task ToggleTrack(MusicTrack? track)
    {
        if (track is null)
            return;

        SelectedTrack = track;
        await TogglePlay().ConfigureAwait(true);
    }

    partial void OnSelectedTrackChanged(MusicTrack? value)
    {
        if (value is not null)
        {
            _currentTrackIndex = _tracks.IndexOf(value);
            if (!_isApplyingPreferences)
            {
                _ = SaveSelectedTrackAsync(value);
            }
        }
    }

    partial void OnSearchTextChanged(string value)
    {
        OnPropertyChanged(nameof(HasSearchText));
        ScheduleVisibleTracksRefresh();
    }

    partial void OnStorageStatusChanged(string value) => OnPropertyChanged(nameof(HasStorageStatus));

    partial void OnNowPlayingTrackChanged(MusicTrack? value) =>
        OnPropertyChanged(nameof(CurrentTrackDisplayName));

    [RelayCommand]
    private void ToggleMute()
    {
        IsMuted = !IsMuted;
    }

    [RelayCommand]
    private void ToggleShuffle()
    {
        IsShuffleEnabled = !IsShuffleEnabled;
    }

    [RelayCommand]
    private void ToggleLoop()
    {
        IsLoopEnabled = !IsLoopEnabled;
    }

    [RelayCommand]
    private void ClearSearch()
    {
        SearchText = string.Empty;
    }

    partial void OnVolumeChanged(double value) => ApplyAudioVolume();

    partial void OnIsMutedChanged(bool value)
    {
        ApplyAudioVolume();
        if (!_isApplyingPreferences)
        {
            _ = SaveMutedAsync(value);
        }
    }

    partial void OnIsShuffleEnabledChanged(bool value)
    {
        ResetShuffleState();
        if (!_isApplyingPreferences)
        {
            _ = SaveShuffleEnabledAsync(value);
        }
    }

    partial void OnIsLoopEnabledChanged(bool value)
    {
        if (!_isApplyingPreferences)
        {
            _ = SaveLoopEnabledAsync(value);
        }
    }

    private void ApplyAudioVolume()
    {
        _musicPlayer.Volume = IsMuted ? 0f : VolumeCurve.ToLinearGain(Volume / 100d);
    }
}
