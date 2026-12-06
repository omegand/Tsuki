using Tsuki.Core.Settings;
using Tsuki.Features.Player;

namespace Tsuki.Tests;

[TestClass]
public sealed partial class MainWindowViewModelTests
{
    private static readonly string[] ExpectedRockNames = ["Rock Song.mp3", "ROCK live.flac"];
    private static readonly string[] ExpectedJazzNames = ["jazz.mp3"];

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
        Assert.AreEqual("...", result[^3..], StringComparer.Ordinal);
        Assert.IsTrue(result.StartsWith("Playing:", StringComparison.Ordinal));
    }

    [TestMethod]
    public void Constructor_SetsInitialUiState()
    {
        using var viewModel = CreateViewModel(out _, out _);

        Assert.AreEqual("No folder loaded", viewModel.FolderStatus, StringComparer.Ordinal);
        Assert.AreEqual("Choose a folder to load music", viewModel.PlaybackStatus, StringComparer.Ordinal);
        Assert.AreEqual("0:00", viewModel.PositionText, StringComparer.Ordinal);
        Assert.AreEqual("0:00", viewModel.DurationText, StringComparer.Ordinal);
        Assert.IsFalse(viewModel.IsSeekEnabled);
        Assert.AreEqual(100, viewModel.Volume);
        Assert.AreEqual(ShortcutSettings.DefaultPrevious, viewModel.PreviousShortcut, StringComparer.Ordinal);
        Assert.AreEqual(ShortcutSettings.DefaultPlayPause, viewModel.PlayPauseShortcut, StringComparer.Ordinal);
        Assert.AreEqual(ShortcutSettings.DefaultNext, viewModel.NextShortcut, StringComparer.Ordinal);
        Assert.IsFalse(viewModel.IsPlaying);
        Assert.IsFalse(viewModel.IsMuted);
    }

    [TestMethod]
    public async Task LoadFolderAsync_LoadsTracksAndResetsPlaybackState()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);

        var result = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);

        Assert.IsTrue(result);
        Assert.HasCount(2, viewModel.Tracks);
        Assert.HasCount(2, viewModel.VisibleTracks);
        Assert.AreEqual("music", viewModel.FolderStatus, StringComparer.Ordinal);
        Assert.AreEqual("Select a track, then press Play", viewModel.PlaybackStatus, StringComparer.Ordinal);
        Assert.IsFalse(viewModel.IsPlaying);
        Assert.IsNull(viewModel.SelectedTrack);
        Assert.DoesNotContain(track => track.IsPlaying, viewModel.Tracks);
        Assert.AreEqual(2, player.StopCount);
    }

    [TestMethod]
    public async Task LoadSettingsAsync_DoesNotPersistRestoredPreferences()
    {
        var tracks = CreateTracks("one.mp3");
        using var player = new StubAudioPlayer();
        using var hotkeyService = new StubGlobalHotkeyService();
        var dispatcher = new QueuedDispatcher();
        var settingsStore = new NullSettingsStore
        {
            Snapshot = new SettingsSnapshot(
                LastMusicFolder: "music",
                LastMusicTrack: tracks[0].FilePath,
                WindowWidth: null,
                WindowHeight: null,
                WindowX: null,
                WindowY: null,
                Volume: 42,
                IsMuted: true,
                PreviousShortcut: null,
                PlayPauseShortcut: null,
                NextShortcut: null),
        };
        using var viewModel = new MainWindowViewModel(
            new StubMusicLibrary(tracks),
            player,
            dispatcher,
            settingsStore,
            hotkeyService);

        var windowSettings = await viewModel.LoadSettingsAsync().ConfigureAwait(false);

        Assert.IsNull(windowSettings);
        Assert.IsTrue(viewModel.IsMuted);
        Assert.AreEqual(42, viewModel.Volume);
        Assert.AreSame(tracks[0], viewModel.SelectedTrack);
        Assert.AreEqual(0, settingsStore.MutedSaveCount);
        Assert.AreEqual(0, settingsStore.SelectedTrackSaveCount);
    }

    [TestMethod]
    public async Task LoadFolderAsync_ReportsEmptyLibrary()
    {
        using var viewModel = CreateViewModel(out _, out _);

        var result = await viewModel.LoadFolderAsync("empty").ConfigureAwait(false);

        Assert.IsTrue(result);
        Assert.IsEmpty(viewModel.Tracks);
        Assert.AreEqual("No supported music files found", viewModel.PlaybackStatus, StringComparer.Ordinal);
    }

    [TestMethod]
    public async Task LoadFolderAsync_ReportsIoAndAccessErrorsWithoutThrowing()
    {
        foreach (var exception in new Exception[]
                 {
                     new IOException("read failed"),
                     new UnauthorizedAccessException("access denied"),
                 })
        {
            using var viewModel = CreateViewModel(out _, out _, exception: exception);

            var result = await viewModel.LoadFolderAsync("unreadable").ConfigureAwait(false);

            Assert.IsFalse(result);
            Assert.AreEqual("Could not read folder", viewModel.FolderStatus, StringComparer.Ordinal);
            Assert.AreEqual(exception.Message, viewModel.PlaybackStatus, StringComparer.Ordinal);
        }
    }

    [TestMethod]
    public async Task LoadFolderAsync_PropagatesUnexpectedErrors()
    {
        using var viewModel = CreateViewModel(out _, out _, exception: new InvalidOperationException("unexpected"));

        _ = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => viewModel.LoadFolderAsync("invalid")).ConfigureAwait(false);
        Assert.AreEqual("Scanning folder...", viewModel.FolderStatus, StringComparer.Ordinal);
    }

    [TestMethod]
    public async Task SearchText_FiltersVisibleTracksWithoutChangingLibrary()
    {
        using var viewModel = CreateViewModel(
            out _, out var dispatcher, CreateTracks("Rock Song.mp3", "jazz.mp3", "ROCK live.flac"));
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);

        viewModel.SearchText = "rock";
        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));

        CollectionAssert.AreEqual(
            ExpectedRockNames,
            viewModel.VisibleTracks.Select(track => track.Name).ToArray());
        Assert.HasCount(3, viewModel.Tracks);
    }

    [TestMethod]
    public async Task SearchText_DebouncesRapidChangesAndAppliesOnlyTheLatestFilter()
    {
        using var viewModel = CreateViewModel(
            out _, out var dispatcher, CreateTracks("Rock Song.mp3", "jazz.mp3", "ROCK live.flac"));
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);

        viewModel.SearchText = "rock";
        viewModel.SearchText = "jazz";

        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));
        CollectionAssert.AreEqual(
            ExpectedJazzNames,
            viewModel.VisibleTracks.Select(track => track.Name).ToArray());
    }

    [TestMethod]
    public async Task SearchText_DoesNotRaiseCollectionChangesForUnchangedResults()
    {
        using var viewModel = CreateViewModel(
            out _, out var dispatcher, CreateTracks("Rock Song.mp3", "jazz.mp3", "ROCK live.flac"));
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);

        viewModel.SearchText = "rock";
        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));
        var changeCount = 0;
        viewModel.VisibleTracks.CollectionChanged += (_, _) => changeCount++;

        viewModel.SearchText = "ROCK";
        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));

        Assert.AreEqual(0, changeCount);
        CollectionAssert.AreEqual(
            ExpectedRockNames,
            viewModel.VisibleTracks.Select(track => track.Name).ToArray());
    }

    [TestMethod]
    public async Task RestoreSelectedTrack_IgnoresBlankAndUnknownPathsAndMatchesCaseInsensitively()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3");
        using var viewModel = CreateViewModel(out _, out _, tracks);
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);

        viewModel.RestoreSelectedTrack(trackPath: null);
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
        using var playerScope = player;

        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);

        Assert.AreEqual("Load a folder with supported music files first", viewModel.PlaybackStatus, StringComparer.Ordinal);
        Assert.IsEmpty(player.PlayedPaths);
    }

    [TestMethod]
    public async Task TogglePlay_SelectsAndStartsFirstTrackThenPausesAndResumes()
    {
        var tracks = CreateTracks("one.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);

        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreSame(tracks[0], viewModel.SelectedTrack);
        Assert.IsTrue(tracks[0].IsPlaying);
        Assert.IsTrue(viewModel.IsPlaying);
        Assert.AreEqual("Playing: one.mp3", viewModel.PlaybackStatus, StringComparer.Ordinal);

        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreEqual(1, player.PauseCount);
        Assert.IsFalse(viewModel.IsPlaying);
        Assert.AreEqual("Paused: one.mp3", viewModel.PlaybackStatus, StringComparer.Ordinal);

        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreEqual(1, player.ResumeCount);
        Assert.IsTrue(viewModel.IsPlaying);
        Assert.AreEqual("Playing: one.mp3", viewModel.PlaybackStatus, StringComparer.Ordinal);
        Assert.HasCount(1, player.PlayedPaths);
    }

    [TestMethod]
    public async Task ToggleTrack_IgnoresNullAndStartsSelectedTrack()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);

        await viewModel.ToggleTrackCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.IsEmpty(player.PlayedPaths);

        await viewModel.ToggleTrackCommand.ExecuteAsync(tracks[1]).ConfigureAwait(false);

        Assert.AreSame(tracks[1], viewModel.SelectedTrack);
        Assert.AreEqual(tracks[1].FilePath, player.PlayedPaths.Single(), StringComparer.Ordinal);
    }

    [TestMethod]
    public async Task PlaybackBadge_TracksPlaybackStateTransitions()
    {
        var tracks = CreateTracks("one.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        using var playerScope = player;

        Assert.AreEqual("No folder", viewModel.PlaybackBadge, StringComparer.Ordinal);

        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreEqual("No folder", viewModel.PlaybackBadge, StringComparer.Ordinal);

        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        Assert.AreEqual("Ready", viewModel.PlaybackBadge, StringComparer.Ordinal);

        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreEqual("Playing", viewModel.PlaybackBadge, StringComparer.Ordinal);

        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreEqual("Paused", viewModel.PlaybackBadge, StringComparer.Ordinal);

        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreEqual("Playing", viewModel.PlaybackBadge, StringComparer.Ordinal);

        player.PlayResult = false;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreEqual("Error", viewModel.PlaybackBadge, StringComparer.Ordinal);
    }

    [TestMethod]
    public async Task PlaybackBadge_ReportsEmptyAndFolderError()
    {
        using var emptyViewModel = CreateViewModel(out var emptyPlayer, out _);
        using var emptyPlayerScope = emptyPlayer;
        _ = await emptyViewModel.LoadFolderAsync("music").ConfigureAwait(false);
        Assert.AreEqual("Empty", emptyViewModel.PlaybackBadge, StringComparer.Ordinal);

        using var errorViewModel = CreateViewModel(out var errorPlayer, out _, exception: new IOException("access denied"));
        using var errorPlayerScope = errorPlayer;
        _ = await errorViewModel.LoadFolderAsync("music").ConfigureAwait(false);
        Assert.AreEqual("Error", errorViewModel.PlaybackBadge, StringComparer.Ordinal);
    }
}