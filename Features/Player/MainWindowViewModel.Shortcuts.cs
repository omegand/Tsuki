using System;
using Avalonia.Input;
using Tsuki.Core.Input;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindowViewModel
{
    private IntPtr? _appWindowHandle;

    public void StartGlobalHotkeys(IntPtr? appWindowHandle)
    {
        _appWindowHandle = appWindowHandle;
        _globalHotkeyService.KeyPressed += GlobalHotkeyService_KeyPressed;
        _globalHotkeyService.Start();
    }

    public bool ExecuteShortcut(Key key, KeyModifiers modifiers)
    {
        if (PlayerShortcut.Matches(key, modifiers, PreviousShortcut))
        {
            PreviousCommand.Execute(parameter: null);
            return true;
        }

        if (PlayerShortcut.Matches(key, modifiers, PlayPauseShortcut))
        {
            TogglePlayCommand.Execute(parameter: null);
            return true;
        }

        if (PlayerShortcut.Matches(key, modifiers, NextShortcut))
        {
            NextCommand.Execute(parameter: null);
            return true;
        }

        return false;
    }

    private void GlobalHotkeyService_KeyPressed(object? sender, GlobalHotkeyPressedEventArgs e)
    {
        if (_appWindowHandle is null || e.ForegroundWindowHandle == _appWindowHandle.Value)
        {
            return;
        }

        _mainThreadDispatcher.Post(() => ExecuteShortcut(e.Key, e.Modifiers));
    }
}
