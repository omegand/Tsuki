using System.Globalization;

using Microsoft.Data.Sqlite;

using Tsuki.Core.Settings;

namespace Tsuki.Tests;

[TestClass]
public sealed class SqliteSettingsStoreTests
{
    [TestMethod]
    public async Task Getters_ReturnNullForUnsetValues()
    {
        using var database = new TemporarySqliteDatabase();
        var store = database.Store;

        Assert.IsNull(await store.GetLastMusicFolderAsync().ConfigureAwait(false));
        Assert.IsNull(await store.GetLastMusicTrackAsync().ConfigureAwait(false));
        Assert.IsNull(await store.GetWindowWidthAsync().ConfigureAwait(false));
        Assert.IsNull(await store.GetWindowHeightAsync().ConfigureAwait(false));
        Assert.IsNull(await store.GetWindowXAsync().ConfigureAwait(false));
        Assert.IsNull(await store.GetWindowYAsync().ConfigureAwait(false));
        Assert.IsNull(await store.GetVolumeAsync().ConfigureAwait(false));
        Assert.IsNull(await store.GetIsMutedAsync().ConfigureAwait(false));
        Assert.IsNull(await store.GetPreviousShortcutAsync().ConfigureAwait(false));
        Assert.IsNull(await store.GetPlayPauseShortcutAsync().ConfigureAwait(false));
        Assert.IsNull(await store.GetNextShortcutAsync().ConfigureAwait(false));
    }

    [TestMethod]
    public async Task StringSettings_RoundTripAndPersistAcrossInstances()
    {
        using var database = new TemporarySqliteDatabase();
        var firstStore = database.Store;

        await firstStore.SetLastMusicFolderAsync("C:\\Music").ConfigureAwait(false);
        await firstStore.SetLastMusicTrackAsync("C:\\Music\\song.mp3").ConfigureAwait(false);
        await firstStore.SetPreviousShortcutAsync("Alt+Left").ConfigureAwait(false);
        await firstStore.SetPlayPauseShortcutAsync("Space").ConfigureAwait(false);
        await firstStore.SetNextShortcutAsync("Alt+Right").ConfigureAwait(false);

        var reopenedStore = database.Store;

        Assert.AreEqual("C:\\Music", await reopenedStore.GetLastMusicFolderAsync().ConfigureAwait(false), StringComparer.Ordinal);
        Assert.AreEqual("C:\\Music\\song.mp3", await reopenedStore.GetLastMusicTrackAsync().ConfigureAwait(false), StringComparer.Ordinal);
        Assert.AreEqual("Alt+Left", await reopenedStore.GetPreviousShortcutAsync().ConfigureAwait(false), StringComparer.Ordinal);
        Assert.AreEqual("Space", await reopenedStore.GetPlayPauseShortcutAsync().ConfigureAwait(false), StringComparer.Ordinal);
        Assert.AreEqual("Alt+Right", await reopenedStore.GetNextShortcutAsync().ConfigureAwait(false), StringComparer.Ordinal);
    }

    [TestMethod]
    public async Task NumericSettings_UseInvariantCultureAndUpdateExistingValues()
    {
        using var database = new TemporarySqliteDatabase();
        var store = database.Store;
        var originalCulture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("fr-FR");
            await store.SetWindowWidthAsync(1234.5).ConfigureAwait(false);
            await store.SetWindowHeightAsync(567.25).ConfigureAwait(false);
            await store.SetWindowXAsync(-12.5).ConfigureAwait(false);
            await store.SetWindowYAsync(45.75).ConfigureAwait(false);
            await store.SetVolumeAsync(82.5).ConfigureAwait(false);
            await store.SetVolumeAsync(37.25).ConfigureAwait(false);

            Assert.AreEqual(1234.5, await store.GetWindowWidthAsync().ConfigureAwait(false));
            Assert.AreEqual(567.25, await store.GetWindowHeightAsync().ConfigureAwait(false));
            Assert.AreEqual(-12.5, await store.GetWindowXAsync().ConfigureAwait(false));
            Assert.AreEqual(45.75, await store.GetWindowYAsync().ConfigureAwait(false));
            Assert.AreEqual(37.25, await store.GetVolumeAsync().ConfigureAwait(false));
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    [TestMethod]
    public async Task NumericGetter_ReturnsNullForMalformedStoredValue()
    {
        using var database = new TemporarySqliteDatabase();
        var store = database.Store;
        using var connection = new SqliteConnection($"Data Source={database.DatabasePath}");
        await connection.OpenAsync().ConfigureAwait(false);
        using var command = connection.CreateCommand();
        command.CommandText = "CREATE TABLE settings (key TEXT PRIMARY KEY, value TEXT NOT NULL); INSERT INTO settings (key, value) VALUES ('window_width', 'wide');";
        _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);

        Assert.IsNull(await store.GetWindowWidthAsync().ConfigureAwait(false));
    }

