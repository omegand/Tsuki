using System.Net;
using System.Diagnostics;
using Tsuki.Core.Library;
using Tsuki.Features.Player;
using Tsuki.Features.Player.Api;

namespace Tsuki.Tests;

[TestClass]
public sealed class PlaybackApiEndpointTests
{
    [TestMethod]
    public async Task Host_ExposesOpenApiAndPlaybackRoutesOnLoopback()
    {
        var dispatcher = new QueuedDispatcher();
        using var player = new StubAudioPlayer();
        using var hotkeyService = new StubGlobalHotkeyService();
        using var viewModel = new MainWindowViewModel(
            new StubMusicLibrary(new MusicTrack("one.mp3")),
            player,
            dispatcher,
            new NullSettingsStore(),
            hotkeyService);
        _ = await viewModel.LoadFolderAsync("music").ConfigureAwait(false);
        var apiHost = new PlaybackApiHost(
            new PlaybackApiService(viewModel, dispatcher),
            port: 0);
        await using (apiHost.ConfigureAwait(false))
        {
            await apiHost.StartAsync().ConfigureAwait(false);
            using var handler = new SocketsHttpHandler { UseProxy = false };
            using var client = new HttpClient(handler) { BaseAddress = apiHost.GetBaseAddress() };

            using var openApiResponse = await client.GetAsync(new Uri("/openapi/v1.json", UriKind.Relative)).ConfigureAwait(false);
            Assert.AreEqual(HttpStatusCode.OK, openApiResponse.StatusCode);
            var openApi = await openApiResponse.Content.ReadAsStringAsync().ConfigureAwait(false);
            StringAssert.Contains(openApi, "/api/player/play", StringComparison.Ordinal);

            using var tracksResponse = await CompleteRequestAsync(
                client.GetAsync(new Uri("/api/tracks", UriKind.Relative)),
                dispatcher).ConfigureAwait(false);
            Assert.AreEqual(HttpStatusCode.OK, tracksResponse.StatusCode);
            var tracks = await tracksResponse.Content.ReadFromJsonAsync<TrackResponse[]>().ConfigureAwait(false);
            Assert.IsNotNull(tracks);
            Assert.AreEqual("one.mp3", tracks[0].Name, StringComparer.Ordinal);

            using var statusResponse = await CompleteRequestAsync(
                client.GetAsync(new Uri("/api/player/", UriKind.Relative)),
                dispatcher).ConfigureAwait(false);
            Assert.AreEqual(HttpStatusCode.OK, statusResponse.StatusCode);

            using var playResponse = await CompleteRequestAsync(
                client.PostAsync(new Uri("/api/tracks/0/play", UriKind.Relative), content: null),
                dispatcher).ConfigureAwait(false);
            Assert.AreEqual(HttpStatusCode.OK, playResponse.StatusCode);

            using var invalidSeekResponse = await CompleteRequestAsync(
                client.PostAsJsonAsync("/api/player/seek", new SeekRequest(-1)),
                dispatcher).ConfigureAwait(false);
            Assert.AreEqual(HttpStatusCode.BadRequest, invalidSeekResponse.StatusCode);

            using var missingTrackResponse = await CompleteRequestAsync(
                client.PostAsync(new Uri("/api/tracks/9/play", UriKind.Relative), content: null),
                dispatcher).ConfigureAwait(false);
            Assert.AreEqual(HttpStatusCode.NotFound, missingTrackResponse.StatusCode);
        }
    }

    private static async Task<HttpResponseMessage> CompleteRequestAsync(
        Task<HttpResponseMessage> request,
        QueuedDispatcher dispatcher)
    {
        var timeout = Stopwatch.StartNew();
        while (!request.IsCompleted && timeout.Elapsed < TimeSpan.FromSeconds(5))
        {
            _ = dispatcher.WaitAndRunPending(TimeSpan.FromMilliseconds(100));
        }

        Assert.IsTrue(request.IsCompleted, "The HTTP request did not complete after dispatching UI work.");
        return await request.WaitAsync(TimeSpan.FromSeconds(5)).ConfigureAwait(false);
    }
}
