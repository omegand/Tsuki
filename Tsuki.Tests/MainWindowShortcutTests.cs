using System.Reflection;
using Avalonia.Input;
using Tsuki.Features.Player;

namespace Tsuki.Tests;

[TestClass]
public sealed class MainWindowShortcutTests
{
    [TestMethod]
    public void FormatShortcut_UsesStableModifierOrder()
    {
        var shortcut = Invoke<string>(
            "FormatShortcut",
            Key.P,
            KeyModifiers.Meta | KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt);

        Assert.AreEqual("Ctrl+Alt+Shift+Meta+P", shortcut, StringComparer.Ordinal);
    }

    [TestMethod]
    public void MatchesShortcut_RecognizesAliasesAndRequiresExactModifiers()
    {
        Assert.IsTrue(Invoke<bool>("MatchesShortcut", Key.Left, KeyModifiers.Control, "Control+Left"));
        Assert.IsTrue(Invoke<bool>("MatchesShortcut", Key.P, KeyModifiers.Control, "Ctrl+P"));
        Assert.IsFalse(Invoke<bool>("MatchesShortcut", Key.Left, KeyModifiers.None, "Ctrl+Left"));
        Assert.IsFalse(Invoke<bool>("MatchesShortcut", Key.Left, KeyModifiers.Control, "Ctrl+Right"));
        Assert.IsFalse(Invoke<bool>("MatchesShortcut", Key.Left, KeyModifiers.Control, " "));
    }

    [TestMethod]
    public void VirtualKeyToAvaloniaKey_MapsLettersDigitsFunctionAndNavigationKeys()
    {
        Assert.AreEqual(Key.A, Invoke<Key>("VirtualKeyToAvaloniaKey", 0x41));
        Assert.AreEqual(Key.Z, Invoke<Key>("VirtualKeyToAvaloniaKey", 0x5A));
        Assert.AreEqual(Key.D0, Invoke<Key>("VirtualKeyToAvaloniaKey", 0x30));
        Assert.AreEqual(Key.D9, Invoke<Key>("VirtualKeyToAvaloniaKey", 0x39));
        Assert.AreEqual(Key.F1, Invoke<Key>("VirtualKeyToAvaloniaKey", 0x70));
        Assert.AreEqual(Key.F24, Invoke<Key>("VirtualKeyToAvaloniaKey", 0x87));
        Assert.AreEqual(Key.Left, Invoke<Key>("VirtualKeyToAvaloniaKey", 0x25));
        Assert.AreEqual(Key.None, Invoke<Key>("VirtualKeyToAvaloniaKey", 0xFF));
    }

    private static T Invoke<T>(string methodName, params object?[] arguments)
    {
        var method = typeof(MainWindow).GetMethod(
            methodName,
            BindingFlags.Static | BindingFlags.NonPublic);
        Assert.IsNotNull(method);
        return (T)method.Invoke(null, arguments)!;
    }
}
