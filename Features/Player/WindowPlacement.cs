using System.Collections.Generic;


using Avalonia;
using Avalonia.Controls;

using Tsuki.Core.Settings;

namespace Tsuki.Features.Player;

internal static class WindowPlacement
{
    public static bool IsSizeValid(double width, double height, double minWidth, double minHeight)
    {
        return double.IsFinite(width) &&
               double.IsFinite(height) &&
               width >= minWidth &&
               height >= minHeight;
    }

    public static bool IntersectsAnyWorkingArea(
        PixelRect bounds,
        IReadOnlyList<PixelRect> workingAreas)
    {
        foreach (var workingArea in workingAreas)
        {
            if (bounds.X < workingArea.X + workingArea.Width &&
                workingArea.X < bounds.X + bounds.Width &&
                bounds.Y < workingArea.Y + workingArea.Height &&
                workingArea.Y < bounds.Y + bounds.Height)
            {
                return true;
            }
        }

        return false;
    }

    public static PixelPoint? ResolvePosition(
        WindowSettings settings,
        Size size,
        IReadOnlyList<ScreenGeometry> screens,
        double fallbackScaling)
    {
        if (!double.IsFinite(settings.X) || !double.IsFinite(settings.Y))
            return null;

        var position = new PixelPoint((int)settings.X, (int)settings.Y);
        var scaling = GetScalingForPosition(position, screens, fallbackScaling);
        var bounds = new PixelRect(position, PixelSize.FromSize(size, scaling));
        var workingAreas = new List<PixelRect>(screens.Count);
        foreach (var screen in screens)
            workingAreas.Add(screen.WorkingArea);

        return IntersectsAnyWorkingArea(bounds, workingAreas) ? position : null;
    }

    public static double GetScalingForPosition(
        PixelPoint position,
        IReadOnlyList<ScreenGeometry> screens,
        double fallbackScaling)
    {
        foreach (var screen in screens)
        {
            if (screen.Bounds.Contains(position))
                return screen.Scaling;
        }

        return fallbackScaling;
    }

    public static WindowSettings? ResolveBoundsToPersist(
        WindowState windowState,
        Size clientSize,
        Size fallbackSize,
        PixelPoint position)
    {
        if (windowState != WindowState.Normal)
            return null;

        var width = GetValidLength(clientSize.Width, fallbackSize.Width);
        var height = GetValidLength(clientSize.Height, fallbackSize.Height);
        return width is { } validWidth && height is { } validHeight
            ? new WindowSettings(validWidth, validHeight, position.X, position.Y)
            : null;
    }

    public static WindowSettings? ResolveSettingsToPersist(
        WindowState windowState,
        Size clientSize,
        Size fallbackSize,
        PixelPoint position,
        WindowSettings? lastNormalBounds)
    {
        var normalBounds = windowState == WindowState.Normal
            ? ResolveBoundsToPersist(windowState, clientSize, fallbackSize, position)
            : null;

        var bounds = normalBounds ?? lastNormalBounds;
        return bounds is null
            ? null
            : bounds with { IsMaximized = windowState == WindowState.Maximized };
    }

    private static double? GetValidLength(double preferred, double fallback)
    {
        if (double.IsFinite(preferred) && preferred > 0)
            return preferred;

        return double.IsFinite(fallback) && fallback > 0 ? fallback : null;
    }

    internal sealed record ScreenGeometry(PixelRect Bounds, PixelRect WorkingArea, double Scaling);
}
