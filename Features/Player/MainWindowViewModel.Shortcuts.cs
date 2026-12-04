using System;


using Avalonia.Input;


using Tsuki.Core.Input;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindowViewModel
{
    private IntPtr? _appWindowHandle;
    private ParsedShortcut _parsedPreviousShortcut;
    private ParsedShortcut _parsedPlayPauseShortcut;
    private ParsedShortcut _parsedNextShortcut;

    public void StartGlobalHotkeys(IntPtr? appWindowHandle)
    {
        _appWindowHandle = appWindowHandle;
        _globalHotkeyService.KeyPressed += GlobalHotkeyService_KeyPressed;
        _globalHotkeyService.Start();
    }

    public bool ExecuteShortcut(Key key, KeyModifiers modifiers)
    {
        if (PlayerShortcut.Matches(_parsedPreviousShortcut, key, modifiers))
        {
            PreviousCommand.Execute(parameter: null);
            return true;
        }

        if (PlayerShortcut.Matches(_parsedPlayPauseShortcut, key, modifiers))
        {
            TogglePlayCommand.Execute(parameter: null);
            return true;
        }

        if (PlayerShortcut.Matches(_parsedNextShortcut, key, modifiers))
        {
            NextCommand.Execute(parameter: null);
            return true;
        }

        return false;
    }

    partial void OnPreviousShortcutChanged(string value) =>
        _parsedPreviousShortcut = PlayerShortcut.Parse(value);

    partial void OnPlayPauseShortcutChanged(string value) =>
        _parsedPlayPauseShortcut = PlayerShortcut.Parse(value);

    partial void OnNextShortcutChanged(string value) =>
        _parsedNextShortcut = PlayerShortcut.Parse(value);

    private bool IsConfiguredShortcut(Key key, KeyModifiers modifiers)
    {
        return PlayerShortcut.Matches(_parsedPreviousShortcut, key, modifiers) ||
               PlayerShortcut.Matches(_parsedPlayPauseShortcut, key, modifiers) ||
               PlayerShortcut.Matches(_parsedNextShortcut, key, modifiers);
    }

    private void GlobalHotkeyService_KeyPressed(object? sender, GlobalHotkeyPressedEventArgs e)
    {
        if (_appWindowHandle is null || e.ForegroundWindowHandle == _appWindowHandle.Value)
        {
            return;
        }

        if (!IsConfiguredShortcut(e.Key, e.Modifiers))
        {
            return;
        }

        _mainThreadDispatcher.Post(() => ExecuteShortcut(e.Key, e.Modifiers));
    }
}