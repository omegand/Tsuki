using Microsoft.Data.Sqlite;

using Tsuki.Core.Library;
using Tsuki.Core.Settings;
using Tsuki.Features.Player;

namespace Tsuki.Tests;

public sealed partial class MainWindowViewModelTests
{
    [TestMethod]
    public void LoadStartupSettings_AppliesPreferencesAndReturnsPlacementWithoutScanning()
    {
        var tracks = CreateTracks("one.mp3");
        var scanStarted = new TaskCompletionSource<bool>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var scanCompletion = new TaskCompletionSource<MusicTrack[]>(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using var player = new StubAudioPlayer();
        using var hotkeyService = new StubGlobalHotkeyService();
        var settingsStore = new NullSettingsStore
        {
            Snapshot = new SettingsSnapshot(
                LastMusicFolder: "music",
                LastMusicTrack: tracks[0].FilePath,
                WindowWidth: 1024,
                WindowHeight: 768,
                WindowX: 100,
                WindowY: 50,
                Volume: 42,
                IsMuted: true,
                PreviousShortcut: null,
                PlayPauseShortcut: null,
                NextShortcut: null),
        };
        using var viewModel = new MainWindowViewModel(
            new StubMusicLibrary(() =>
            {
                _ = scanStarted.TrySetResult(true);
                return scanCompletion.Task;
            }),
            player,
            new QueuedDispatcher(),
            settingsStore,
            hotkeyService);

        var windowSettings = viewModel.LoadStartupSettings();

        Assert.IsNotNull(windowSettings);
        Assert.AreEqual(1024, windowSettings.Width);
        Assert.AreEqual(768, windowSettings.Height);
        Assert.AreEqual(100, windowSettings.X);
        Assert.AreEqual(50, windowSettings.Y);
        Assert.IsTrue(viewModel.IsMuted);
        Assert.AreEqual(42, viewModel.Volume);
        Assert.AreEqual("No folder loaded", viewModel.FolderStatus, StringComparer.Ordinal);
        Assert.IsFalse(scanStarted.Task.IsCompleted);
        Assert.AreEqual(1, settingsStore.SnapshotReadCount);
    }

    [TestMethod]
    public async Task RestoreStartupLibraryAsync_RestoresFolderAndTrackFromTheStartupSnapshot()
    {
        var tracks = CreateTracks("one.mp3", "two.mp3");
        using var player = new StubAudioPlayer();
        using var hotkeyService = new StubGlobalHotkeyService();
        var settingsStore = new NullSettingsStore
        {
            Snapshot = new SettingsSnapshot(
                LastMusicFolder: "music",
                LastMusicTrack: tracks[1].FilePath,
                WindowWidth: null,
                WindowHeight: null,
                WindowX: null,
                WindowY: null,
                Volume: null,
                IsMuted: null,
                PreviousShortcut: null,
                PlayPauseShortcut: null,
                NextShortcut: null),
        };
        using var viewModel = new MainWindowViewModel(
            new StubMusicLibrary(tracks),
            player,
            new QueuedDispatcher(),
            settingsStore,
            hotkeyService);
        _ = viewModel.LoadStartupSettings();

        await viewModel.RestoreStartupLibraryAsync().ConfigureAwait(false);

        Assert.HasCount(2, viewModel.Tracks);
        Assert.AreEqual("music", viewModel.FolderStatus, StringComparer.Ordinal);
        Assert.AreSame(tracks[1], viewModel.SelectedTrack);
        Assert.AreEqual(0, settingsStore.SelectedTrackSaveCount);
        Assert.AreEqual(1, settingsStore.SnapshotReadCount);

        await viewModel.RestoreStartupLibraryAsync().ConfigureAwait(false);

        Assert.AreEqual(1, settingsStore.SnapshotReadCount);
    }

    [TestMethod]
    public async Task RestoreStartupLibraryAsync_DoesNothingWithoutAStartupSnapshot()
    {
        var settingsStore = new NullSettingsStore();
        using var player = new StubAudioPlayer();
        using var hotkeyService = new StubGlobalHotkeyService();
        using var viewModel = new MainWindowViewModel(
            new StubMusicLibrary(),
            player,
            new QueuedDispatcher(),
            settingsStore,
            hotkeyService);

        await viewModel.RestoreStartupLibraryAsync().ConfigureAwait(false);

        Assert.AreEqual(0, settingsStore.SnapshotReadCount);
        Assert.AreEqual("No folder loaded", viewModel.FolderStatus, StringComparer.Ordinal);
    }

    [TestMethod]
    public void LoadStartupSettings_ReportsStorageFailuresWithoutThrowing()
    {
        Exception[] failures =
        [
            new IOException("read failed"),
            new UnauthorizedAccessException("access denied"),
            new SqliteException("database is locked", 5),
            CreateArgumentExceptionFailure(),
        ];

        foreach (var failure in failures)
        {
            using var player = new StubAudioPlayer();
            using var hotkeyService = new StubGlobalHotkeyService();
            var settingsStore = new NullSettingsStore { SnapshotException = failure };
            using var viewModel = new MainWindowViewModel(
                new StubMusicLibrary(),
                player,
                new QueuedDispatcher(),
                settingsStore,
                hotkeyService);

            var windowSettings = viewModel.LoadStartupSettings();

            Assert.IsNull(windowSettings);
            Assert.IsTrue(viewModel.HasStorageStatus);
            Assert.IsTrue(
                viewModel.StorageStatus.Contains(failure.Message, StringComparison.Ordinal),
                viewModel.StorageStatus);
            Assert.AreEqual(1, settingsStore.SnapshotReadCount);
        }
    }

    private static ArgumentException CreateArgumentExceptionFailure(string invalidPath = "")
    {
        try
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(invalidPath);
        }
        catch (ArgumentException exception)
        {
            return exception;
        }

        throw new InvalidOperationException("Expected a blank path to be rejected.");
    }
}
