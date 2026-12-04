using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

using SoundFlow.Metadata;
using SoundFlow.Metadata.Models;

using Tsuki.Core.Audio;

namespace Tsuki.Core.Library;

internal sealed class MusicLibrary : IMusicLibrary
{
    private static readonly ReadOptions MetadataReadOptions = new()
    {
        ReadTags = true,
        DurationAccuracy = DurationAccuracy.FastEstimate,
    };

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
        .Select(CreateTrack)];
    }

    public Task<MusicTrack[]> ScanAsync(string folderPath)
    {
        return Task.Run(() => Scan(folderPath));
    }

    private static MusicTrack CreateTrack(string path)
    {
        var metadata = SoundMetadataReader.Read(path, MetadataReadOptions);
        var info = metadata.IsSuccess ? metadata.Value : null;

        return new MusicTrack(
            path,
            info?.Tags?.Title,
            info?.Tags?.Artist,
            info?.Duration is { } duration && TrackDurationValidator.IsPlausible(path, duration) ? duration : null);
    }
}
