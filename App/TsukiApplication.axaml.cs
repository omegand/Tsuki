using System;

using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
#if ENABLE_PLAYBACK_API
using System.Diagnostics.CodeAnalysis;
#endif

using Tsuki.Common.Threading;
using Tsuki.Core.Audio;
using Tsuki.Core.Input;
using Tsuki.Core.Library;
using Tsuki.Core.Settings;
using Tsuki.Features.Player;
#if ENABLE_PLAYBACK_API
using Tsuki.Features.Player.Api;
#endif

namespace Tsuki.App;

internal sealed class TsukiApplication : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

#if ENABLE_PLAYBACK_API
    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "Playback API host is retained until the desktop exit callback disposes it.")]
#endif
    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var dispatcher = new AvaloniaMainThreadDispatcher();
            var settingsStore = new SqliteSettingsStore();
            var durationResolver = new TrackDurationResolver();
            var viewModel = new MainWindowViewModel(
                new MusicLibrary(),
                new MusicPlayer(durationResolver),
                dispatcher,
                settingsStore,
                CreateGlobalHotkeyService(OperatingSystem.IsWindows()),
                new SqliteTrackDurationCache(),
                durationResolver,
                startupRegistrationService: CreateStartupRegistrationService(OperatingSystem.IsWindows()));

#if ENABLE_PLAYBACK_API
            var apiHost = new PlaybackApiHost(
                new PlaybackApiService(viewModel, dispatcher));
            apiHost.StartAsync().GetAwaiter().GetResult();
            desktop.Exit += (_, _) => apiHost.DisposeAsync().AsTask().GetAwaiter().GetResult();
#endif

            var startupPlacement = viewModel.LoadStartupSettings();
            desktop.MainWindow = new MainWindow(viewModel, startupPlacement);
        }

        base.OnFrameworkInitializationCompleted();
    }

    internal static IGlobalHotkeyService CreateGlobalHotkeyService(bool isWindows)
    {
        return isWindows
            ? new WindowsGlobalHotkeyService()
            : new NoOpGlobalHotkeyService();
    }

    internal static IStartupRegistrationService CreateStartupRegistrationService(bool isWindows)
    {
        return isWindows
            ? new WindowsStartupRegistrationService()
            : new NoOpStartupRegistrationService();
    }
}