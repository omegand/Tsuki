using Tsuki.Core.Audio;
using Tsuki.Core.Library;
using Tsuki.Features.Player;

namespace Tsuki.Tests;

public sealed partial class MainWindowViewModelTests
{
    [TestMethod]
    public async Task NextAndPrevious_WrapAroundAndChooseLastTrackWhenPreviousStartsUnselected()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        await viewModel.LoadFolderAsync("music");

        await viewModel.PreviousCommand.ExecuteAsync(null);
        Assert.AreSame(tracks[1], viewModel.SelectedTrack);
        await viewModel.NextCommand.ExecuteAsync(null);
        Assert.AreSame(tracks[0], viewModel.SelectedTrack);
        await viewModel.PreviousCommand.ExecuteAsync(null);
        Assert.AreSame(tracks[1], viewModel.SelectedTrack);
        Assert.AreEqual(3, player.PlayedPaths.Count);
    }

    [TestMethod]
    public async Task NextAndPrevious_DoNothingWhenLibraryIsEmpty()
    {
        using var viewModel = CreateViewModel(out var player, out _);

        await viewModel.NextCommand.ExecuteAsync(null);
        await viewModel.PreviousCommand.ExecuteAsync(null);

        Assert.AreEqual(0, player.PlayedPaths.Count);
    }

    [TestMethod]
    public async Task StartTrack_ReportsFalseResultAndClearsPlayingState()
    {
        var tracks = CreateTracks("one.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        await viewModel.LoadFolderAsync("music");
        player.PlayResult = false;

        await viewModel.TogglePlayCommand.ExecuteAsync(null);

        Assert.IsFalse(tracks[0].IsPlaying);
        Assert.AreEqual("Play", viewModel.PlayButtonText);
        Assert.AreEqual("Could not play one.mp3", viewModel.PlaybackStatus);
    }

    [TestMethod]
    public async Task StartTrack_ReportsPlayerExceptionAndClearsPlayingState()
    {
        var tracks = CreateTracks("one.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        await viewModel.LoadFolderAsync("music");
        player.PlayException = new InvalidOperationException("decoder failed");

        await viewModel.TogglePlayCommand.ExecuteAsync(null);

        Assert.IsFalse(tracks[0].IsPlaying);
        Assert.AreEqual("Play", viewModel.PlayButtonText);
        Assert.AreEqual("Could not play one.mp3: decoder failed", viewModel.PlaybackStatus);
    }

    [TestMethod]
    public async Task NewerPlayRequest_SupersedesBlockedEarlierRequest()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        await viewModel.LoadFolderAsync("music");
        var firstPlayEntered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var releaseFirstPlay = new ManualResetEventSlim();
        player.PlayHandler = path =>
        {
            if (path == tracks[0].FilePath)
            {
                firstPlayEntered.TrySetResult(true);
                if (!releaseFirstPlay.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("Timed out waiting to release first playback.");
                }
            }

            return true;
        };

        var firstPlay = viewModel.TogglePlayCommand.ExecuteAsync(null);
        try
        {
            await firstPlayEntered.Task.WaitAsync(TimeSpan.FromSeconds(2));
            var nextPlay = viewModel.NextCommand.ExecuteAsync(null);
            releaseFirstPlay.Set();
            await Task.WhenAll(firstPlay, nextPlay);
        }
        finally
        {
            releaseFirstPlay.Set();
        }

        CollectionAssert.AreEqual(
            new[] { tracks[0].FilePath, tracks[1].FilePath },
            player.PlayedPaths.ToArray());
        Assert.AreSame(tracks[1], viewModel.SelectedTrack);
        Assert.IsTrue(tracks[1].IsPlaying);
        Assert.IsFalse(tracks[0].IsPlaying);
    }

    [TestMethod]
    public async Task PositionChanges_ClampSeekAndUpdateFormattedText()
    {
        using var viewModel = CreateViewModel(out var player, out var dispatcher);
        player.Duration = TimeSpan.FromMinutes(2);
        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));
        viewModel.PositionSeconds = 150;
        viewModel.PositionSeconds = -5;

        CollectionAssert.AreEqual(
            new[] { TimeSpan.FromMinutes(2), TimeSpan.Zero },
            player.SoughtPositions.ToArray());
        Assert.AreEqual("0:00", viewModel.PositionText);
        Assert.IsTrue(viewModel.IsSeekEnabled);
    }

    [TestMethod]
    public void PositionChanges_DoNotSeekWhenDurationIsZero()
    {
        using var viewModel = CreateViewModel(out var player, out _);
        viewModel.PositionSeconds = 10;

        Assert.AreEqual(0, player.SoughtPositions.Count);
        Assert.IsFalse(viewModel.IsSeekEnabled);
    }

    [TestMethod]
    public void VolumeChanges_ClampPlayerVolumeToSupportedRange()
    {
        using var viewModel = CreateViewModel(out var player, out _);

        viewModel.Volume = -20;
        Assert.AreEqual(0f, player.Volume);
        viewModel.Volume = 125;
        Assert.AreEqual(1f, player.Volume);
        viewModel.Volume = 35;
        Assert.AreEqual(0.35f, player.Volume, 0.0001f);
    }

    [TestMethod]
    public void ToggleMute_TogglesAudioWithoutChangingVolumeLevel()
    {
        using var viewModel = CreateViewModel(out var player, out _);
        viewModel.Volume = 42;

        viewModel.ToggleMuteCommand.Execute(null);

        Assert.IsTrue(viewModel.IsMuted);
        Assert.AreEqual(42, viewModel.Volume);
        Assert.AreEqual(0f, player.Volume);
        Assert.IsFalse(viewModel.ShowVolumeIcon);
        Assert.IsTrue(viewModel.ShowMuteIcon);

        viewModel.ToggleMuteCommand.Execute(null);

        Assert.IsFalse(viewModel.IsMuted);
        Assert.AreEqual(42, viewModel.Volume);
        Assert.AreEqual(0.42f, player.Volume, 0.0001f);
        Assert.IsTrue(viewModel.ShowVolumeIcon);
        Assert.IsFalse(viewModel.ShowMuteIcon);
    }

    [TestMethod]
    public async Task NextAndPrevious_NavigateFilteredVisibleTracksWhenSearching()
    {
        var tracks = CreateTracks("alpha.mp3", "rock one.mp3", "beta.mp3", "rock two.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        await viewModel.LoadFolderAsync("music");
        viewModel.SelectedTrack = tracks[1];
        viewModel.SearchText = "rock";

        await viewModel.NextCommand.ExecuteAsync(null);
        Assert.AreSame(tracks[3], viewModel.SelectedTrack);
        Assert.AreEqual(tracks[3].FilePath, player.PlayedPaths[^1]);

        await viewModel.NextCommand.ExecuteAsync(null);
        Assert.AreSame(tracks[1], viewModel.SelectedTrack);

        await viewModel.PreviousCommand.ExecuteAsync(null);
        Assert.AreSame(tracks[3], viewModel.SelectedTrack);
    }

    [TestMethod]
    public async Task Next_StartsFirstFilteredTrackWhenCurrentTrackIsFilteredOut()
    {
        var tracks = CreateTracks("alpha.mp3", "rock one.mp3", "rock two.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        await viewModel.LoadFolderAsync("music");
        viewModel.SelectedTrack = tracks[0];
        viewModel.SearchText = "rock";

        await viewModel.NextCommand.ExecuteAsync(null);

        Assert.AreSame(tracks[1], viewModel.SelectedTrack);
        Assert.AreEqual(tracks[1].FilePath, player.PlayedPaths[^1]);
    }

    [TestMethod]
    public async Task NextAndPrevious_DoNothingWhenSearchMatchesNoTracks()
    {
        var tracks = CreateTracks("alpha.mp3", "beta.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        await viewModel.LoadFolderAsync("music");
        viewModel.SearchText = "nomatch";

        await viewModel.NextCommand.ExecuteAsync(null);
        await viewModel.PreviousCommand.ExecuteAsync(null);

        Assert.AreEqual(0, player.PlayedPaths.Count);
    }

    [TestMethod]
    public void DispatcherUpdatesPositionAndFormatsHours()
    {
        using var viewModel = CreateViewModel(out var player, out var dispatcher);
        player.Duration = TimeSpan.FromHours(2) + TimeSpan.FromMinutes(3) + TimeSpan.FromSeconds(4);
        player.Position = TimeSpan.FromMinutes(61) + TimeSpan.FromSeconds(9);

        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));

        Assert.AreEqual("2:03:04", viewModel.DurationText);
        Assert.AreEqual("1:01:09", viewModel.PositionText);
        Assert.AreEqual(player.Position.TotalSeconds, viewModel.PositionSeconds);
        Assert.IsTrue(viewModel.IsSeekEnabled);
    }

    [TestMethod]
    public async Task EndReached_AdvancesToNextTrack()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3");
        using var viewModel = CreateViewModel(out var player, out var dispatcher, tracks);
        await viewModel.LoadFolderAsync("music");
        await viewModel.TogglePlayCommand.ExecuteAsync(null);
        var nextTrackStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        player.PlayHandler = path =>
        {
            if (path == tracks[1].FilePath)
            {
                nextTrackStarted.TrySetResult(true);
            }

            return true;
        };

        player.RaiseEndReached();
        dispatcher.RunPending();
        await nextTrackStarted.Task.WaitAsync(TimeSpan.FromSeconds(2));

        Assert.AreSame(tracks[1], viewModel.SelectedTrack);
        Assert.AreEqual(tracks[1].FilePath, player.PlayedPaths[^1]);
    }

    [TestMethod]
    public async Task Dispose_StopsPlaybackAndUnsubscribesFromEndReached()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3");
        var viewModel = CreateViewModel(out var player, out var dispatcher, tracks);
        await viewModel.LoadFolderAsync("music");
        await viewModel.TogglePlayCommand.ExecuteAsync(null);
        var stopCount = player.StopCount;

        viewModel.Dispose();
        player.RaiseEndReached();
        dispatcher.RunPending();

        Assert.AreEqual(stopCount + 1, player.StopCount);
        Assert.AreEqual(1, player.PlayedPaths.Count);
    }

    private static MainWindowViewModel CreateViewModel(
        out StubAudioPlayer player,
        out QueuedDispatcher dispatcher,
        MusicTrack[]? tracks = null,
        Exception? exception = null)
    {
        player = new StubAudioPlayer();
        dispatcher = new QueuedDispatcher();
        return new MainWindowViewModel(
            exception is null
                ? new StubMusicLibrary(tracks ?? [])
                : new StubMusicLibrary(exception),
            player,
            dispatcher);
    }

    private static MusicTrack[] CreateTracks(params string[] names) =>
        names.Select(name => new MusicTrack(name)).ToArray();
}
