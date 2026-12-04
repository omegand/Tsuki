using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Routing;

namespace Tsuki.Features.Player.Api;

internal static class PlaybackApiEndpoints
{
    public static WebApplication MapPlaybackApi(this WebApplication app)
    {
        var player = app.MapGroup("/api/player").WithTags("Player");

        MapReadEndpoints(app, player);
        MapPlaybackEndpoints(player);
        MapSeekEndpoint(player);
        MapVolumeEndpoint(player);
        return app;
    }

    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026",
        Justification = "ASP.NET Core 11 minimal route handlers require reflection to generate OpenAPI metadata; the opt-in API preserves those endpoints.")]
    [UnconditionalSuppressMessage(
        "AOT",
        "IL3050",
        Justification = "ASP.NET Core 11 minimal route handlers require runtime code generation for OpenAPI metadata; the opt-in API preserves those endpoints.")]
    private static void MapReadEndpoints(WebApplication app, RouteGroupBuilder player)
    {
        _ = player.MapGet("/", GetStatusAsync)
            .WithName("GetPlayerStatus")
            .WithSummary("Get current playback status")
            .WithDescription("Returns current track, playback state, position, duration, volume, and status text.");

        _ = app.MapGet("/api/tracks", GetTracksAsync)
            .WithName("GetTracks")
            .WithTags("Tracks")
            .WithSummary("List loaded tracks")
            .WithDescription("Returns tracks from the folder currently loaded in Tsuki.");

        _ = app.MapPost("/api/tracks/{index:int}/play", PlayTrackAsync)
            .WithName("PlayTrack")
            .WithTags("Tracks")
            .WithSummary("Play a loaded track")
            .WithDescription("Plays the track at the zero-based index returned by GET /api/tracks.")
            .Produces<PlayerStatusResponse>()
            .Produces(StatusCodes.Status404NotFound);
    }

    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026",
        Justification = "ASP.NET Core 11 minimal route handlers require reflection to generate OpenAPI metadata; the opt-in API preserves those endpoints.")]
    [UnconditionalSuppressMessage(
        "AOT",
        "IL3050",
        Justification = "ASP.NET Core 11 minimal route handlers require runtime code generation for OpenAPI metadata; the opt-in API preserves those endpoints.")]
    private static void MapPlaybackEndpoints(RouteGroupBuilder player)
    {
        _ = player.MapPost("/play", PlayOrResumeAsync)
            .WithName("PlayOrResume")
            .WithSummary("Play or resume the selected track")
            .WithDescription("Starts the selected track, or the first loaded track when none is selected.")
            .Produces<PlayerStatusResponse>();

        _ = player.MapPost("/pause", PauseAsync)
            .WithName("PausePlayback")
            .WithSummary("Pause playback")
            .WithDescription("Pauses the current track if it is playing.")
            .Produces<PlayerStatusResponse>();

        _ = player.MapPost("/next", NextAsync)
            .WithName("PlayNextTrack")
            .WithSummary("Play next track")
            .WithDescription("Advances to the next loaded track, wrapping to the first track.")
            .Produces<PlayerStatusResponse>();

        _ = player.MapPost("/previous", PreviousAsync)
            .WithName("PlayPreviousTrack")
            .WithSummary("Play previous track")
            .WithDescription("Moves to the previous loaded track, wrapping to the last track.")
            .Produces<PlayerStatusResponse>();
    }

    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026",
        Justification = "ASP.NET Core 11 minimal route handlers require reflection to generate OpenAPI metadata; the opt-in API preserves those endpoints.")]
    [UnconditionalSuppressMessage(
        "AOT",
        "IL3050",
        Justification = "ASP.NET Core 11 minimal route handlers require runtime code generation for OpenAPI metadata; the opt-in API preserves those endpoints.")]
    private static void MapSeekEndpoint(RouteGroupBuilder player)
    {
        _ = player.MapPost("/seek", SeekAsync)
            .WithName("SeekPlayback")
            .WithSummary("Seek within the current track")
            .WithDescription("Sets playback position in seconds; values beyond track duration are clamped.")
            .Produces<PlayerStatusResponse>()
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest);
    }

    [UnconditionalSuppressMessage(
        "Trimming",
        "IL2026",
        Justification = "ASP.NET Core 11 minimal route handlers require reflection to generate OpenAPI metadata; the opt-in API preserves those endpoints.")]
    [UnconditionalSuppressMessage(
        "AOT",
        "IL3050",
        Justification = "ASP.NET Core 11 minimal route handlers require runtime code generation for OpenAPI metadata; the opt-in API preserves those endpoints.")]
    private static void MapVolumeEndpoint(RouteGroupBuilder player)
    {
        _ = player.MapPut("/volume", SetVolumeAsync)
            .WithName("SetPlaybackVolume")
            .WithSummary("Set playback volume")
            .WithDescription("Sets playback volume from zero to one.")
            .Produces<PlayerStatusResponse>()
            .Produces<ProblemDetails>(StatusCodes.Status400BadRequest);
    }

    private static Task<PlayerStatusResponse> GetStatusAsync(
        IPlaybackApiService service,
        CancellationToken cancellationToken)
    {
        return service.GetStatusAsync(cancellationToken);
    }

    private static Task<IReadOnlyList<TrackResponse>> GetTracksAsync(
        IPlaybackApiService service,
        CancellationToken cancellationToken)
    {
        return service.GetTracksAsync(cancellationToken);
    }

    private static async Task<Results<Ok<PlayerStatusResponse>, NotFound>> PlayTrackAsync(
        int index,
        IPlaybackApiService service,
        CancellationToken cancellationToken)
    {
        var status = await service.PlayAsync(index, cancellationToken).ConfigureAwait(false);
        return status is null ? TypedResults.NotFound() : TypedResults.Ok(status);
    }

    private static async Task<Ok<PlayerStatusResponse>> PlayOrResumeAsync(
        IPlaybackApiService service,
        CancellationToken cancellationToken)
    {
        var status = await service.PlayAsync(trackIndex: null, cancellationToken).ConfigureAwait(false);
        return TypedResults.Ok(status
            ?? throw new InvalidOperationException("Playing without a track index cannot fail validation."));
    }

    private static async Task<Ok<PlayerStatusResponse>> PauseAsync(
        IPlaybackApiService service,
        CancellationToken cancellationToken)
    {
        return TypedResults.Ok(await service.PauseAsync(cancellationToken).ConfigureAwait(false));
    }

    private static async Task<Ok<PlayerStatusResponse>> NextAsync(
        IPlaybackApiService service,
        CancellationToken cancellationToken)
    {
        return TypedResults.Ok(await service.NextAsync(cancellationToken).ConfigureAwait(false));
    }

    private static async Task<Ok<PlayerStatusResponse>> PreviousAsync(
        IPlaybackApiService service,
        CancellationToken cancellationToken)
    {
        return TypedResults.Ok(await service.PreviousAsync(cancellationToken).ConfigureAwait(false));
    }

    private static async Task<Results<Ok<PlayerStatusResponse>, BadRequest<ProblemDetails>>> SeekAsync(
        SeekRequest request,
        IPlaybackApiService service,
        CancellationToken cancellationToken)
    {
        if (!double.IsFinite(request.PositionSeconds) || request.PositionSeconds < 0)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid playback position",
                Detail = "PositionSeconds must be a finite, non-negative number.",
            });
        }

        var status = await service.SeekAsync(request.PositionSeconds, cancellationToken)
            .ConfigureAwait(false);
        return TypedResults.Ok(status);
    }

    private static async Task<Results<Ok<PlayerStatusResponse>, BadRequest<ProblemDetails>>> SetVolumeAsync(
        VolumeRequest request,
        IPlaybackApiService service,
        CancellationToken cancellationToken)
    {
        if (!double.IsFinite(request.Volume) || request.Volume is < 0 or > 1)
        {
            return TypedResults.BadRequest(new ProblemDetails
            {
                Status = StatusCodes.Status400BadRequest,
                Title = "Invalid volume",
                Detail = "Volume must be a finite number from zero to one.",
            });
        }

        var status = await service.SetVolumeAsync(request.Volume, cancellationToken)
            .ConfigureAwait(false);
        return TypedResults.Ok(status);
    }
}
