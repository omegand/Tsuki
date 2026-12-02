using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Tsuki.Common.Threading;

namespace Tsuki.Features.Player.Api;

internal sealed class PlaybackApiService(
    MainWindowViewModel viewModel,
    IMainThreadDispatcher dispatcher) : IPlaybackApiService
{
    public Task<PlayerStatusResponse> GetStatusAsync(CancellationToken cancellationToken)
    {
        return OnUiThreadAsync(() => Task.FromResult(BuildStatus()), cancellationToken);
    }

    public Task<IReadOnlyList<TrackResponse>> GetTracksAsync(CancellationToken cancellationToken)
    {
        return OnUiThreadAsync<IReadOnlyList<TrackResponse>>(
            () => Task.FromResult<IReadOnlyList<TrackResponse>>(
                [
                    .. viewModel.Tracks.Select(CreateTrackResponse),
                ]),
            cancellationToken);
    }

    public Task<PlayerStatusResponse?> PlayAsync(
        int? trackIndex,
        CancellationToken cancellationToken)
    {
        return OnUiThreadAsync(async () =>
        {
            var validTrack = await viewModel.PlayFromApiAsync(trackIndex).ConfigureAwait(true);
            return validTrack ? BuildStatus() : null;
        }, cancellationToken);
    }

    public Task<PlayerStatusResponse> PauseAsync(CancellationToken cancellationToken)
    {
        return OnUiThreadAsync(() =>
        {
            viewModel.PauseFromApi();
            return Task.FromResult(BuildStatus());
        }, cancellationToken);
    }

    public Task<PlayerStatusResponse> NextAsync(CancellationToken cancellationToken)
    {
        return OnUiThreadAsync(async () =>
        {
            await viewModel.NextFromApiAsync().ConfigureAwait(true);
            return BuildStatus();
        }, cancellationToken);
    }

    public Task<PlayerStatusResponse> PreviousAsync(CancellationToken cancellationToken)
    {
        return OnUiThreadAsync(async () =>
        {
            await viewModel.PreviousFromApiAsync().ConfigureAwait(true);
            return BuildStatus();
        }, cancellationToken);
    }

    public Task<PlayerStatusResponse> SeekAsync(
        double positionSeconds,
        CancellationToken cancellationToken)
    {
        return OnUiThreadAsync(() =>
        {
            viewModel.SeekFromApi(positionSeconds);
            return Task.FromResult(BuildStatus());
        }, cancellationToken);
    }

    public Task<PlayerStatusResponse> SetVolumeAsync(
        double volume,
        CancellationToken cancellationToken)
    {
        return OnUiThreadAsync(() =>
        {
            viewModel.SetVolumeFromApi(volume);
            return Task.FromResult(BuildStatus());
        }, cancellationToken);
    }

    private PlayerStatusResponse BuildStatus()
    {
        var currentTrack = viewModel.Tracks
            .Select(CreateTrackResponse)
            .FirstOrDefault(track => track.IsPlaying);

        return new PlayerStatusResponse(
            currentTrack,
            viewModel.IsApiPlaying,
            viewModel.IsApiPaused,
            viewModel.PositionSeconds,
            viewModel.DurationSeconds,
            viewModel.Volume / 100,
            viewModel.PlaybackStatus);
    }

    private static TrackResponse CreateTrackResponse(
        Tsuki.Core.Library.MusicTrack track,
        int index)
    {
        return new TrackResponse(index, track.Name, track.DisplayName, track.IsPlaying);
    }

    private Task<T> OnUiThreadAsync<T>(Func<Task<T>> action, CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return Task.FromCanceled<T>(cancellationToken);
        }

        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        dispatcher.Post(() =>
        {
            _ = CompleteOnUiThreadAsync(action, completion, cancellationToken);
        });

        return completion.Task.WaitAsync(cancellationToken);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Transfer failures from the UI dispatcher to the awaiting HTTP request.")]
    private static async Task CompleteOnUiThreadAsync<T>(
        Func<Task<T>> action,
        TaskCompletionSource<T> completion,
        CancellationToken cancellationToken)
    {
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            var result = await action().ConfigureAwait(true);
            _ = completion.TrySetResult(result);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _ = completion.TrySetCanceled(cancellationToken);
        }
        catch (Exception exception)
        {
            _ = completion.TrySetException(exception);
        }
    }
}
