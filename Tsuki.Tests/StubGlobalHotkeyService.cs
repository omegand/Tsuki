using Avalonia.Input;

using Tsuki.Core.Input;

namespace Tsuki.Tests;

internal sealed class StubGlobalHotkeyService : IGlobalHotkeyService
{
    public event EventHandler<GlobalHotkeyPressedEventArgs>? KeyPressed;

    public int StartCount { get; private set; }

    public int StopCount { get; private set; }

    public void Start()
    {
        StartCount++;
    }

    public void Stop()
    {
        StopCount++;
    }

    public void Raise(Key key, KeyModifiers modifiers, IntPtr foregroundWindowHandle)
    {
        KeyPressed?.Invoke(
            this,
            new GlobalHotkeyPressedEventArgs(key, modifiers, foregroundWindowHandle));
    }

    public void Dispose()
    {
    }
}