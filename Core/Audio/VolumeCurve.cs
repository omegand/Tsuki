using System;

namespace Tsuki.Core.Audio;

internal static class VolumeCurve
{
    internal const double MinDecibels = -50d;

    public static float ToLinearGain(double normalizedVolume)
    {
        if (double.IsNaN(normalizedVolume) || normalizedVolume <= 0d)
            return 0f;

        if (normalizedVolume >= 1d)
            return 1f;

        var decibels = MinDecibels * (1d - normalizedVolume);
        return (float)Math.Pow(10d, decibels / 20d);
    }
}