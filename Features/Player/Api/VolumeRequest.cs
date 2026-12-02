namespace Tsuki.Features.Player.Api;

/// <summary>Playback volume requested by an API client, from zero to one.</summary>
internal sealed record VolumeRequest(double Volume);
