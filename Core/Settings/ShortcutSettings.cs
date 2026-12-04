namespace Tsuki.Core.Settings;

internal sealed record ShortcutSettings(string Previous, string PlayPause, string Next)
{
    public const string DefaultPrevious = "Ctrl+Left";
    public const string DefaultPlayPause = "Ctrl+P";
    public const string DefaultNext = "Ctrl+Right";

    public static ShortcutSettings Default { get; } = new(
        DefaultPrevious,
        DefaultPlayPause,
        DefaultNext);
}
