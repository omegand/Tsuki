using System;
using System.Diagnostics;
using System.IO;

using Avalonia;

using Tsuki.App;

namespace Tsuki;

internal static class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        ConfigureCrashLogging();
        _ = BuildAvaloniaApp()
        .StartWithClassicDesktopLifetime(args);
    }

    private static void ConfigureCrashLogging()
    {
        AppDomain.CurrentDomain.UnhandledException += (_, eventArgs) =>
        {
            var logDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Tsuki",
                "logs");
            var logPath = Path.Combine(logDirectory, "crash.log");
            var exceptionText = eventArgs.ExceptionObject?.ToString() ?? "Unknown unhandled exception";
            var entry = $"[{DateTimeOffset.UtcNow:O}] IsTerminating: {eventArgs.IsTerminating}{Environment.NewLine}{exceptionText}{Environment.NewLine}{Environment.NewLine}";

            try
            {
                Directory.CreateDirectory(logDirectory);
                File.AppendAllText(logPath, entry);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                Trace.TraceError("Could not write Tsuki crash log: {0}", exception);
            }
        };
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
    {
        return AppBuilder.Configure<TsukiApplication>()
                .UsePlatformDetect()
#if DEBUG
                .WithDeveloperTools()
#endif
                .WithInterFont()
                .LogToTrace();
    }
}