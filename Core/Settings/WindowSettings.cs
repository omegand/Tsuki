namespace Tsuki.Core.Settings;

internal sealed record WindowSettings(
    double Width,
    double Height,
    double X,
    double Y,
    bool IsMaximized = false);