using Avalonia.Input;
using System;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.InteropServices;

namespace Tsuki.Core.Input;

[SuppressMessage(
    "Usage",
    "CA2216:Disposable types should declare finalizer",
    Justification = "The hook is owned by the application lifetime and Dispose always runs before process exit; MA0055 forbids finalizers.")]
internal sealed partial class WindowsGlobalHotkeyService : IGlobalHotkeyService
{
    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;
    private const int VkControlLeft = 0xA2;
    private const int VkControlRight = 0xA3;
    private const int VkShiftLeft = 0xA0;
    private const int VkShiftRight = 0xA1;
    private const int VkMenuLeft = 0xA4;
    private const int VkMenuRight = 0xA5;
    private const int VkLWin = 0x5B;
    private const int VkRWin = 0x5C;

    private delegate IntPtr LowLevelKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam);

    private readonly LowLevelKeyboardProc _globalKeyboardProc;
    private IntPtr _globalKeyboardHook;

    public event EventHandler<GlobalHotkeyPressedEventArgs>? KeyPressed;

    internal WindowsGlobalHotkeyService()
    {
        _globalKeyboardProc = GlobalKeyboardProc;
    }

    public void Start()
    {
        if (!OperatingSystem.IsWindows() || _globalKeyboardHook != IntPtr.Zero)
        {
            return;
        }

        _globalKeyboardHook = SetWindowsHookEx(WhKeyboardLl, _globalKeyboardProc, IntPtr.Zero, 0);
    }

    public void Stop()
    {
        if (_globalKeyboardHook == IntPtr.Zero)
        {
            return;
        }

        _ = UnhookWindowsHookEx(_globalKeyboardHook);
        _globalKeyboardHook = IntPtr.Zero;
    }

    private IntPtr GlobalKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && (wParam == WmKeyDown || wParam == WmSysKeyDown))
        {
            var key = WindowsVirtualKeyMapper.ToAvaloniaKey(Marshal.ReadInt32(lParam));
            if (key == Key.None)
            {
                return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
            }

            var modifiers = GetCurrentKeyModifiers();
            var foregroundWindowHandle = GetForegroundWindow();
            KeyPressed?.Invoke(
                this,
                new GlobalHotkeyPressedEventArgs(key, modifiers, foregroundWindowHandle));
        }

        return CallNextHookEx(IntPtr.Zero, nCode, wParam, lParam);
    }

    private static KeyModifiers GetCurrentKeyModifiers()
    {
        var modifiers = KeyModifiers.None;
        if ((GetAsyncKeyState(VkControlLeft) & 0x8000) != 0 ||
            (GetAsyncKeyState(VkControlRight) & 0x8000) != 0)
        {
            modifiers |= KeyModifiers.Control;
        }

        if ((GetAsyncKeyState(VkMenuLeft) & 0x8000) != 0 ||
            (GetAsyncKeyState(VkMenuRight) & 0x8000) != 0)
        {
            modifiers |= KeyModifiers.Alt;
        }

        if ((GetAsyncKeyState(VkShiftLeft) & 0x8000) != 0 ||
            (GetAsyncKeyState(VkShiftRight) & 0x8000) != 0)
        {
            modifiers |= KeyModifiers.Shift;
        }

        if ((GetAsyncKeyState(VkLWin) & 0x8000) != 0 ||
            (GetAsyncKeyState(VkRWin) & 0x8000) != 0)
        {
            modifiers |= KeyModifiers.Meta;
        }

        return modifiers;
    }

    [LibraryImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial IntPtr SetWindowsHookEx(
        int idHook,
        LowLevelKeyboardProc lpfn,
        IntPtr hMod,
        uint dwThreadId);

    [LibraryImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWindowsHookEx(IntPtr hhk);

    [LibraryImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [LibraryImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial short GetAsyncKeyState(int virtualKeyCode);

    [LibraryImport("user32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial IntPtr GetForegroundWindow();

    public void Dispose()
    {
        Stop();
    }
}
