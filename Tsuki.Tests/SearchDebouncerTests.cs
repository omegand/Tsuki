using Tsuki.Common.Threading;

namespace Tsuki.Tests;

[TestClass]
public sealed class SearchDebouncerTests
{
    [TestMethod]
    public async Task Cancel_PreventsPendingActionAndAllowsSchedulingAgain()
    {
        var dispatcher = new QueuedDispatcher();
        using var debouncer = new SearchDebouncer(dispatcher, TimeSpan.FromMilliseconds(20));
        var actionCount = 0;

        debouncer.Schedule(() => actionCount++);
        debouncer.Cancel();
        await Task.Delay(TimeSpan.FromMilliseconds(50)).ConfigureAwait(false);
        dispatcher.RunPending();
        Assert.AreEqual(0, actionCount);

        debouncer.Schedule(() => actionCount++);
        Assert.IsTrue(dispatcher.WaitAndRunPending(TimeSpan.FromSeconds(2)));
        Assert.AreEqual(1, actionCount);
    }

    [TestMethod]
    public async Task Cancel_AfterDispatchPreventsQueuedAction()
    {
        var dispatcher = new QueuedDispatcher();
        using var debouncer = new SearchDebouncer(dispatcher, TimeSpan.FromMilliseconds(20));
        var actionCount = 0;

        debouncer.Schedule(() => actionCount++);
        await Task.Delay(TimeSpan.FromMilliseconds(50)).ConfigureAwait(false);
        debouncer.Cancel();
        dispatcher.RunPending();

        Assert.AreEqual(0, actionCount);
    }
}
