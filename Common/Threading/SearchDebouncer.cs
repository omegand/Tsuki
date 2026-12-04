using System;
using System.Threading;
using System.Threading.Tasks;

namespace Tsuki.Common.Threading;

internal sealed class SearchDebouncer : IDisposable
{
    private readonly IMainThreadDispatcher _dispatcher;
    private readonly TimeSpan _delay;
    private CancellationTokenSource? _pending;

    public SearchDebouncer(IMainThreadDispatcher dispatcher, TimeSpan delay)
    {
        ArgumentNullException.ThrowIfNull(dispatcher);
        _dispatcher = dispatcher;
        _delay = delay;
    }

    public void Schedule(Action action)
    {
        ArgumentNullException.ThrowIfNull(action);
        var next = new CancellationTokenSource();
        var previous = Interlocked.Exchange(location1: ref _pending, value: next);
        previous?.Cancel();
        previous?.Dispose();
        _ = RunAsync(action, next.Token);
    }

    public void Cancel()
    {
        var pending = Interlocked.Exchange(location1: ref _pending, value: null);
        if (pending is null)
        {
            return;
        }

        pending.Cancel();
        pending.Dispose();
    }

    private async Task RunAsync(Action action, CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(_delay, cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            _dispatcher.Post(() =>
            {
                if (!cancellationToken.IsCancellationRequested)
                {
                    action();
                }
            });
        }
        catch (OperationCanceledException)
        {
        }
    }

    public void Dispose()
    {
        Cancel();
    }
}
