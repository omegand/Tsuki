namespace Tsuki.Features.Player.Api;

/// <summary>Current playback state returned by the playback API.</summary>
internal sealed record PlayerStatusResponse(
    TrackResponse? CurrentTrack,
    bool IsPlaying,
    bool IsPaused,
    double PositionSeconds,
    double DurationSeconds,
    double Volume,
    string Status);
