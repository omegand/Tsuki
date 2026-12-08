using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;

using CommunityToolkit.Mvvm.ComponentModel;

using Microsoft.Data.Sqlite;

using Tsuki.Core.Library;
using Tsuki.Core.Settings;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindowViewModel
{
    private bool _isUpdatingLaunchOnStartup;
    private SettingsSnapshot? _startupSnapshot;

    public bool IsLaunchOnStartupSupported => _startupRegistrationService.IsSupported;

    [ObservableProperty]
    private bool _isLaunchOnStartupEnabled;

    [ObservableProperty]
    private string _startupSettingsStatus = string.Empty;

    public bool HasStartupSettingsStatus => !string.IsNullOrEmpty(StartupSettingsStatus);

    /// <summary>
    /// Reads the settings snapshot once, applies the lightweight preferences immediately, and
    /// returns the persisted window placement so the window can be sized and moved before it is
    /// shown. The snapshot is kept for <see cref="RestoreStartupLibraryAsync" />.
    /// </summary>
    public WindowSettings? LoadStartupSettings()
    {
        var snapshot = ReadStartupSnapshot();
        if (snapshot is null)
            return null;

        ApplyPreferences(snapshot);
        _startupSnapshot = snapshot;
        return snapshot.ToWindowSettings();
    }

    /// <summary>
    /// Restores the last music folder and selected track from the snapshot already read by
    /// <see cref="LoadStartupSettings" />, without touching the settings store again.
    /// </summary>
    public async Task RestoreStartupLibraryAsync()
    {
        var snapshot = _startupSnapshot;
        _startupSnapshot = null;
        if (snapshot is null)
            return;

        await RestoreLibraryAsync(snapshot).ConfigureAwait(true);
    }

    public async Task<WindowSettings?> LoadSettingsAsync()
    {
        var snapshot = await ReadStartupSnapshotAsync().ConfigureAwait(true);
        if (snapshot is null)
            return null;

        ApplyPreferences(snapshot);
        await RestoreLibraryAsync(snapshot).ConfigureAwait(true);
        return snapshot.ToWindowSettings();
    }

    public async Task<WindowSettings?> GetWindowSettingsAsync()
    {
        try
        {
            return await _settingsStore.GetWindowSettingsAsync().ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is IOException
                                           or UnauthorizedAccessException
                                           or SqliteException
                                           or ArgumentException)
        {
            StorageStatus = $"Could not load settings: {exception.Message}";
            return null;
        }
    }

    public async Task LoadPreferencesAsync()
    {
        var snapshot = await ReadStartupSnapshotAsync().ConfigureAwait(true);
        if (snapshot is null)
            return;

        ApplyPreferences(snapshot);
        await RestoreLibraryAsync(snapshot).ConfigureAwait(true);
    }

    private SettingsSnapshot? ReadStartupSnapshot()
    {
        try
        {
            return _settingsStore.GetSettingsSnapshotAsync().GetAwaiter().GetResult();
        }
        catch (Exception exception) when (IsSettingsReadFailure(exception))
        {
            StorageStatus = $"Could not load settings: {exception.Message}";
            return null;
        }
    }

    private async Task<SettingsSnapshot?> ReadStartupSnapshotAsync()
    {
        try
        {
            return await _settingsStore.GetSettingsSnapshotAsync().ConfigureAwait(true);
        }
        catch (Exception exception) when (IsSettingsReadFailure(exception))
        {
            StorageStatus = $"Could not load settings: {exception.Message}";
            return null;
        }
    }

    private static bool IsSettingsReadFailure(Exception exception)
    {
        return exception is IOException
            or UnauthorizedAccessException
            or SqliteException
            or ArgumentException;
    }

    private void ApplyPreferences(SettingsSnapshot snapshot)
    {
        _isApplyingPreferences = true;
        try
        {
            if (snapshot.Volume is >= 0 and <= 100)
                Volume = snapshot.Volume.Value;

            if (snapshot.IsMuted.HasValue)
                IsMuted = snapshot.IsMuted.Value;

            if (snapshot.IsShuffleEnabled.HasValue)
                IsShuffleEnabled = snapshot.IsShuffleEnabled.Value;

            if (snapshot.IsLoopEnabled.HasValue)
                IsLoopEnabled = snapshot.IsLoopEnabled.Value;

            var shortcuts = snapshot.ToShortcutSettings();
            PreviousShortcut = shortcuts.Previous;
            PlayPauseShortcut = shortcuts.PlayPause;
            NextShortcut = shortcuts.Next;

            SyncLaunchOnStartupFromService();
        }
        finally
        {
            _isApplyingPreferences = false;
        }
    }

    private async Task RestoreLibraryAsync(SettingsSnapshot snapshot)
    {
        if (string.IsNullOrWhiteSpace(snapshot.LastMusicFolder) ||
            !await LoadFolderAsync(snapshot.LastMusicFolder).ConfigureAwait(true))
        {
            return;
        }

        _isApplyingPreferences = true;
        try
        {
            RestoreSelectedTrack(snapshot.LastMusicTrack);
        }
        finally
        {
            _isApplyingPreferences = false;
        }
    }

    public async Task ChooseFolderAsync(string folderPath)
    {
        if (!await LoadFolderAsync(folderPath).ConfigureAwait(true))
            return;

        await SaveSettingAsync(
            () => _settingsStore.SetLastMusicFolderAsync(folderPath),
            "Could not save settings").ConfigureAwait(true);
    }

    public async Task SaveShortcutAsync(ShortcutTarget target, string shortcut)
    {
        try
        {
            switch (target)
            {
                case ShortcutTarget.Previous:
                    PreviousShortcut = shortcut;
                    await _settingsStore.SetPreviousShortcutAsync(shortcut).ConfigureAwait(true);
                    break;
                case ShortcutTarget.PlayPause:
                    PlayPauseShortcut = shortcut;
                    await _settingsStore.SetPlayPauseShortcutAsync(shortcut).ConfigureAwait(true);
                    break;
                case ShortcutTarget.Next:
                    NextShortcut = shortcut;
                    await _settingsStore.SetNextShortcutAsync(shortcut).ConfigureAwait(true);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(
                        nameof(target),
                        target,
                        "Unknown shortcut target.");
            }

            StorageStatus = string.Empty;
        }
        catch (Exception exception) when (exception is IOException
                                           or UnauthorizedAccessException
                                           or SqliteException
                                           or ArgumentException)
        {
            StorageStatus = $"Could not save shortcut: {exception.Message}";
        }
    }

    public async Task SaveWindowAndVolumeAsync(WindowSettings settings)
    {
        try
        {
            await _settingsStore.SetWindowAndVolumeAsync(settings, Volume, IsMuted)
                .ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is IOException
                                           or UnauthorizedAccessException
                                           or SqliteException
                                           or ArgumentException)
        {
            StorageStatus = $"Could not save settings: {exception.Message}";
        }
    }

    private async Task SaveSelectedTrackAsync(MusicTrack track)
    {
        await SaveSettingAsync(
            () => _settingsStore.SetLastMusicTrackAsync(track.FilePath),
            "Could not save settings").ConfigureAwait(true);
    }

    private async Task SaveMutedAsync(bool isMuted)
    {
        await SaveSettingAsync(
            () => _settingsStore.SetIsMutedAsync(isMuted),
            "Could not save settings").ConfigureAwait(true);
    }

    private async Task SaveShuffleEnabledAsync(bool isShuffleEnabled)
    {
        await SaveSettingAsync(
            () => _settingsStore.SetIsShuffleEnabledAsync(isShuffleEnabled),
            "Could not save settings").ConfigureAwait(true);
    }

    private async Task SaveLoopEnabledAsync(bool isLoopEnabled)
    {
        await SaveSettingAsync(
            () => _settingsStore.SetIsLoopEnabledAsync(isLoopEnabled),
            "Could not save settings").ConfigureAwait(true);
    }

    private async Task SaveSettingAsync(Func<Task> save, string errorPrefix)
    {
        try
        {
            await save().ConfigureAwait(true);
            StorageStatus = string.Empty;
        }
        catch (Exception exception) when (exception is IOException
                                           or UnauthorizedAccessException
                                           or SqliteException
                                           or ArgumentException)
        {
            StorageStatus = $"{errorPrefix}: {exception.Message}";
        }
    }

    private void SyncLaunchOnStartupFromService()
    {
        if (!_startupRegistrationService.IsSupported)
        {
            IsLaunchOnStartupEnabled = false;
            StartupSettingsStatus = string.Empty;
            return;
        }

        try
        {
            IsLaunchOnStartupEnabled = _startupRegistrationService.IsEnabled();
            StartupSettingsStatus = string.Empty;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException
                                           or IOException
                                           or Win32Exception
                                           or InvalidOperationException)
        {
            IsLaunchOnStartupEnabled = false;
            StartupSettingsStatus = "Couldn't read startup setting.";
        }
    }

    partial void OnIsLaunchOnStartupEnabledChanged(bool value)
    {
        if (_isApplyingPreferences || _isUpdatingLaunchOnStartup)
            return;

        if (!_startupRegistrationService.IsSupported)
        {
            RevertLaunchOnStartup(false);
            return;
        }

        try
        {
            _startupRegistrationService.SetEnabled(value);
            StartupSettingsStatus = string.Empty;
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException
                                           or IOException
                                           or Win32Exception
                                           or InvalidOperationException)
        {
            RevertLaunchOnStartup(!value);
            StartupSettingsStatus = "Couldn't update startup setting.";
        }
    }

    private void RevertLaunchOnStartup(bool value)
    {
        _isUpdatingLaunchOnStartup = true;
        try
        {
            IsLaunchOnStartupEnabled = value;
        }
        finally
        {
            _isUpdatingLaunchOnStartup = false;
        }
    }

    partial void OnStartupSettingsStatusChanged(string value) =>
        OnPropertyChanged(nameof(HasStartupSettingsStatus));
}