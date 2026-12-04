using System;

namespace Tsuki.Core.Input;

internal interface IGlobalHotkeyService : IDisposable
{
    event EventHandler<GlobalHotkeyPressedEventArgs>? KeyPressed;

    void Start();

    void Stop();
}
