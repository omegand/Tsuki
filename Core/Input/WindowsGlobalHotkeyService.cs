using Avalonia.Input;
using System;
using System.Runtime.InteropServices;

namespace Tsuki.Core.Input;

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

    [StructLayout(LayoutKind.Sequential)]
    private struct LowLevelKeyboardInput
    {
        public int VirtualKeyCode;

        public int ScanCode;

        public int Flags;

        public int Time;

        public UIntPtr ExtraInfo;
    }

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
            var input = Marshal.PtrToStructure<LowLevelKeyboardInput>(lParam);
            var key = WindowsVirtualKeyMapper.ToAvaloniaKey(input.VirtualKeyCode);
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

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("user32.dll", EntryPoint = "SetWindowsHookExW", SetLastError = true)]
    private static partial IntPtr SetWindowsHookEx(
        int idHook,
        LowLevelKeyboardProc lpfn,
        IntPtr hMod,
        uint dwThreadId);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool UnhookWindowsHookEx(IntPtr hhk);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial short GetAsyncKeyState(int virtualKeyCode);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [LibraryImport("user32.dll", SetLastError = true)]
    private static partial IntPtr GetForegroundWindow();

    public void Dispose()
    {
        Stop();
    }
}
