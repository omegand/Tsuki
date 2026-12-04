using Avalonia.Input;
using System;
using System.Collections.Generic;

namespace Tsuki.Features.Player;

internal static class PlayerShortcut
{
    public static string Format(Key key, KeyModifiers modifiers)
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

    public static ParsedShortcut Parse(string? shortcut)
    {
        return TryParse(shortcut, out var parsed) ? parsed : default;
    }

    public static bool TryParse(string? shortcut, out ParsedShortcut parsed)
    {
        parsed = default;
        if (string.IsNullOrWhiteSpace(shortcut))
        {
            return false;
        }

        var parts = shortcut.Split('+');
        if (!Enum.TryParse<Key>(value: parts[^1], ignoreCase: true, result: out var configuredKey) ||
            configuredKey == Key.None)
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

        parsed = new ParsedShortcut(configuredKey, configuredModifiers);
        return true;
    }

    public static bool Matches(Key key, KeyModifiers modifiers, string? shortcut)
    {
        return TryParse(shortcut, out var parsed) && Matches(parsed, key, modifiers);
    }

    public static bool Matches(ParsedShortcut shortcut, Key key, KeyModifiers modifiers)
    {
        return shortcut.Key != Key.None &&
               shortcut.Key == key &&
               shortcut.Modifiers == modifiers;
    }
}
