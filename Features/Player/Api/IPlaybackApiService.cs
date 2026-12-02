using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Tsuki.Features.Player.Api;

internal interface IPlaybackApiService
{
    Task<PlayerStatusResponse> GetStatusAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<TrackResponse>> GetTracksAsync(CancellationToken cancellationToken);

    Task<PlayerStatusResponse?> PlayAsync(int? trackIndex, CancellationToken cancellationToken);

    Task<PlayerStatusResponse> PauseAsync(CancellationToken cancellationToken);

    Task<PlayerStatusResponse> NextAsync(CancellationToken cancellationToken);

    Task<PlayerStatusResponse> PreviousAsync(CancellationToken cancellationToken);

    Task<PlayerStatusResponse> SeekAsync(double positionSeconds, CancellationToken cancellationToken);

    Task<PlayerStatusResponse> SetVolumeAsync(double volume, CancellationToken cancellationToken);
}
