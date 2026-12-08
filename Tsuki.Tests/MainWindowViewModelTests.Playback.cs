using System.Diagnostics.CodeAnalysis;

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
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);

        await viewModel.PreviousCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreSame(tracks[1], viewModel.SelectedTrack);
        await viewModel.NextCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreSame(tracks[0], viewModel.SelectedTrack);
        await viewModel.PreviousCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreSame(tracks[1], viewModel.SelectedTrack);
        Assert.HasCount(3, player.PlayedPaths);
    }

    [TestMethod]
    public async Task NextAndPrevious_DoNothingWhenLibraryIsEmpty()
    {
        using var viewModel = CreateViewModel(out var player, out _);
        using var playerScope = player;

        await viewModel.NextCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        await viewModel.PreviousCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);

        Assert.IsEmpty(player.PlayedPaths);
    }

    [TestMethod]
    public async Task StartTrack_ReportsFalseResultAndClearsPlayingState()
    {
        var tracks = CreateTracks("one.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        player.PlayResult = false;

        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);

        Assert.IsFalse(tracks[0].IsPlaying);
        Assert.IsFalse(viewModel.IsPlaying);
        Assert.AreEqual("Could not play one.mp3", viewModel.PlaybackStatus, StringComparer.Ordinal);
    }

    [TestMethod]
    public async Task StartTrack_ReportsPlayerExceptionAndClearsPlayingState()
    {
        var tracks = CreateTracks("one.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        player.PlayException = new InvalidOperationException("decoder failed");

        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);

        Assert.IsFalse(tracks[0].IsPlaying);
        Assert.IsFalse(viewModel.IsPlaying);
        Assert.AreEqual("Could not play one.mp3: decoder failed", viewModel.PlaybackStatus, StringComparer.Ordinal);
    }

    [TestMethod]
    public async Task NewerPlayRequest_SupersedesBlockedEarlierRequest()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        var firstPlayEntered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var releaseFirstPlay = new ManualResetEventSlim();
        player.PlayHandler = path =>
        {
            if (string.Equals(path, tracks[0].FilePath, StringComparison.Ordinal))
            {
                _ = firstPlayEntered.TrySetResult(true);
                if (!releaseFirstPlay.Wait(TimeSpan.FromSeconds(5)))
                    throw new TimeoutException("Timed out waiting to release first playback.");
            }

            return true;
        };

        var firstPlay = viewModel.TogglePlayCommand.ExecuteAsync(parameter: null);
        try
        {
            _ = await firstPlayEntered.Task.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
            var nextPlay = viewModel.NextCommand.ExecuteAsync(parameter: null);
            releaseFirstPlay.Set();
            await Task.WhenAll(firstPlay, nextPlay).ConfigureAwait(false);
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
    public async Task PositionChanges_ClampAndDebounceSeekAndUpdateFormattedText()
    {
        using var viewModel = CreateViewModel(out var player, out var dispatcher);
        using var playerScope = player;
        player.Duration = TimeSpan.FromMinutes(2);
        player.RaisePositionChanged(TimeSpan.Zero);
        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));
        viewModel.PositionSeconds = 150;
        viewModel.PositionSeconds = -5;

        Assert.AreEqual("0:00", viewModel.PositionText, StringComparer.Ordinal);
        Assert.IsTrue(viewModel.IsSeekEnabled);
        Assert.IsEmpty(player.SoughtPositions);
        await Task.Delay(TimeSpan.FromMilliseconds(250)).ConfigureAwait(false);
        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));
        CollectionAssert.AreEqual(new[] { TimeSpan.Zero }, player.SoughtPositions.ToArray());
    }

    [TestMethod]
    public Task BeginSeek_IgnoresPlayerUpdatesAndCommitsOnlyFinalPosition()
    {
        using var viewModel = CreateViewModel(out var player, out var dispatcher);
        using var playerScope = player;
        player.Duration = TimeSpan.FromMinutes(2);
        player.RaisePositionChanged(TimeSpan.Zero);
        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));

        viewModel.BeginSeek();
        viewModel.PositionSeconds = 12;
        viewModel.PositionSeconds = 35;
        player.RaisePositionChanged(TimeSpan.FromSeconds(2));
        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));
        Assert.AreEqual(35d, viewModel.PositionSeconds);
        Assert.IsEmpty(player.SoughtPositions);

        viewModel.CommitSeek();
        CollectionAssert.AreEqual(new[] { TimeSpan.FromSeconds(35) }, player.SoughtPositions.ToArray());
        return Task.CompletedTask;
    }

    [TestMethod]
    public async Task PendingSeek_IsCancelledWhenPlaybackChangesOrViewModelDisposes()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3");
        using var viewModel = CreateViewModel(out var player, out var dispatcher, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        player.Duration = TimeSpan.FromMinutes(2);
        viewModel.PositionSeconds = 10;
        await viewModel.NextCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        await Task.Delay(TimeSpan.FromMilliseconds(200)).ConfigureAwait(false);
        dispatcher.RunPending();
        Assert.IsEmpty(player.SoughtPositions);

        player.Duration = TimeSpan.FromMinutes(2);
        viewModel.PositionSeconds = 20;
        await viewModel.ShutdownAsync().ConfigureAwait(false);
        await Task.Delay(TimeSpan.FromMilliseconds(200)).ConfigureAwait(false);
        dispatcher.RunPending();
        Assert.IsEmpty(player.SoughtPositions);
    }

    [TestMethod]
    public void PositionChanges_DoNotSeekWhenDurationIsZero()
    {
        using var viewModel = CreateViewModel(out var player, out _);
        using var playerScope = player;
        viewModel.PositionSeconds = 10;

        Assert.IsEmpty(player.SoughtPositions);
        Assert.IsFalse(viewModel.IsSeekEnabled);
    }
    [TestMethod]
    public void VolumeChanges_ClampPlayerVolumeToSupportedRange()
    {
        using var viewModel = CreateViewModel(out var player, out _);
        using var playerScope = player;

        viewModel.Volume = -20;
        Assert.AreEqual(0f, player.Volume);
        viewModel.Volume = 125;
        Assert.AreEqual(1f, player.Volume);
        viewModel.Volume = 35;
        Assert.AreEqual(VolumeCurve.ToLinearGain(0.35), player.Volume, 0.0001f);
    }

    [TestMethod]
    public void ToggleMute_TogglesAudioWithoutChangingVolumeLevel()
    {
        using var viewModel = CreateViewModel(out var player, out _);
        using var playerScope = player;
        viewModel.Volume = 42;

        viewModel.ToggleMuteCommand.Execute(parameter: null);

        Assert.IsTrue(viewModel.IsMuted);
        Assert.IsFalse(viewModel.IsPlaying);
        Assert.AreEqual(42, viewModel.Volume);
        Assert.AreEqual(0f, player.Volume);

        viewModel.ToggleMuteCommand.Execute(parameter: null);

        Assert.IsFalse(viewModel.IsMuted);
        Assert.AreEqual(42, viewModel.Volume);
        Assert.AreEqual(VolumeCurve.ToLinearGain(0.42), player.Volume, 0.0001f);
    }

    [TestMethod]
    public async Task NextAndPrevious_NavigateFilteredVisibleTracksWhenSearching()
    {
        var tracks = CreateTracks("alpha.mp3", "rock one.mp3", "beta.mp3", "rock two.mp3");
        using var viewModel = CreateViewModel(out var player, out var dispatcher, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        viewModel.SelectedTrack = tracks[1];
        viewModel.SearchText = "rock";
        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));

        await viewModel.NextCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreSame(tracks[3], viewModel.SelectedTrack);
        Assert.AreEqual(tracks[3].FilePath, player.PlayedPaths[^1], StringComparer.Ordinal);

        await viewModel.NextCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreSame(tracks[1], viewModel.SelectedTrack);

        await viewModel.PreviousCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreSame(tracks[3], viewModel.SelectedTrack);
    }

    [TestMethod]
    public async Task Next_StartsFirstFilteredTrackWhenCurrentTrackIsFilteredOut()
    {
        var tracks = CreateTracks("alpha.mp3", "rock one.mp3", "rock two.mp3");
        using var viewModel = CreateViewModel(out var player, out var dispatcher, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        viewModel.SelectedTrack = tracks[0];
        viewModel.SearchText = "rock";
        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));

        await viewModel.NextCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);

        Assert.AreSame(tracks[1], viewModel.SelectedTrack);
        Assert.AreEqual(tracks[1].FilePath, player.PlayedPaths[^1], StringComparer.Ordinal);
    }

    [TestMethod]
    public async Task NextAndPrevious_DoNothingWhenSearchMatchesNoTracks()
    {
        var tracks = CreateTracks("alpha.mp3", "beta.mp3");
        using var viewModel = CreateViewModel(out var player, out var dispatcher, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        viewModel.SearchText = "nomatch";
        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));

        await viewModel.NextCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        await viewModel.PreviousCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);

        Assert.IsEmpty(player.PlayedPaths);
    }

    [TestMethod]
    public void DispatcherUpdatesPositionAndFormatsHours()
    {
        using var viewModel = CreateViewModel(out var player, out var dispatcher);
        using var playerScope = player;
        player.Duration = TimeSpan.FromHours(2) + TimeSpan.FromMinutes(3) + TimeSpan.FromSeconds(4);
        var position = TimeSpan.FromMinutes(61) + TimeSpan.FromSeconds(9);
        Assert.AreEqual(1, player.PositionChangedSubscriberCount);
        player.RaisePositionChanged(position);

        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));

        Assert.AreEqual("2:03:04", viewModel.DurationText, StringComparer.Ordinal);
        Assert.AreEqual("1:01:09", viewModel.PositionText, StringComparer.Ordinal);
        Assert.AreEqual(player.Position.TotalSeconds, viewModel.PositionSeconds);
        Assert.IsTrue(viewModel.IsSeekEnabled);
    }

    [TestMethod]
    public async Task EndReached_AdvancesToNextTrack()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3");
        using var viewModel = CreateViewModel(out var player, out var dispatcher, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        var nextTrackStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        player.PlayHandler = path =>
        {
            if (string.Equals(path, tracks[1].FilePath, StringComparison.Ordinal))
                _ = nextTrackStarted.TrySetResult(true);

            return true;
        };

        player.RaiseEndReached();
        dispatcher.RunPending();
        _ = await nextTrackStarted.Task.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);

        Assert.AreSame(tracks[1], viewModel.SelectedTrack);
        Assert.AreEqual(tracks[1].FilePath, player.PlayedPaths[^1], StringComparer.Ordinal);
    }

    [TestMethod]
    public async Task LoadFolderAsync_CancelsInFlightPlayAndSerializesStop()
    {
        var tracks = CreateTracks("one.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        var playEntered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var releasePlay = new ManualResetEventSlim();
        player.PlayHandler = path =>
        {
            _ = playEntered.TrySetResult(true);
            return releasePlay.Wait(TimeSpan.FromSeconds(5));
        };

        var playTask = viewModel.TogglePlayCommand.ExecuteAsync(parameter: null);
        _ = await playEntered.Task.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);

        var loadTask = viewModel.LoadFolderAsync("music");
        Assert.IsFalse(loadTask.IsCompleted);
        releasePlay.Set();
        await Task.WhenAll(playTask, loadTask).ConfigureAwait(false);

        Assert.IsFalse(tracks[0].IsPlaying);
        Assert.IsNull(viewModel.SelectedTrack);
        Assert.AreEqual("Select a track, then press Play", viewModel.PlaybackStatus, StringComparer.Ordinal);
    }

    [TestMethod]
    public async Task ShutdownAsync_DoesNotStopPlayerOutsidePlaybackSemaphore()
    {
        var tracks = CreateTracks("one.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        var playEntered = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var releasePlay = new ManualResetEventSlim();
        player.PlayHandler = path =>
        {
            _ = playEntered.TrySetResult(true);
            return releasePlay.Wait(TimeSpan.FromSeconds(5));
        };

        var playTask = viewModel.TogglePlayCommand.ExecuteAsync(parameter: null);
        _ = await playEntered.Task.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
        var stopCountBeforeShutdown = player.StopCount;

        var shutdownTask = viewModel.ShutdownAsync().AsTask();
        Assert.AreEqual(stopCountBeforeShutdown, player.StopCount);

        releasePlay.Set();
        await Task.WhenAll(playTask, shutdownTask).ConfigureAwait(false);

        Assert.AreEqual(stopCountBeforeShutdown + 1, player.StopCount);
        Assert.IsTrue(player.IsDisposed);
        Assert.AreEqual(0, player.PositionChangedSubscriberCount);
    }

    [TestMethod]
    public async Task Dispose_StopsPlaybackAndUnsubscribesFromEndReached()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3");
        using var viewModel = CreateViewModel(out var player, out var dispatcher, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        player.RaisePositionChanged(TimeSpan.FromSeconds(3));
        dispatcher.RunPending();
        Assert.AreEqual("0:03", viewModel.PositionText, StringComparer.Ordinal);
        var stopCount = player.StopCount;

        await viewModel.ShutdownAsync().ConfigureAwait(false);
        player.RaiseEndReached();
        player.RaisePositionChanged(TimeSpan.FromSeconds(4));

        Assert.AreEqual(stopCount + 1, player.StopCount);
        Assert.HasCount(1, player.PlayedPaths);
        Assert.AreEqual(0, player.PositionChangedSubscriberCount);
        Assert.IsFalse(dispatcher.WaitAndRunPending(TimeSpan.FromMilliseconds(10)));
    }

    [TestMethod]
    public async Task Shuffle_VisitsAllTracksWithoutImmediateRepeatAndSupportsHistoryNavigation()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3", "three.mp3", "four.mp3");
        var step = 0;
        using var viewModel = CreateViewModel(
            out var player,
            out _,
            tracks,
            nextRandomIndex: count => (step++ * 3 + 1) % count);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);

        viewModel.ToggleShuffleCommand.Execute(parameter: null);
        Assert.IsTrue(viewModel.IsShuffleEnabled);

        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        var visited = new List<MusicTrack> { viewModel.SelectedTrack! };

        for (var i = 0; i < tracks.Length - 1; i++)
        {
            var previousTrack = viewModel.SelectedTrack;
            await viewModel.NextCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
            Assert.IsNotNull(viewModel.SelectedTrack);
            Assert.AreNotSame(previousTrack, viewModel.SelectedTrack);
            visited.Add(viewModel.SelectedTrack);
        }

        CollectionAssert.AreEquivalent(tracks, visited);

        // Previous walks back through shuffle history, and Next walks forward again.
        await viewModel.PreviousCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreSame(visited[^2], viewModel.SelectedTrack);
        await viewModel.NextCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreSame(visited[^1], viewModel.SelectedTrack);
    }

    [TestMethod]
    public async Task Shuffle_HandlesSingleTrackAndEmptyLibrary()
    {
        using var emptyViewModel = CreateViewModel(out var emptyPlayer, out _);
        using var emptyPlayerScope = emptyPlayer;
        emptyViewModel.ToggleShuffleCommand.Execute(parameter: null);
        await emptyViewModel.NextCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        await emptyViewModel.PreviousCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.IsEmpty(emptyPlayer.PlayedPaths);

        var singleTrack = CreateTracks("only.mp3");
        using var singleViewModel = CreateViewModel(out var singlePlayer, out _, singleTrack);
        using var singlePlayerScope = singlePlayer;
        _ = await singleViewModel.LoadFolderAsync("music").ConfigureAwait(false);
        singleViewModel.ToggleShuffleCommand.Execute(parameter: null);

        await singleViewModel.NextCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreSame(singleTrack[0], singleViewModel.SelectedTrack);
        Assert.HasCount(1, singlePlayer.PlayedPaths);
    }

    [TestMethod]
    [SuppressMessage(
        "Reliability",
        "CA2000",
        Justification = "The view model owns and disposes the injected hotkey service.")]
    public async Task ToggleShuffle_PersistsPreferenceAndLoadPreferencesRestoresWithoutSaving()
    {
        var settingsStore = new NullSettingsStore
        {
            Snapshot = new Tsuki.Core.Settings.SettingsSnapshot(
                LastMusicFolder: null,
                LastMusicTrack: null,
                WindowWidth: null,
                WindowHeight: null,
                WindowX: null,
                WindowY: null,
                Volume: null,
                IsMuted: null,
                PreviousShortcut: null,
                PlayPauseShortcut: null,
                NextShortcut: null,
                IsShuffleEnabled: true),
        };
        using var player = new StubAudioPlayer();
        var dispatcher = new QueuedDispatcher();
        using var viewModel = new MainWindowViewModel(
            new StubMusicLibrary([]),
            player,
            dispatcher,
            settingsStore,
            new StubGlobalHotkeyService());

        await viewModel.LoadPreferencesAsync().ConfigureAwait(false);
        Assert.IsTrue(viewModel.IsShuffleEnabled);
        Assert.AreEqual(0, settingsStore.ShuffleEnabledSaveCount);

        viewModel.ToggleShuffleCommand.Execute(parameter: null);
        Assert.IsFalse(viewModel.IsShuffleEnabled);
        Assert.AreEqual(1, settingsStore.ShuffleEnabledSaveCount);
    }

    [TestMethod]
    [SuppressMessage(
        "Reliability",
        "CA2000",
        Justification = "The view model owns and disposes the injected hotkey service.")]
    public async Task ToggleLoop_PersistsPreferenceAndLoadPreferencesRestoresWithoutSaving()
    {
        var settingsStore = new NullSettingsStore
        {
            Snapshot = new Tsuki.Core.Settings.SettingsSnapshot(
                LastMusicFolder: null,
                LastMusicTrack: null,
                WindowWidth: null,
                WindowHeight: null,
                WindowX: null,
                WindowY: null,
                Volume: null,
                IsMuted: null,
                PreviousShortcut: null,
                PlayPauseShortcut: null,
                NextShortcut: null,
                IsShuffleEnabled: null,
                IsLoopEnabled: true),
        };
        using var player = new StubAudioPlayer();
        var dispatcher = new QueuedDispatcher();
        using var viewModel = new MainWindowViewModel(
            new StubMusicLibrary([]),
            player,
            dispatcher,
            settingsStore,
            new StubGlobalHotkeyService());

        await viewModel.LoadPreferencesAsync().ConfigureAwait(false);
        Assert.IsTrue(viewModel.IsLoopEnabled);
        Assert.AreEqual(0, settingsStore.LoopEnabledSaveCount);

        viewModel.ToggleLoopCommand.Execute(parameter: null);
        Assert.IsFalse(viewModel.IsLoopEnabled);
        Assert.AreEqual(1, settingsStore.LoopEnabledSaveCount);
    }

    [TestMethod]
    public async Task EndReached_ReplaysCurrentTrackWhenLoopIsEnabledEvenWithShuffleAndSearchFilter()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3", "three.mp3");
        using var viewModel = CreateViewModel(out var player, out var dispatcher, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);

        viewModel.ToggleLoopCommand.Execute(parameter: null);
        viewModel.ToggleShuffleCommand.Execute(parameter: null);
        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.HasCount(1, player.PlayedPaths);

        viewModel.SearchText = "three";
        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));
        Assert.HasCount(1, viewModel.VisibleTracks);
        Assert.AreSame(tracks[2], viewModel.VisibleTracks[0]);

        var replayed = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        player.PlayHandler = path =>
        {
            _ = replayed.TrySetResult(true);
            return true;
        };

        player.RaiseEndReached();
        dispatcher.RunPending();
        _ = await replayed.Task.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);

        Assert.HasCount(2, player.PlayedPaths);
        Assert.AreEqual(tracks[0].FilePath, player.PlayedPaths[1], StringComparer.Ordinal);
        Assert.AreSame(tracks[0], viewModel.SelectedTrack);
        Assert.AreSame(tracks[0], viewModel.NowPlayingTrack);
    }

    [TestMethod]
    public async Task EndReached_AdvancesToNextTrackWhenLoopIsDisabled()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3");
        using var viewModel = CreateViewModel(out var player, out var dispatcher, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.IsFalse(viewModel.IsLoopEnabled);

        var nextTrackStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        player.PlayHandler = path =>
        {
            _ = nextTrackStarted.TrySetResult(true);
            return true;
        };

        player.RaiseEndReached();
        dispatcher.RunPending();
        _ = await nextTrackStarted.Task.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);

        Assert.AreSame(tracks[1], viewModel.SelectedTrack);
        Assert.AreEqual(tracks[1].FilePath, player.PlayedPaths[^1], StringComparer.Ordinal);
    }

    [TestMethod]
    public async Task NextAndPrevious_ChangeTracksWhenLoopIsEnabled()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3", "three.mp3");
        using var viewModel = CreateViewModel(out var player, out _, tracks);
        using var playerScope = player;
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        viewModel.ToggleLoopCommand.Execute(parameter: null);

        await viewModel.TogglePlayCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreSame(tracks[0], viewModel.SelectedTrack);

        await viewModel.NextCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreSame(tracks[1], viewModel.SelectedTrack);
        Assert.AreEqual(tracks[1].FilePath, player.PlayedPaths[^1], StringComparer.Ordinal);

        await viewModel.PreviousCommand.ExecuteAsync(parameter: null).ConfigureAwait(false);
        Assert.AreSame(tracks[0], viewModel.SelectedTrack);
        Assert.AreEqual(tracks[0].FilePath, player.PlayedPaths[^1], StringComparer.Ordinal);
    }

    [SuppressMessage(
        "Reliability",
        "CA2000",
        Justification = "The returned view model owns and disposes the injected hotkey service.")]
    private static MainWindowViewModel CreateViewModel(
        out StubAudioPlayer player,
        out QueuedDispatcher dispatcher,
        MusicTrack[]? tracks = null,
        Exception? exception = null,
        Func<int, int>? nextRandomIndex = null)
    {
        player = new StubAudioPlayer();
        dispatcher = new QueuedDispatcher();
        var hotkeyService = new StubGlobalHotkeyService();
        return new MainWindowViewModel(
            exception is null
                ? new StubMusicLibrary(tracks ?? [])
                : new StubMusicLibrary(exception),
            player,
            dispatcher,
            new NullSettingsStore(),
            hotkeyService,
            nextRandomIndex: nextRandomIndex);
    }

    private static MusicTrack[] CreateTracks(params string[] names)
    {
        return [.. names.Select(name => new MusicTrack(name))];
    }
}