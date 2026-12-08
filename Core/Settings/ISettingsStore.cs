using System.Threading.Tasks;

namespace Tsuki.Core.Settings;

internal interface ISettingsStore
{
    Task<SettingsSnapshot> GetSettingsSnapshotAsync();
    Task<string?> GetLastMusicFolderAsync();
    Task SetLastMusicFolderAsync(string folderPath);
    Task<string?> GetLastMusicTrackAsync();
    Task SetLastMusicTrackAsync(string trackPath);
    Task<double?> GetWindowWidthAsync();
    Task SetWindowWidthAsync(double width);
    Task<double?> GetWindowHeightAsync();
    Task SetWindowHeightAsync(double height);
    Task<double?> GetWindowXAsync();
    Task SetWindowXAsync(double x);
    Task<double?> GetWindowYAsync();
    Task SetWindowYAsync(double y);
    Task<double?> GetVolumeAsync();
    Task SetVolumeAsync(double volume);
    Task<bool?> GetIsMutedAsync();
    Task SetIsMutedAsync(bool isMuted);
    Task<bool?> GetIsShuffleEnabledAsync();
    Task SetIsShuffleEnabledAsync(bool isShuffleEnabled);
    Task<bool?> GetIsLoopEnabledAsync();
    Task SetIsLoopEnabledAsync(bool isLoopEnabled);
    Task<string?> GetPreviousShortcutAsync();
    Task SetPreviousShortcutAsync(string shortcut);
    Task<string?> GetPlayPauseShortcutAsync();
    Task SetPlayPauseShortcutAsync(string shortcut);
    Task<string?> GetNextShortcutAsync();
    Task SetNextShortcutAsync(string shortcut);
    Task<WindowSettings?> GetWindowSettingsAsync();
    Task SetWindowSettingsAsync(WindowSettings settings);
    Task SetWindowAndVolumeAsync(WindowSettings settings, double volume, bool isMuted);
    Task<ShortcutSettings> GetShortcutSettingsAsync();
    Task SetShortcutSettingsAsync(ShortcutSettings settings);
}