using System.Collections.Generic;


using Avalonia;

namespace Tsuki.Features.Player;

internal static class WindowPlacement
{
    public static bool IsSizeValid(double width, double height, double minWidth, double minHeight)
    {
        return width >= minWidth && height >= minHeight;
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
}