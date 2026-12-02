namespace Tsuki.Features.Player.Api;

/// <summary>Playback position requested by an API client, in seconds.</summary>
internal sealed record SeekRequest(double PositionSeconds);
