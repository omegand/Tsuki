using System;
using System.IO;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Tsuki.Core.Library;

internal sealed partial class MusicTrack : ObservableObject
{
    public string FilePath { get; }

    public string Name { get; }

    public string DisplayName { get; }

    public string Artist { get; }

    public bool HasArtist => Artist.Length > 0;

    public MusicTrack(
        string filePath,
        string? title = null,
        string? artist = null)
    {
        FilePath = filePath;
        Name = Path.GetFileName(filePath);

        var (filenameArtist, filenameTitle) = ParseFilename(filePath);
        DisplayName = FirstNonEmpty(title, filenameTitle);
        Artist = FirstNonEmpty(artist, filenameArtist);
    }

    private static (string Artist, string Title) ParseFilename(string filePath)
    {
        var displayName = Path.GetFileNameWithoutExtension(filePath);
        var bracketStart = displayName.LastIndexOf(" [", StringComparison.Ordinal);
        if (bracketStart >= 0 && displayName[^1] == ']')
        {
            var downloadId = displayName[(bracketStart + 2)..^1];
            if (IsDownloadId(downloadId))
            {
                displayName = displayName[..bracketStart];
            }
        }

        var separatorIndex = displayName.IndexOf(" - ", StringComparison.Ordinal);
        if (separatorIndex < 0)
        {
            return (string.Empty, displayName);
        }

        return (
            displayName[..separatorIndex].Trim(),
            displayName[(separatorIndex + 3)..].Trim());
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

    private static string FirstNonEmpty(string? preferred, string fallback)
    {
        return string.IsNullOrWhiteSpace(preferred) ? fallback : preferred.Trim();
    }

}