using System;
using System.IO;

namespace Tsuki.Core.Audio;

internal static class TrackDurationValidator
{
    private const double MinimumPlausibleBitRate = 8_000;

    public static bool IsPlausible(string filePath, TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero)
        {
            return false;
        }

        if (duration <= TimeSpan.FromHours(1))
        {
            return true;
        }

        try
        {
            var file = new FileInfo(filePath);
            return file.Exists && file.Length * 8d / duration.TotalSeconds >= MinimumPlausibleBitRate;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }
}
