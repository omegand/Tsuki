using System;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Tsuki.Core.Library;

internal sealed partial class MusicTrack(string filePath) : ObservableObject
{
    public string FilePath { get; } = filePath;

    public string Name => Path.GetFileName(FilePath);

    public string DisplayName
    {
        get
        {
            var displayName = Path.GetFileNameWithoutExtension(FilePath);
            var bracketStart = displayName.LastIndexOf(" [", StringComparison.Ordinal);
            if (bracketStart >= 0 && displayName[^1] == ']')
            {
                var downloadId = displayName[(bracketStart + 2)..^1];
                if (IsDownloadId(downloadId))
                {
                    displayName = displayName[..bracketStart];
                }
            }

            return displayName;
        }
    }

    [ObservableProperty]
    private bool _isPlaying;

    private static bool IsDownloadId(string value)
    {
        if (value.Length < 8)
        {
            return false;
        }

        foreach (var character in value)
        {
            if (!char.IsAsciiLetterOrDigit(character) && character is not '_' and not '-')
            {
                return false;
            }
        }

        return true;
    }
}