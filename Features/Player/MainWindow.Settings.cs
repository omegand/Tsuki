using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

using Tsuki.Core.Settings;
using Tsuki.Core.Library;

namespace Tsuki.Features.Player;

internal partial class MainWindow
{
    private async Task LoadSettingsAsync()
    {
        try
        {
            var window = await _settingsStore.GetWindowSettingsAsync().ConfigureAwait(true);
            if (window is not null)
            {
                if (window.Width >= 420)
                {
                    Width = window.Width;
                }
                if (window.Height >= 320)
                {
                    Height = window.Height;
                }
                Position = new Avalonia.PixelPoint((int)window.X, (int)window.Y);
            }

            var volume = await _settingsStore.GetVolumeAsync().ConfigureAwait(true);
            if (volume is >= 0 and <= 100)
            {
                _viewModel.Volume = volume.Value;
            }

            var isMuted = await _settingsStore.GetIsMutedAsync().ConfigureAwait(true);
            if (isMuted.HasValue)
            {
                _viewModel.IsMuted = isMuted.Value;
            }

            var shortcuts = await _settingsStore.GetShortcutSettingsAsync().ConfigureAwait(true);
            _viewModel.PreviousShortcut = shortcuts.Previous;
            _viewModel.PlayPauseShortcut = shortcuts.PlayPause;
            _viewModel.NextShortcut = shortcuts.Next;

            var folderPath = await _settingsStore.GetLastMusicFolderAsync().ConfigureAwait(true);
            if (!string.IsNullOrWhiteSpace(folderPath) && await _viewModel.LoadFolderAsync(folderPath).ConfigureAwait(true))
            {
                _viewModel.RestoreSelectedTrack(await _settingsStore.GetLastMusicTrackAsync().ConfigureAwait(true));
            }
        }
        catch (Exception exception) when (exception is IOException
                                           or UnauthorizedAccessException
                                           or SqliteException
                                           or ArgumentException)
        {
            _viewModel.StorageStatus = $"Could not load settings: {exception.Message}";
        }
    }

    private async Task ChooseFolderAsync(string folderPath)
    {
        if (!await _viewModel.LoadFolderAsync(folderPath).ConfigureAwait(true))
        {
            return;
        }

        try
        {
            await _settingsStore.SetLastMusicFolderAsync(folderPath).ConfigureAwait(true);
            _viewModel.StorageStatus = string.Empty;
        }
        catch (Exception exception) when (exception is IOException
                                           or UnauthorizedAccessException
                                           or SqliteException
                                           or ArgumentException)
        {
            _viewModel.StorageStatus = $"Could not save settings: {exception.Message}";
        }
    }

    private async Task SaveTrackAsync(MusicTrack track)
    {
        try
        {
            await _settingsStore.SetLastMusicTrackAsync(track.FilePath).ConfigureAwait(true);
            _viewModel.StorageStatus = string.Empty;
        }
        catch (Exception exception) when (exception is IOException
                                           or UnauthorizedAccessException
                                           or SqliteException
                                           or ArgumentException)
        {
            _viewModel.StorageStatus = $"Could not save settings: {exception.Message}";
        }
    }

    private async Task SaveShortcutAsync(Avalonia.Controls.TextBox textBox, string shortcut)
    {
        try
        {
            if (ReferenceEquals(textBox, PreviousShortcutTextBox))
            {
                _viewModel.PreviousShortcut = shortcut;
                await _settingsStore.SetPreviousShortcutAsync(shortcut).ConfigureAwait(true);
            }
            else if (ReferenceEquals(textBox, PlayPauseShortcutTextBox))
            {
                _viewModel.PlayPauseShortcut = shortcut;
                await _settingsStore.SetPlayPauseShortcutAsync(shortcut).ConfigureAwait(true);
            }
            else if (ReferenceEquals(textBox, NextShortcutTextBox))
            {
                _viewModel.NextShortcut = shortcut;
                await _settingsStore.SetNextShortcutAsync(shortcut).ConfigureAwait(true);
            }
        }
        catch (Exception exception) when (exception is IOException
                                           or UnauthorizedAccessException
                                           or SqliteException
                                           or ArgumentException)
        {
            _viewModel.StorageStatus = $"Could not save shortcut: {exception.Message}";
        }
    }

    private async Task SaveIsMutedAsync(bool isMuted)
    {
        try
        {
            await _settingsStore.SetIsMutedAsync(isMuted).ConfigureAwait(true);
            _viewModel.StorageStatus = string.Empty;
        }
        catch (Exception exception) when (exception is IOException
                                           or UnauthorizedAccessException
                                           or SqliteException
                                           or ArgumentException)
        {
            _viewModel.StorageStatus = $"Could not save settings: {exception.Message}";
        }
    }

    private async Task SaveWindowAndVolumeAsync()
    {
        try
        {
            await _settingsStore.SetWindowSettingsAsync(
                new WindowSettings(Width, Height, Position.X, Position.Y)).ConfigureAwait(true);
            await _settingsStore.SetVolumeAsync(_viewModel.Volume).ConfigureAwait(true);
            await _settingsStore.SetIsMutedAsync(_viewModel.IsMuted).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is IOException
                                           or UnauthorizedAccessException
                                           or SqliteException
                                           or ArgumentException)
        {
            _viewModel.StorageStatus = $"Could not save settings: {exception.Message}";
        }
    }
}
