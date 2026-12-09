namespace Tsuki.Core.Settings;

internal sealed record SettingsSnapshot(
    string? LastMusicFolder,
    string? LastMusicTrack,
    double? WindowWidth,
    double? WindowHeight,
    double? WindowX,
    double? WindowY,
    double? Volume,
    bool? IsMuted,
    string? PreviousShortcut,
    string? PlayPauseShortcut,
    string? NextShortcut,
    bool? IsShuffleEnabled = null,
    bool? IsLoopEnabled = null,
    bool? IsWindowMaximized = null)
{
    public static SettingsSnapshot Empty { get; } = new(
        LastMusicFolder: null,
        LastMusicTrack: null,
        WindowWidth: null,
        WindowHeight: null,
        WindowX: null,
        WindowY: null,
        Volume: null,
        IsMuted: null,
        PreviousShortcut: null,
        PlayPauseShortcut: null,
        NextShortcut: null,
        IsShuffleEnabled: null,
        IsLoopEnabled: null,
        IsWindowMaximized: null);

    public WindowSettings? ToWindowSettings()
    {
        return WindowWidth.HasValue &&
               WindowHeight.HasValue &&
               WindowX.HasValue &&
               WindowY.HasValue
            ? new WindowSettings(
                WindowWidth.Value,
                WindowHeight.Value,
                WindowX.Value,
                WindowY.Value,
                IsWindowMaximized ?? false)
            : null;
    }

    public ShortcutSettings ToShortcutSettings()
    {
        return new ShortcutSettings(
            PreviousShortcut ?? ShortcutSettings.DefaultPrevious,
            PlayPauseShortcut ?? ShortcutSettings.DefaultPlayPause,
            NextShortcut ?? ShortcutSettings.DefaultNext);
    }
}