using Tsuki.Core.Audio;
using Tsuki.Core.Library;
using Tsuki.Features.Player;

namespace Tsuki.Tests;

[TestClass]
public sealed partial class MainWindowViewModelTests
{
    private static readonly string[] ExpectedRockNames = ["Rock Song.mp3", "ROCK live.flac"];

    [TestMethod]
    public void PlaybackStatus_TruncatesTo70Characters()
    {
        var type = typeof(MainWindowViewModel);
        var method = type.GetMethod(
            "FormatPlaybackStatus",
            System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);

        Assert.IsNotNull(method);
        var result = (string)method.Invoke(
            null,
            ["Playing", new string('x', 100)])!;

        Assert.AreEqual(70, result.Length);
        Assert.AreEqual("...", result[^3..]);
        Assert.IsTrue(result.StartsWith("Playing:", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Constructor_SetsInitialUiState()
    {
        using var viewModel = CreateViewModel(out _, out _);

        Assert.AreEqual("No folder loaded", viewModel.FolderStatus);
        Assert.AreEqual("Choose a folder to load music", viewModel.PlaybackStatus);
        Assert.AreEqual("Play", viewModel.PlayButtonText);
        Assert.AreEqual("0:00", viewModel.PositionText);
        Assert.AreEqual("0:00", viewModel.DurationText);
        Assert.IsFalse(viewModel.IsSeekEnabled);
        Assert.AreEqual(100, viewModel.Volume);
    }

    [TestMethod]
    public async Task LoadFolderAsync_LoadsTracksAndResetsPlaybackState()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        await viewModel.LoadFolderAsync("music");
        await viewModel.TogglePlayCommand.ExecuteAsync(null);

        var result = await viewModel.LoadFolderAsync("music");

        Assert.IsTrue(result);
        Assert.AreEqual(2, viewModel.Tracks.Count);
        Assert.AreEqual(2, viewModel.VisibleTracks.Count);
        Assert.AreEqual("music", viewModel.FolderStatus);
        Assert.AreEqual("Select a track, then press Play", viewModel.PlaybackStatus);
        Assert.AreEqual("Play", viewModel.PlayButtonText);
        Assert.IsNull(viewModel.SelectedTrack);
        Assert.IsFalse(viewModel.Tracks.Any(track => track.IsPlaying));
        Assert.AreEqual(2, player.StopCount);
    }

    [TestMethod]
    public async Task LoadFolderAsync_ReportsEmptyLibrary()
    {
        using var viewModel = CreateViewModel(out _, out _);

        var result = await viewModel.LoadFolderAsync("empty");

        Assert.IsTrue(result);
        Assert.AreEqual(0, viewModel.Tracks.Count);
        Assert.AreEqual("No supported music files found", viewModel.PlaybackStatus);
    }

    [TestMethod]
    public async Task LoadFolderAsync_ReportsIoAndAccessErrorsWithoutThrowing()
    {
        foreach (var exception in new Exception[]
                 {
                     new IOException("read failed"),
                     new UnauthorizedAccessException("access denied")
                 })
        {
            using var viewModel = CreateViewModel(out _, out _, exception: exception);

            var result = await viewModel.LoadFolderAsync("unreadable");

            Assert.IsFalse(result);
            Assert.AreEqual("Could not read folder", viewModel.FolderStatus);
            Assert.AreEqual(exception.Message, viewModel.PlaybackStatus);
        }
    }

    [TestMethod]
    public async Task LoadFolderAsync_PropagatesUnexpectedErrors()
    {
        using var viewModel = CreateViewModel(out _, out _, exception: new InvalidOperationException("unexpected"));

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => viewModel.LoadFolderAsync("invalid"));
        Assert.AreEqual("Scanning folder...", viewModel.FolderStatus);
    }

    [TestMethod]
    public async Task SearchText_FiltersVisibleTracksWithoutChangingLibrary()
    {
        using var viewModel = CreateViewModel(
            out _, out _, CreateTracks("Rock Song.mp3", "jazz.mp3", "ROCK live.flac"));
        await viewModel.LoadFolderAsync("music");

        viewModel.SearchText = "rock";

        CollectionAssert.AreEqual(
            ExpectedRockNames,
            viewModel.VisibleTracks.Select(track => track.Name).ToArray());
        Assert.AreEqual(3, viewModel.Tracks.Count);
    }

    [TestMethod]
    public async Task RestoreSelectedTrack_IgnoresBlankAndUnknownPathsAndMatchesCaseInsensitively()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3");
        using var viewModel = CreateViewModel(out _, out _, tracks);
        await viewModel.LoadFolderAsync("music");

        viewModel.RestoreSelectedTrack(null);
        viewModel.RestoreSelectedTrack(" ");
        viewModel.RestoreSelectedTrack("missing.mp3");
        Assert.IsNull(viewModel.SelectedTrack);

        viewModel.RestoreSelectedTrack(tracks[1].FilePath.ToUpperInvariant());

        Assert.AreSame(tracks[1], viewModel.SelectedTrack);
    }

    [TestMethod]
    public async Task TogglePlay_ReportsWhenNoTracksExist()
    {
        using var viewModel = CreateViewModel(out var player, out _);

        await viewModel.TogglePlayCommand.ExecuteAsync(null);

        Assert.AreEqual("Load a folder with supported music files first", viewModel.PlaybackStatus);
        Assert.AreEqual(0, player.PlayedPaths.Count);
    }

    [TestMethod]
    public async Task TogglePlay_SelectsAndStartsFirstTrackThenPausesAndResumes()
    {
        var tracks = CreateTracks("one.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        await viewModel.LoadFolderAsync("music");

        await viewModel.TogglePlayCommand.ExecuteAsync(null);
        Assert.AreSame(tracks[0], viewModel.SelectedTrack);
        Assert.IsTrue(tracks[0].IsPlaying);
        Assert.AreEqual("Pause", viewModel.PlayButtonText);
        Assert.AreEqual("Playing: one.mp3", viewModel.PlaybackStatus);

        await viewModel.TogglePlayCommand.ExecuteAsync(null);
        Assert.AreEqual(1, player.PauseCount);
        Assert.AreEqual("Play", viewModel.PlayButtonText);
        Assert.AreEqual("Paused: one.mp3", viewModel.PlaybackStatus);

        await viewModel.TogglePlayCommand.ExecuteAsync(null);
        Assert.AreEqual(1, player.ResumeCount);
        Assert.AreEqual("Pause", viewModel.PlayButtonText);
        Assert.AreEqual("Playing: one.mp3", viewModel.PlaybackStatus);
        Assert.AreEqual(1, player.PlayedPaths.Count);
    }

    [TestMethod]
    public async Task ToggleTrack_IgnoresNullAndStartsSelectedTrack()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        await viewModel.LoadFolderAsync("music");

        await viewModel.ToggleTrackCommand.ExecuteAsync(null);
        Assert.AreEqual(0, player.PlayedPaths.Count);

        await viewModel.ToggleTrackCommand.ExecuteAsync(tracks[1]);

        Assert.AreSame(tracks[1], viewModel.SelectedTrack);
        Assert.AreEqual(tracks[1].FilePath, player.PlayedPaths.Single());
    }

}
