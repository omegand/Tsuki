namespace Tsuki.Features.Player.Api;

/// <summary>Track metadata returned by the playback API.</summary>
internal sealed record TrackResponse(
    int Index,
    string Name,
    string DisplayName,
    bool IsPlaying);