    [TestMethod]
    public async Task WindowAndShortcutBundles_RoundTripTogether()
    {
        using var database = new TemporarySqliteDatabase();
        var store = database.Store;

        await store.SetWindowSettingsAsync(new WindowSettings(800, 600, 10, 20)).ConfigureAwait(false);
        await store.SetShortcutSettingsAsync(
            new ShortcutSettings("Alt+Left", "Alt+P", "Alt+Right")).ConfigureAwait(false);

        var window = await store.GetWindowSettingsAsync().ConfigureAwait(false);
        var shortcuts = await store.GetShortcutSettingsAsync().ConfigureAwait(false);

        Assert.IsNotNull(window);
        Assert.AreEqual(800, window.Width);
        Assert.AreEqual(600, window.Height);
        Assert.AreEqual(10, window.X);
        Assert.AreEqual(20, window.Y);
        Assert.AreEqual("Alt+Left", shortcuts.Previous, StringComparer.Ordinal);
        Assert.AreEqual("Alt+P", shortcuts.PlayPause, StringComparer.Ordinal);
        Assert.AreEqual("Alt+Right", shortcuts.Next, StringComparer.Ordinal);
    }

    [TestMethod]
    public async Task WindowMaximized_RoundTripsThroughBothBundledWriters()
    {
        using var database = new TemporarySqliteDatabase();
        var store = database.Store;

        await store.SetWindowSettingsAsync(
            new WindowSettings(800, 600, 10, 20, IsMaximized: true)).ConfigureAwait(false);
        var maximized = (await store.GetSettingsSnapshotAsync().ConfigureAwait(false))
            .ToWindowSettings();

        Assert.IsNotNull(maximized);
        Assert.IsTrue(maximized.IsMaximized);
        Assert.AreEqual(800, maximized.Width);
        Assert.AreEqual(600, maximized.Height);
        Assert.AreEqual(10, maximized.X);
        Assert.AreEqual(20, maximized.Y);

        await store.SetWindowAndVolumeAsync(
            new WindowSettings(900, 700, 30, 40, IsMaximized: false),
            volume: 42.5,
            isMuted: true).ConfigureAwait(false);
        var restored = await store.GetWindowSettingsAsync().ConfigureAwait(false);

        Assert.IsNotNull(restored);
        Assert.IsFalse(restored.IsMaximized);
        Assert.AreEqual(900, restored.Width);
        Assert.AreEqual(700, restored.Height);
        Assert.AreEqual(30, restored.X);
        Assert.AreEqual(40, restored.Y);
    }

    [TestMethod]
    public async Task WindowSettingsWithoutMaximizedKey_DefaultToNotMaximized()
    {
        using var database = new TemporarySqliteDatabase();
        var store = database.Store;
        using var connection = new SqliteConnection($"Data Source={database.DatabasePath}");
        await connection.OpenAsync().ConfigureAwait(false);
        using var command = connection.CreateCommand();
        command.CommandText =
            "CREATE TABLE settings (key TEXT PRIMARY KEY, value TEXT NOT NULL);\n" +
            "INSERT INTO settings (key, value) VALUES\n" +
            "('window_width', '800'),\n" +
            "('window_height', '600'),\n" +
            "('window_x', '10'),\n" +
            "('window_y', '20');";
        _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);

        var window = (await store.GetSettingsSnapshotAsync().ConfigureAwait(false))
            .ToWindowSettings();

