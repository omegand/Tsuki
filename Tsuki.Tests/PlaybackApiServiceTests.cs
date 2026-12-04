using Tsuki.Core.Library;
using Tsuki.Features.Player;
using Tsuki.Features.Player.Api;

namespace Tsuki.Tests;

[TestClass]
public sealed class PlaybackApiServiceTests
{
    [TestMethod]
    public async Task PlaybackCommands_ControlTracksAndReturnCurrentStatus()
    {
        var tracks = new[]
        {
            new MusicTrack("one.mp3"),
            new MusicTrack("two.mp3"),
        };
        using var player = new StubAudioPlayer();
        using var hotkeyService = new StubGlobalHotkeyService();
        var dispatcher = new QueuedDispatcher();
        using var viewModel = new MainWindowViewModel(
            new StubMusicLibrary(tracks),
            player,
            dispatcher,
            new NullSettingsStore(),
            hotkeyService);
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        var service = new PlaybackApiService(viewModel, dispatcher);

        var listedTracks = await InvokeAsync(
            service.GetTracksAsync(CancellationToken.None),
            dispatcher).ConfigureAwait(false);
        Assert.AreEqual(2, listedTracks.Count);
        Assert.AreEqual(0, listedTracks[0].Index);
        Assert.AreEqual("one.mp3", listedTracks[0].Name, StringComparer.Ordinal);

        var started = await InvokeAsync(
            service.PlayAsync(1, CancellationToken.None),
            dispatcher).ConfigureAwait(false);
        Assert.AreEqual(1, started?.CurrentTrack?.Index);
        Assert.IsTrue(started?.IsPlaying);

        var paused = await InvokeAsync(
            service.PauseAsync(CancellationToken.None),
            dispatcher).ConfigureAwait(false);
        Assert.IsTrue(paused.IsPaused);

        var resumed = await InvokeAsync(
            service.PlayAsync(trackIndex: null, CancellationToken.None),
            dispatcher).ConfigureAwait(false);
        Assert.IsTrue(resumed?.IsPlaying);
        Assert.AreEqual(1, player.PlayedPaths.Count);

        var next = await InvokeAsync(
            service.NextAsync(CancellationToken.None),
            dispatcher).ConfigureAwait(false);
        Assert.AreEqual(0, next.CurrentTrack?.Index);

        var previous = await InvokeAsync(
            service.PreviousAsync(CancellationToken.None),
            dispatcher).ConfigureAwait(false);
        Assert.AreEqual(1, previous.CurrentTrack?.Index);

        var volume = await InvokeAsync(
            service.SetVolumeAsync(0.35, CancellationToken.None),
            dispatcher).ConfigureAwait(false);
        Assert.AreEqual(0.35, volume.Volume, 0.0001);
        Assert.AreEqual(0.35f, player.Volume, 0.0001f);
    }

    [TestMethod]
    public async Task PlayAsync_ReturnsNullForUnknownTrackIndex()
    {
        using var player = new StubAudioPlayer();
        using var hotkeyService = new StubGlobalHotkeyService();
        var dispatcher = new QueuedDispatcher();
        using var viewModel = new MainWindowViewModel(
            new StubMusicLibrary(new MusicTrack("one.mp3")),
            player,
            dispatcher,
            new NullSettingsStore(),
            hotkeyService);
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        var service = new PlaybackApiService(viewModel, dispatcher);

        var status = await InvokeAsync(
            service.PlayAsync(4, CancellationToken.None),
            dispatcher).ConfigureAwait(false);

        Assert.IsNull(status);
        Assert.AreEqual(0, player.PlayedPaths.Count);
    }

    private static async Task<T> InvokeAsync<T>(Task<T> operation, QueuedDispatcher dispatcher)
    {
        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));
        return await operation.WaitAsync(TimeSpan.FromSeconds(2)).ConfigureAwait(false);
    }
}
