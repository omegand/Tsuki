using System;

namespace Tsuki.Common.Threading;

internal interface IMainThreadDispatcher
{
    void Post(Action action);
}
