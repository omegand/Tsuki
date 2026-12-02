using System;
using Avalonia.Threading;

namespace Tsuki.Common.Threading;

internal sealed class AvaloniaMainThreadDispatcher : IMainThreadDispatcher
{
    public void Post(Action action)
    {
        Dispatcher.UIThread.Post(action);
    }
}
