using Avalonia.Input;
using Tsuki.App;
using Tsuki.Core.Input;
using Tsuki.Core.Settings;
using Tsuki.Features.Player;

namespace Tsuki.Tests;

[TestClass]
public sealed class MainWindowShortcutTests
{
    [TestMethod]
    public void FormatShortcut_UsesStableModifierOrder()
    {
        var shortcut = PlayerShortcut.Format(
            Key.P,
            KeyModifiers.Meta | KeyModifiers.Shift | KeyModifiers.Control | KeyModifiers.Alt);

        Assert.AreEqual("Ctrl+Alt+Shift+Meta+P", shortcut, StringComparer.Ordinal);
    }

    [TestMethod]
    public void MatchesShortcut_RecognizesAliasesAndRequiresExactModifiers()
    {
        Assert.IsTrue(PlayerShortcut.Matches(Key.Left, KeyModifiers.Control, "Control+Left"));
        Assert.IsTrue(PlayerShortcut.Matches(Key.P, KeyModifiers.Control, "Ctrl+P"));
        Assert.IsFalse(PlayerShortcut.Matches(Key.Left, KeyModifiers.None, "Ctrl+Left"));
        Assert.IsFalse(PlayerShortcut.Matches(Key.Left, KeyModifiers.Control, "Ctrl+Right"));
        Assert.IsFalse(PlayerShortcut.Matches(Key.Left, KeyModifiers.Control, " "));
    }

    [TestMethod]
    public void DefaultShortcuts_AreCentralizedAndMatchDocumentedDefaults()
    {
        var defaults = ShortcutSettings.Default;

        Assert.AreEqual("Ctrl+Left", defaults.Previous, StringComparer.Ordinal);
        Assert.AreEqual("Ctrl+P", defaults.PlayPause, StringComparer.Ordinal);
        Assert.AreEqual("Ctrl+Right", defaults.Next, StringComparer.Ordinal);
    }

    [TestMethod]
    public void GlobalHotkeyDispatch_RunsThroughViewModelWithoutWindow()
    {
        var player = new StubAudioPlayer();
        using var playerScope = player;
        var dispatcher = new QueuedDispatcher();
        var hotkeys = new StubGlobalHotkeyService();
        using var hotkeyScope = hotkeys;
        using var viewModel = new MainWindowViewModel(
            new StubMusicLibrary([]),
            player,
            dispatcher,
            new NullSettingsStore(),
            hotkeys);
        viewModel.StartGlobalHotkeys(new IntPtr(100));

        hotkeys.Raise(Key.P, KeyModifiers.Control, new IntPtr(100));
        dispatcher.RunPending();
        Assert.AreEqual("Choose a folder to load music", viewModel.PlaybackStatus, StringComparer.Ordinal);

        hotkeys.Raise(Key.P, KeyModifiers.Control, new IntPtr(200));
        dispatcher.RunPending();

        Assert.AreEqual("Load a folder with supported music files first", viewModel.PlaybackStatus, StringComparer.Ordinal);
        Assert.AreEqual(1, hotkeys.StartCount);
    }

    [TestMethod]
    public void CreateGlobalHotkeyService_UsesNoOpFallbackOutsideWindows()
    {
        using var service = TsukiApplication.CreateGlobalHotkeyService(isWindows: false);

        _ = Assert.IsInstanceOfType<NoOpGlobalHotkeyService>(service);
        service.Start();
        service.Stop();
    }

    [TestMethod]
    public void VirtualKeyToAvaloniaKey_MapsLettersDigitsFunctionAndNavigationKeys()
    {
        Assert.AreEqual(Key.A, WindowsVirtualKeyMapper.ToAvaloniaKey(0x41));
        Assert.AreEqual(Key.Z, WindowsVirtualKeyMapper.ToAvaloniaKey(0x5A));
        Assert.AreEqual(Key.D0, WindowsVirtualKeyMapper.ToAvaloniaKey(0x30));
        Assert.AreEqual(Key.D9, WindowsVirtualKeyMapper.ToAvaloniaKey(0x39));
        Assert.AreEqual(Key.F1, WindowsVirtualKeyMapper.ToAvaloniaKey(0x70));
        Assert.AreEqual(Key.F24, WindowsVirtualKeyMapper.ToAvaloniaKey(0x87));
        Assert.AreEqual(Key.Left, WindowsVirtualKeyMapper.ToAvaloniaKey(0x25));
        Assert.AreEqual(Key.None, WindowsVirtualKeyMapper.ToAvaloniaKey(0xFF));
    }
}
