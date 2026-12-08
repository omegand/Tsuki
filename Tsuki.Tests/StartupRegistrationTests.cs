using Tsuki.App;
using Tsuki.Core.Settings;
using Tsuki.Features.Player;

namespace Tsuki.Tests;

[TestClass]
public sealed class StartupRegistrationTests
{
    [TestMethod]
    public async Task LoadSettingsAsync_SyncsLaunchOnStartupWithoutCallingSetEnabled()
    {
        var startupService = new StubStartupRegistrationService
        {
            IsSupported = true,
            EnabledState = true,
        };
        using var player = new StubAudioPlayer();
        using var hotkeyService = new StubGlobalHotkeyService();
        using var viewModel = CreateViewModel(player, hotkeyService, startupService);

        _ = await viewModel.LoadSettingsAsync().ConfigureAwait(false);

        Assert.IsTrue(viewModel.IsLaunchOnStartupSupported);
        Assert.IsTrue(viewModel.IsLaunchOnStartupEnabled);
        Assert.AreEqual(1, startupService.IsEnabledCallCount);
        Assert.AreEqual(0, startupService.SetEnabledCallCount);
        Assert.IsFalse(viewModel.HasStartupSettingsStatus);
    }

    [TestMethod]
    public void ToggleLaunchOnStartup_UpdatesServiceAndClearsStatus()
    {
        var startupService = new StubStartupRegistrationService
        {
            IsSupported = true,
            EnabledState = false,
        };
        using var player = new StubAudioPlayer();
        using var hotkeyService = new StubGlobalHotkeyService();
        using var viewModel = CreateViewModel(player, hotkeyService, startupService);
        viewModel.StartupSettingsStatus = "Previous error";

        viewModel.IsLaunchOnStartupEnabled = true;

        Assert.AreEqual(1, startupService.SetEnabledCallCount);
        Assert.IsTrue(startupService.LastSetEnabledValue);
        Assert.IsTrue(startupService.EnabledState);
        Assert.IsFalse(viewModel.HasStartupSettingsStatus);
        Assert.AreEqual(string.Empty, viewModel.StartupSettingsStatus, StringComparer.Ordinal);

        viewModel.IsLaunchOnStartupEnabled = false;

        Assert.AreEqual(2, startupService.SetEnabledCallCount);
        Assert.IsFalse(startupService.LastSetEnabledValue);
        Assert.IsFalse(startupService.EnabledState);
        Assert.IsFalse(viewModel.HasStartupSettingsStatus);
    }

    [TestMethod]
    public void ToggleLaunchOnStartup_WhenSetEnabledThrowsUnauthorized_RevertsWithoutReinvokingAndSetsStatus()
    {
        var startupService = new StubStartupRegistrationService
        {
            IsSupported = true,
            EnabledState = false,
            ExceptionToThrowOnSet = new UnauthorizedAccessException("Access denied"),
        };
        using var player = new StubAudioPlayer();
        using var hotkeyService = new StubGlobalHotkeyService();
        using var viewModel = CreateViewModel(player, hotkeyService, startupService);

        viewModel.IsLaunchOnStartupEnabled = true;

        Assert.IsFalse(viewModel.IsLaunchOnStartupEnabled);
        Assert.AreEqual(1, startupService.SetEnabledCallCount);
        Assert.IsTrue(viewModel.HasStartupSettingsStatus);
        Assert.IsFalse(string.IsNullOrWhiteSpace(viewModel.StartupSettingsStatus));
    }

    [TestMethod]
    public void ToggleLaunchOnStartup_WhenDisableThrowsIOException_RevertsToTrueWithoutReinvoking()
    {
        var startupService = new StubStartupRegistrationService
        {
            IsSupported = true,
            EnabledState = true,
        };
        using var player = new StubAudioPlayer();
        using var hotkeyService = new StubGlobalHotkeyService();
        using var viewModel = CreateViewModel(player, hotkeyService, startupService);
        viewModel.IsLaunchOnStartupEnabled = true;
        Assert.AreEqual(1, startupService.SetEnabledCallCount);

        startupService.ExceptionToThrowOnSet = new IOException("Registry I/O error");
        viewModel.IsLaunchOnStartupEnabled = false;

        Assert.IsTrue(viewModel.IsLaunchOnStartupEnabled);
        Assert.AreEqual(2, startupService.SetEnabledCallCount);
        Assert.IsTrue(viewModel.HasStartupSettingsStatus);
    }

    [TestMethod]
    public void UnsupportedStartupService_ExposesIsLaunchOnStartupSupportedFalse()
    {
        var startupService = new StubStartupRegistrationService
        {
            IsSupported = false,
        };
        using var player = new StubAudioPlayer();
        using var hotkeyService = new StubGlobalHotkeyService();
        using var viewModel = CreateViewModel(player, hotkeyService, startupService);

        Assert.IsFalse(viewModel.IsLaunchOnStartupSupported);
        Assert.IsInstanceOfType<NoOpStartupRegistrationService>(
            TsukiApplication.CreateStartupRegistrationService(isWindows: false));
    }

    [TestMethod]
    public void FormatLaunchCommand_WrapsExecutablePathInQuotes()
    {
        var command = WindowsStartupRegistrationService.FormatLaunchCommand(
            @"C:\Program Files\Tsuki\Tsuki.exe");

        Assert.AreEqual("\"C:\\Program Files\\Tsuki\\Tsuki.exe\"", command, StringComparer.Ordinal);
    }

    [TestMethod]
    public void IsCommandForExecutable_HandlesQuotesCasingSpacesAndMismatches()
    {
        const string currentExe = @"C:\Program Files\Tsuki\Tsuki.exe";

        Assert.IsTrue(WindowsStartupRegistrationService.IsCommandForExecutable(
            "\"C:\\Program Files\\Tsuki\\Tsuki.exe\"",
            currentExe));
        Assert.IsTrue(WindowsStartupRegistrationService.IsCommandForExecutable(
            "\"c:\\program files\\tsuki\\tsuki.exe\"",
            currentExe));
        Assert.IsTrue(WindowsStartupRegistrationService.IsCommandForExecutable(
            @"C:\Program Files\Tsuki\Tsuki.exe",
            currentExe));
        Assert.IsTrue(WindowsStartupRegistrationService.IsCommandForExecutable(
            "\"C:\\Program Files\\Tsuki\\Tsuki.exe\" --minimized",
            currentExe));

        Assert.IsFalse(WindowsStartupRegistrationService.IsCommandForExecutable(
            "\"D:\\Moved\\Tsuki.exe\"",
            currentExe));
        Assert.IsFalse(WindowsStartupRegistrationService.IsCommandForExecutable(
            "\"C:\\Program Files\\Tsuki\\Tsuki.exe",
            currentExe));
        Assert.IsFalse(WindowsStartupRegistrationService.IsCommandForExecutable(
            string.Empty,
            currentExe));
        Assert.IsFalse(WindowsStartupRegistrationService.IsCommandForExecutable(
            command: null,
            currentExe));
    }

    private static MainWindowViewModel CreateViewModel(
        StubAudioPlayer player,
        StubGlobalHotkeyService hotkeyService,
        IStartupRegistrationService startupService)
    {
        return new MainWindowViewModel(
            new StubMusicLibrary(),
            player,
            new QueuedDispatcher(),
            new NullSettingsStore(),
            hotkeyService,
            startupRegistrationService: startupService);
    }
}
