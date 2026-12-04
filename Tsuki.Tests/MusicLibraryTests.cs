using Tsuki.Core.Library;

namespace Tsuki.Tests;

[TestClass]
public sealed class MusicLibraryTests
{
    private static readonly string[] ExpectedSortedNames = ["alpha.flac", "beta.OpUs", "zeta.MP3"];
    private readonly MusicLibrary _library = new();

    [TestMethod]
    public async Task ScanAsync_FindsSupportedExtensionsRecursivelyAndSortsByName()
    {
        using var directory = new TemporaryDirectory();
        _ = directory.CreateFile("zeta.MP3");
        _ = directory.CreateFile("nested/alpha.flac");
        _ = directory.CreateFile("nested/deep/beta.OpUs");
        _ = directory.CreateFile("nested/ignore.txt");

        var tracks = await _library.ScanAsync(directory.Path).ConfigureAwait(false);

        CollectionAssert.AreEqual(
            ExpectedSortedNames,
            tracks.Select(track => track.Name).ToArray());
    }

    [TestMethod]
    public async Task ScanAsync_IncludesEverySupportedExtension()
    {
        using var directory = new TemporaryDirectory();
        var extensions = new[] { ".opus", ".m4a", ".webm", ".mp3", ".flac", ".wav", ".mp4", ".aif", ".aiff" };
        foreach (var extension in extensions)
        {
            _ = directory.CreateFile($"track{extension}");
        }

        var tracks = await _library.ScanAsync(directory.Path).ConfigureAwait(false);

        Assert.AreEqual(extensions.Length, tracks.Length);
    }

    [TestMethod]
    public async Task ScanAsync_ReturnsEmptyArrayWhenFolderHasNoSupportedFiles()
    {
        using var directory = new TemporaryDirectory();
        _ = directory.CreateFile("notes.txt");

        var tracks = await _library.ScanAsync(directory.Path).ConfigureAwait(false);

        Assert.AreEqual(0, tracks.Length);
    }

    [TestMethod]
    public async Task ScanAsync_ThrowsWhenFolderDoesNotExist()
    {
        using var directory = new TemporaryDirectory();
        var missingPath = Path.Combine(directory.Path, "missing");

        _ = await Assert.ThrowsExactlyAsync<DirectoryNotFoundException>(
            () => _library.ScanAsync(missingPath)).ConfigureAwait(false);
    }

    [TestMethod]
    public async Task ScanAsync_TracksKeepFullFilePath()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.CreateFile("song.mp3");

        var tracks = await _library.ScanAsync(directory.Path).ConfigureAwait(false);

        Assert.AreEqual(path, tracks.Single().FilePath, StringComparer.Ordinal);
    }

}