        Assert.IsNotNull(window);
        Assert.IsFalse(window.IsMaximized);
        Assert.AreEqual(800, window.Width);
        Assert.AreEqual(600, window.Height);
        Assert.AreEqual(10, window.X);
        Assert.AreEqual(20, window.Y);
    }

    [TestMethod]
    public async Task IsMuted_RoundTripsAndHandlesMalformedValues()
    {
        using var database = new TemporarySqliteDatabase();
        var store = database.Store;

        await store.SetIsMutedAsync(isMuted: true).ConfigureAwait(false);
        await store.SetIsShuffleEnabledAsync(isShuffleEnabled: true).ConfigureAwait(false);
        await store.SetIsLoopEnabledAsync(isLoopEnabled: true).ConfigureAwait(false);
        Assert.IsTrue(await store.GetIsMutedAsync().ConfigureAwait(false));

        await store.SetIsMutedAsync(isMuted: false).ConfigureAwait(false);
        Assert.IsFalse(await store.GetIsMutedAsync().ConfigureAwait(false));

        using var connection = new SqliteConnection($"Data Source={database.DatabasePath}");
        await connection.OpenAsync().ConfigureAwait(false);
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE settings SET value = 'invalid' WHERE key = 'is_muted';";
        _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);

        Assert.IsNull(await store.GetIsMutedAsync().ConfigureAwait(false));
    }

    [TestMethod]
    public async Task IsShuffleEnabled_RoundTripsAndHandlesMalformedValues()
    {
        using var database = new TemporarySqliteDatabase();
        var store = database.Store;

        await store.SetIsShuffleEnabledAsync(isShuffleEnabled: true).ConfigureAwait(false);
        await store.SetIsLoopEnabledAsync(isLoopEnabled: true).ConfigureAwait(false);
        Assert.IsTrue(await store.GetIsShuffleEnabledAsync().ConfigureAwait(false));

        await store.SetIsShuffleEnabledAsync(isShuffleEnabled: false).ConfigureAwait(false);
        Assert.IsFalse(await store.GetIsShuffleEnabledAsync().ConfigureAwait(false));

        using var connection = new SqliteConnection($"Data Source={database.DatabasePath}");
        await connection.OpenAsync().ConfigureAwait(false);
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE settings SET value = 'invalid' WHERE key = 'is_shuffle_enabled';";
        _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);

        Assert.IsNull(await store.GetIsShuffleEnabledAsync().ConfigureAwait(false));
    }

    [TestMethod]
    public async Task IsLoopEnabled_RoundTripsAndHandlesMalformedValues()
    {
        using var database = new TemporarySqliteDatabase();
        var store = database.Store;

        await store.SetIsLoopEnabledAsync(isLoopEnabled: true).ConfigureAwait(false);
        Assert.IsTrue(await store.GetIsLoopEnabledAsync().ConfigureAwait(false));

        await store.SetIsLoopEnabledAsync(isLoopEnabled: false).ConfigureAwait(false);
        Assert.IsFalse(await store.GetIsLoopEnabledAsync().ConfigureAwait(false));

        using var connection = new SqliteConnection($"Data Source={database.DatabasePath}");
        await connection.OpenAsync().ConfigureAwait(false);
        using var command = connection.CreateCommand();
        command.CommandText = "UPDATE settings SET value = 'invalid' WHERE key = 'is_loop_enabled';";
        _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);

        Assert.IsNull(await store.GetIsLoopEnabledAsync().ConfigureAwait(false));
    }

    [TestMethod]
    public async Task SettingsSnapshot_ReadsEveryPersistedKeyTogether()
    {
        using var database = new TemporarySqliteDatabase();
        var store = database.Store;

        await store.SetWindowSettingsAsync(new WindowSettings(800, 600, 10, 20)).ConfigureAwait(false);
        await store.SetShortcutSettingsAsync(
            new ShortcutSettings("Alt+Left", "Alt+P", "Alt+Right")).ConfigureAwait(false);
        await store.SetVolumeAsync(42.5).ConfigureAwait(false);
        await store.SetIsMutedAsync(isMuted: true).ConfigureAwait(false);
        await store.SetIsShuffleEnabledAsync(isShuffleEnabled: true).ConfigureAwait(false);
        await store.SetIsLoopEnabledAsync(isLoopEnabled: true).ConfigureAwait(false);
        await store.SetLastMusicFolderAsync("C:\\Music").ConfigureAwait(false);
        await store.SetLastMusicTrackAsync("C:\\Music\\song.mp3").ConfigureAwait(false);

        var snapshot = await store.GetSettingsSnapshotAsync().ConfigureAwait(false);
        var window = snapshot.ToWindowSettings();
        var shortcuts = snapshot.ToShortcutSettings();

        Assert.AreEqual("C:\\Music", snapshot.LastMusicFolder, StringComparer.Ordinal);
        Assert.AreEqual("C:\\Music\\song.mp3", snapshot.LastMusicTrack, StringComparer.Ordinal);
        Assert.IsNotNull(window);
        Assert.AreEqual(800, window.Width);
        Assert.AreEqual(600, window.Height);
        Assert.AreEqual(10, window.X);
        Assert.AreEqual(20, window.Y);
        Assert.AreEqual(42.5, snapshot.Volume);
        Assert.IsTrue(snapshot.IsMuted);
        Assert.IsTrue(snapshot.IsShuffleEnabled);
        Assert.IsTrue(snapshot.IsLoopEnabled);
        Assert.AreEqual("Alt+Left", shortcuts.Previous, StringComparer.Ordinal);
        Assert.AreEqual("Alt+P", shortcuts.PlayPause, StringComparer.Ordinal);
        Assert.AreEqual("Alt+Right", shortcuts.Next, StringComparer.Ordinal);
    }

    [TestMethod]
    public async Task SetWindowAndVolumeAsync_RollsBackAllKeysWhenAWriteFails()
    {
        using var database = new TemporarySqliteDatabase();
        var store = database.Store;
        await store.SetWindowWidthAsync(100).ConfigureAwait(false);

        using var connection = new SqliteConnection($"Data Source={database.DatabasePath}");
        await connection.OpenAsync().ConfigureAwait(false);
        using var command = connection.CreateCommand();
        command.CommandText =
            "CREATE TRIGGER fail_window_height_insert BEFORE INSERT ON settings\n" +
            "WHEN NEW.key = 'window_height'\n" +
            "BEGIN SELECT RAISE(ABORT, 'blocked'); END;\n" +
            "CREATE TRIGGER fail_window_height_update BEFORE UPDATE ON settings\n" +
            "WHEN NEW.key = 'window_height'\n" +
            "BEGIN SELECT RAISE(ABORT, 'blocked'); END;";
        _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);

        _ = await Assert.ThrowsExactlyAsync<SqliteException>(
            () => store.SetWindowAndVolumeAsync(
                new WindowSettings(800, 600, 10, 20),
                volume: 42.5,
                isMuted: true)).ConfigureAwait(false);

        Assert.AreEqual(100, await store.GetWindowWidthAsync().ConfigureAwait(false));
        Assert.IsNull(await store.GetVolumeAsync().ConfigureAwait(false));
        Assert.IsNull(await store.GetIsMutedAsync().ConfigureAwait(false));
    }

    [TestMethod]
    public async Task Initialization_RunsOnlyOncePerStoreInstance()
    {
        using var database = new TemporarySqliteDatabase();
        var store = database.Store;
        Assert.IsNull(await store.GetVolumeAsync().ConfigureAwait(false));

        using (var connection = new SqliteConnection($"Data Source={database.DatabasePath}"))
        {
            await connection.OpenAsync().ConfigureAwait(false);
            using var command = connection.CreateCommand();
            command.CommandText = "DROP TABLE settings;";
            _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        }

        _ = await Assert.ThrowsExactlyAsync<SqliteException>(
            store.GetVolumeAsync).ConfigureAwait(false);

        var newStore = database.Store;
        Assert.IsNull(await newStore.GetVolumeAsync().ConfigureAwait(false));
    }

    [TestMethod]
    public async Task ConcurrentFirstUse_InitializesWithoutFailures()
    {
        using var database = new TemporarySqliteDatabase();
        var store = database.Store;

        var writes = Enumerable.Range(0, 20)
            .Select(index => store.SetVolumeAsync(index))
            .ToArray();
        await Task.WhenAll(writes).ConfigureAwait(false);

        Assert.IsNotNull(await store.GetVolumeAsync().ConfigureAwait(false));
    }

    [TestMethod]
    public void Constructor_RejectsBlankDatabasePath()
    {
        _ = Assert.ThrowsExactly<ArgumentException>(() => new SqliteSettingsStore(" "));
    }

    [TestMethod]
    public async Task Getter_PropagatesDatabaseOpenFailure()
    {
        using var directory = new TemporaryDirectory();
        var store = new SqliteSettingsStore(directory.Path);

        _ = await Assert.ThrowsExactlyAsync<SqliteException>(
            store.GetLastMusicFolderAsync).ConfigureAwait(false);
    }
}