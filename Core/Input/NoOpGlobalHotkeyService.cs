using System;

namespace Tsuki.Core.Input;

internal sealed class NoOpGlobalHotkeyService : IGlobalHotkeyService
{
    public event EventHandler<GlobalHotkeyPressedEventArgs>? KeyPressed
    {
        add { }
        remove { }
    }

    public void Start()
    {
    }

    public void Stop()
    {
    }

    public void Dispose()
    {
    }
}
