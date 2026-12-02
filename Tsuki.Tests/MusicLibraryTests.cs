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
        directory.CreateFile("zeta.MP3");
        directory.CreateFile("nested/alpha.flac");
        directory.CreateFile("nested/deep/beta.OpUs");
        directory.CreateFile("nested/ignore.txt");

        var tracks = await _library.ScanAsync(directory.Path);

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
            directory.CreateFile($"track{extension}");
        }

        var tracks = await _library.ScanAsync(directory.Path);

        Assert.AreEqual(extensions.Length, tracks.Length);
    }

    [TestMethod]
    public async Task ScanAsync_ReturnsEmptyArrayWhenFolderHasNoSupportedFiles()
    {
        using var directory = new TemporaryDirectory();
        directory.CreateFile("notes.txt");

        var tracks = await _library.ScanAsync(directory.Path);

        Assert.AreEqual(0, tracks.Length);
    }

    [TestMethod]
    public async Task ScanAsync_ThrowsWhenFolderDoesNotExist()
    {
        using var directory = new TemporaryDirectory();
        var missingPath = System.IO.Path.Combine(directory.Path, "missing");

        await Assert.ThrowsExactlyAsync<DirectoryNotFoundException>(
            () => _library.ScanAsync(missingPath));
    }

    [TestMethod]
    public async Task ScanAsync_TracksKeepFullFilePath()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.CreateFile("song.mp3");

        var tracks = await _library.ScanAsync(directory.Path);

        Assert.AreEqual(path, tracks.Single().FilePath);
    }
}
