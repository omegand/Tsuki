using System;
using System.IO;
using System.Threading.Tasks;

using Microsoft.Data.Sqlite;

using Tsuki.Core.Library;
using Tsuki.Core.Settings;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindowViewModel
{
    public async Task<WindowSettings?> LoadSettingsAsync()
    {
        try
        {
            var snapshot = await _settingsStore.GetSettingsSnapshotAsync().ConfigureAwait(true);
            await ApplyPreferencesAsync(snapshot).ConfigureAwait(true);
            return snapshot.ToWindowSettings();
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
        try
        {
            var snapshot = await _settingsStore.GetSettingsSnapshotAsync().ConfigureAwait(true);
            await ApplyPreferencesAsync(snapshot).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is IOException
                                           or UnauthorizedAccessException
                                           or SqliteException
                                           or ArgumentException)
        {
            StorageStatus = $"Could not load settings: {exception.Message}";
        }
    }

    private async Task ApplyPreferencesAsync(SettingsSnapshot snapshot)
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

            if (!string.IsNullOrWhiteSpace(snapshot.LastMusicFolder) &&
                await LoadFolderAsync(snapshot.LastMusicFolder).ConfigureAwait(true))
            {
                RestoreSelectedTrack(snapshot.LastMusicTrack);
            }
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
}