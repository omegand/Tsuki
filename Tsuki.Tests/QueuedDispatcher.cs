using Tsuki.Common.Threading;

namespace Tsuki.Tests;

internal sealed class QueuedDispatcher : IMainThreadDispatcher
{
    private readonly Queue<Action> _actions = new();
    private readonly object _gate = new();

    public void Post(Action action)
    {
        lock (_gate)
        {
            _actions.Enqueue(action);
            Monitor.PulseAll(_gate);
        }
    }

    public bool WaitAndRunPending(TimeSpan timeout)
    {
        lock (_gate)
        {
            if (_actions.Count == 0)
            {
                _ = Monitor.Wait(_gate, timeout);
            }

            if (_actions.Count == 0)
            {
                return false;
            }
        }

        RunPending();
        return true;
    }

    public void RunPending()
    {
        while (true)
        {
            Action? action;
            lock (_gate)
            {
                action = _actions.TryDequeue(out var pending) ? pending : null;
            }

            if (action is null)
            {
                return;
            }

            action();
        }
    }
}
