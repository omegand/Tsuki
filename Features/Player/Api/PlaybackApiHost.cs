using System;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.Extensions.DependencyInjection;

namespace Tsuki.Features.Player.Api;

internal sealed class PlaybackApiHost : IAsyncDisposable
{
    private const int Port = 37831;
    private readonly WebApplication _app;

    public PlaybackApiHost(IPlaybackApiService playbackApiService, int port = Port)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            Args = [],
            ContentRootPath = AppContext.BaseDirectory,
        });
        _ = builder.WebHost.ConfigureKestrel(options =>
            options.Listen(IPAddress.Loopback, port));
        _ = builder.Services.AddProblemDetails();
        _ = builder.Services.AddOpenApi();
        _ = builder.Services.AddSingleton(playbackApiService);

        _app = builder.Build();
        _ = _app.UseExceptionHandler();
        _ = _app.UseStatusCodePages();
        _ = _app.MapOpenApi();
        _ = _app.MapPlaybackApi();
    }

    public Uri GetBaseAddress()
    {
        var address = _app.Services
            .GetRequiredService<IServer>()
            .Features.Get<IServerAddressesFeature>()?
            .Addresses
            .SingleOrDefault();
        return address is null
            ? throw new InvalidOperationException("The playback API host has no listening address.")
            : new Uri(address);
    }

    public Task StartAsync(CancellationToken cancellationToken = default)
    {
        return _app.StartAsync(cancellationToken);
    }

    [SuppressMessage(
        "Design",
        "MA0040:Use an overload with a CancellationToken",
        Justification = "Host shutdown must complete even when the host is stopping.")]
    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync(CancellationToken.None).ConfigureAwait(false);
        await _app.DisposeAsync().ConfigureAwait(false);
    }
}
