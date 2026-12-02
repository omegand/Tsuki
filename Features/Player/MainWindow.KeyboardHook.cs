using Avalonia.Input;
using Avalonia.Threading;
using System;
using System.Runtime.InteropServices;

namespace Tsuki.Features.Player;

internal partial class MainWindow
{
    private const int WhKeyboardLl = 13;
    private const int WmKeyDown = 0x0100;
    private const int WmSysKeyDown = 0x0104;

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

    private LowLevelKeyboardProc? _globalKeyboardProc;
    private IntPtr _globalKeyboardHook;

    private void RegisterGlobalShortcutHook()
    {
        if (!OperatingSystem.IsWindows() || _globalKeyboardHook != IntPtr.Zero)
        {
            return;
        }

        _globalKeyboardProc = GlobalKeyboardProc;
        _globalKeyboardHook = SetWindowsHookEx(WhKeyboardLl, _globalKeyboardProc, IntPtr.Zero, 0);
    }

    private void UnregisterGlobalShortcutHook()
    {
        if (_globalKeyboardHook == IntPtr.Zero)
        {
            return;
        }

        _ = UnhookWindowsHookEx(_globalKeyboardHook);
        _globalKeyboardHook = IntPtr.Zero;
        _globalKeyboardProc = null;
    }

    private IntPtr GlobalKeyboardProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 &&
            (wParam == WmKeyDown || wParam == WmSysKeyDown))
        {
            var input = Marshal.PtrToStructure<LowLevelKeyboardInput>(lParam);
            var key = VirtualKeyToAvaloniaKey(input.VirtualKeyCode);
            var modifiers = GetCurrentKeyModifiers();
            var appHandle = TryGetPlatformHandle()?.Handle;

            if (appHandle is not null && GetForegroundWindow() != appHandle.Value)
            {
                Dispatcher.UIThread.Post(() => ExecuteGlobalShortcut(key, modifiers));
            }
        }

        return CallNextHookEx(hhk: IntPtr.Zero, nCode: nCode, wParam: wParam, lParam: lParam);
    }

    private void ExecuteGlobalShortcut(Key key, KeyModifiers modifiers)
    {
        if (MatchesShortcut(key, modifiers, _viewModel.PreviousShortcut))
        {
            _viewModel.PreviousCommand.Execute(parameter: null);
        }
        else if (MatchesShortcut(key, modifiers, _viewModel.PlayPauseShortcut))
        {
            _viewModel.TogglePlayCommand.Execute(parameter: null);
        }
        else if (MatchesShortcut(key, modifiers, _viewModel.NextShortcut))
        {
            _viewModel.NextCommand.Execute(parameter: null);
        }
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

    private static Key VirtualKeyToAvaloniaKey(int virtualKey)
    {
        return virtualKey switch
        {
            >= 0x41 and <= 0x5A => (Key)(virtualKey - 0x41 + (int)Key.A),
            >= 0x30 and <= 0x39 => (Key)(virtualKey - 0x30 + (int)Key.D0),
            >= 0x70 and <= 0x87 => (Key)(virtualKey - 0x70 + (int)Key.F1),
            VkLeft => Key.Left,
            VkRight => Key.Right,
            VkUp => Key.Up,
            VkDown => Key.Down,
            VkEscape => Key.Escape,
            VkTab => Key.Tab,
            VkBack => Key.Back,
            VkReturn => Key.Return,
            VkSpace => Key.Space,
            VkDelete => Key.Delete,
            VkInsert => Key.Insert,
            VkHome => Key.Home,
            VkEnd => Key.End,
            VkPrior => Key.PageUp,
            VkNext => Key.PageDown,
            VkPause => Key.Pause,
            _ => Key.None,
        };
    }

    private const int VkControlLeft = 0xA2;
    private const int VkControlRight = 0xA3;
    private const int VkShiftLeft = 0xA0;
    private const int VkShiftRight = 0xA1;
    private const int VkMenuLeft = 0xA4;
    private const int VkMenuRight = 0xA5;
    private const int VkLWin = 0x5B;
    private const int VkRWin = 0x5C;
    private const int VkLeft = 0x25;
    private const int VkUp = 0x26;
    private const int VkRight = 0x27;
    private const int VkDown = 0x28;
    private const int VkEscape = 0x1B;
    private const int VkTab = 0x09;
    private const int VkBack = 0x08;
    private const int VkReturn = 0x0D;
    private const int VkSpace = 0x20;
    private const int VkDelete = 0x2E;
    private const int VkInsert = 0x2D;
    private const int VkHome = 0x24;
    private const int VkEnd = 0x23;
    private const int VkPrior = 0x21;
    private const int VkNext = 0x22;
    private const int VkPause = 0x13;

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, LowLevelKeyboardProc lpfn, IntPtr hMod, uint dwThreadId);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool UnhookWindowsHookEx(IntPtr hhk);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKeyCode);

    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();
}
