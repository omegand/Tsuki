using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Tsuki.Core.Library;

internal sealed class MusicLibrary : IMusicLibrary
{
    private static readonly string[] SupportedExtensions =
    [
        ".opus", ".m4a", ".webm", ".mp3", ".flac", ".wav", ".mp4", ".aif", ".aiff",
    ];

    [SuppressMessage(
        "Performance",
        "CA1822:Mark members as static",
        Justification = "Implements IMusicLibrary.Scan so callers can inject the library instance.")]
    [SuppressMessage(
        "Performance",
        "MA0038:Make method static",
        Justification = "Implements IMusicLibrary.Scan so callers can inject the library instance.")]
    public MusicTrack[] Scan(string folderPath)
    {
        return [.. Directory
        .EnumerateFiles(folderPath, "*", SearchOption.AllDirectories)
        .Where(path => SupportedExtensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
        .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
        .Select(path => new MusicTrack(path))];
    }

    public Task<MusicTrack[]> ScanAsync(string folderPath)
    {
        return Task.Run(() => Scan(folderPath));
    }
}