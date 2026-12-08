using Tsuki.Core.Settings;

namespace Tsuki.Tests;

internal sealed class NullSettingsStore : ISettingsStore
{
    public SettingsSnapshot Snapshot { get; init; } = SettingsSnapshot.Empty;

    public Exception? SnapshotException { get; init; }

    public int SnapshotReadCount { get; private set; }

    public int SelectedTrackSaveCount { get; private set; }

    public int MutedSaveCount { get; private set; }

    public int ShuffleEnabledSaveCount { get; private set; }

    public int LoopEnabledSaveCount { get; private set; }

    public Task<SettingsSnapshot> GetSettingsSnapshotAsync()
    {
        SnapshotReadCount++;
        return SnapshotException is not null
            ? Task.FromException<SettingsSnapshot>(SnapshotException)
            : Task.FromResult(Snapshot);
    }

    public Task<string?> GetLastMusicFolderAsync()
    {
        return Task.FromResult<string?>(null);
    }

    public Task SetLastMusicFolderAsync(string folderPath)
    {
        return Task.CompletedTask;
    }

    public Task<string?> GetLastMusicTrackAsync()
    {
        return Task.FromResult<string?>(null);
    }

    public Task SetLastMusicTrackAsync(string trackPath)
    {
        SelectedTrackSaveCount++;
        return Task.CompletedTask;
    }

    public Task<double?> GetWindowWidthAsync()
    {
        return Task.FromResult<double?>(null);
    }

    public Task SetWindowWidthAsync(double width)
    {
        return Task.CompletedTask;
    }

    public Task<double?> GetWindowHeightAsync()
    {
        return Task.FromResult<double?>(null);
    }

    public Task SetWindowHeightAsync(double height)
    {
        return Task.CompletedTask;
    }

    public Task<double?> GetWindowXAsync()
    {
        return Task.FromResult<double?>(null);
    }

    public Task SetWindowXAsync(double x)
    {
        return Task.CompletedTask;
    }

    public Task<double?> GetWindowYAsync()
    {
        return Task.FromResult<double?>(null);
    }

    public Task SetWindowYAsync(double y)
    {
        return Task.CompletedTask;
    }

    public Task<double?> GetVolumeAsync()
    {
        return Task.FromResult<double?>(null);
    }

    public Task SetVolumeAsync(double volume)
    {
        return Task.CompletedTask;
    }

    public Task<bool?> GetIsMutedAsync()
    {
        return Task.FromResult<bool?>(null);
    }

    public Task SetIsMutedAsync(bool isMuted)
    {
        MutedSaveCount++;
        return Task.CompletedTask;
    }

    public Task<bool?> GetIsShuffleEnabledAsync()
    {
        return Task.FromResult<bool?>(null);
    }

    public Task SetIsShuffleEnabledAsync(bool isShuffleEnabled)
    {
        ShuffleEnabledSaveCount++;
        return Task.CompletedTask;
    }

    public Task<bool?> GetIsLoopEnabledAsync()
    {
        return Task.FromResult<bool?>(null);
    }

    public Task SetIsLoopEnabledAsync(bool isLoopEnabled)
    {
        LoopEnabledSaveCount++;
        return Task.CompletedTask;
    }

    public Task<string?> GetPreviousShortcutAsync()
    {
        return Task.FromResult<string?>(null);
    }

    public Task SetPreviousShortcutAsync(string shortcut)
    {
        return Task.CompletedTask;
    }

    public Task<string?> GetPlayPauseShortcutAsync()
    {
        return Task.FromResult<string?>(null);
    }

    public Task SetPlayPauseShortcutAsync(string shortcut)
    {
        return Task.CompletedTask;
    }

    public Task<string?> GetNextShortcutAsync()
    {
        return Task.FromResult<string?>(null);
    }

    public Task SetNextShortcutAsync(string shortcut)
    {
        return Task.CompletedTask;
    }

    public Task<WindowSettings?> GetWindowSettingsAsync()
    {
        return Task.FromResult<WindowSettings?>(null);
    }

    public Task SetWindowSettingsAsync(WindowSettings settings)
    {
        return Task.CompletedTask;
    }

    public Task SetWindowAndVolumeAsync(WindowSettings settings, double volume, bool isMuted)
    {
        return Task.CompletedTask;
    }

    public Task<ShortcutSettings> GetShortcutSettingsAsync()
    {
        return Task.FromResult(ShortcutSettings.Default);
    }

    public Task SetShortcutSettingsAsync(ShortcutSettings settings)
    {
        return Task.CompletedTask;
    }
}