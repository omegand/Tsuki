using System;

using Avalonia.Input;

namespace Tsuki.Core.Input;

internal sealed class GlobalHotkeyPressedEventArgs(Key key, KeyModifiers modifiers, IntPtr foregroundWindowHandle)
    : EventArgs
{
    public Key Key { get; } = key;

    public KeyModifiers Modifiers { get; } = modifiers;

    public IntPtr ForegroundWindowHandle { get; } = foregroundWindowHandle;
}