using Avalonia.Input;
using System;
using System.Collections.Generic;

namespace Tsuki.Features.Player;

internal partial class MainWindow
{
    private static string FormatShortcut(Key key, KeyModifiers modifiers)
    {
        var parts = new List<string>();
        if (modifiers.HasFlag(KeyModifiers.Control))
        {
            parts.Add("Ctrl");
        }

        if (modifiers.HasFlag(KeyModifiers.Alt))
        {
            parts.Add("Alt");
        }

        if (modifiers.HasFlag(KeyModifiers.Shift))
        {
            parts.Add("Shift");
        }

        if (modifiers.HasFlag(KeyModifiers.Meta))
        {
            parts.Add("Meta");
        }

        parts.Add(key.ToString());
        return string.Join('+', parts);
    }

    private static bool MatchesShortcut(Key key, KeyModifiers modifiers, string? shortcut)
    {
        if (string.IsNullOrWhiteSpace(shortcut))
        {
            return false;
        }

        var parts = shortcut.Split('+');
        if (!Enum.TryParse<Key>(value: parts[^1], ignoreCase: true, result: out var configuredKey) ||
            configuredKey != key)
        {
            return false;
        }

        var configuredModifiers = KeyModifiers.None;
        foreach (var part in parts[..^1])
        {
            configuredModifiers |= part.Trim() switch
            {
                "Ctrl" or "Control" => KeyModifiers.Control,
                "Alt" => KeyModifiers.Alt,
                "Shift" => KeyModifiers.Shift,
                "Meta" => KeyModifiers.Meta,
                _ => KeyModifiers.None,
            };
        }

        return configuredModifiers == modifiers;
    }
}
