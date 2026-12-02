using System.Net;
using System.Net.Http.Json;
using System.Diagnostics;
using Tsuki.Common.Threading;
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
        using var viewModel = new MainWindowViewModel(
            new StubMusicLibrary(new MusicTrack("one.mp3")),
            new StubAudioPlayer(),
            dispatcher);
        await viewModel.LoadFolderAsync("music");
        await using var apiHost = new PlaybackApiHost(
            new PlaybackApiService(viewModel, dispatcher),
            port: 0);
        await apiHost.StartAsync();
        using var client = new HttpClient { BaseAddress = apiHost.GetBaseAddress() };

        using var openApiResponse = await client.GetAsync("/openapi/v1.json");
        Assert.AreEqual(HttpStatusCode.OK, openApiResponse.StatusCode);
        var openApi = await openApiResponse.Content.ReadAsStringAsync();
        StringAssert.Contains(openApi, "/api/player/play");

        using var tracksResponse = await CompleteRequestAsync(
            client.GetAsync("/api/tracks"),
            dispatcher);
        Assert.AreEqual(HttpStatusCode.OK, tracksResponse.StatusCode);
        var tracks = await tracksResponse.Content.ReadFromJsonAsync<TrackResponse[]>();
        Assert.IsNotNull(tracks);
        Assert.AreEqual("one.mp3", tracks[0].Name);

        using var statusResponse = await CompleteRequestAsync(
            client.GetAsync("/api/player/"),
            dispatcher);
        Assert.AreEqual(HttpStatusCode.OK, statusResponse.StatusCode);

        using var playResponse = await CompleteRequestAsync(
            client.PostAsync("/api/tracks/0/play", content: null),
            dispatcher);
        Assert.AreEqual(HttpStatusCode.OK, playResponse.StatusCode);

        using var invalidSeekResponse = await CompleteRequestAsync(
            client.PostAsJsonAsync("/api/player/seek", new SeekRequest(-1)),
            dispatcher);
        Assert.AreEqual(HttpStatusCode.BadRequest, invalidSeekResponse.StatusCode);

        using var missingTrackResponse = await CompleteRequestAsync(
            client.PostAsync("/api/tracks/9/play", content: null),
            dispatcher);
        Assert.AreEqual(HttpStatusCode.NotFound, missingTrackResponse.StatusCode);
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
        return await request.WaitAsync(TimeSpan.FromSeconds(5));
    }
}
