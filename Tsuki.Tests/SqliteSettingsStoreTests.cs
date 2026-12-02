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

        Assert.IsNull(await store.GetLastMusicFolderAsync());
        Assert.IsNull(await store.GetLastMusicTrackAsync());
        Assert.IsNull(await store.GetWindowWidthAsync());
        Assert.IsNull(await store.GetWindowHeightAsync());
        Assert.IsNull(await store.GetWindowXAsync());
        Assert.IsNull(await store.GetWindowYAsync());
        Assert.IsNull(await store.GetVolumeAsync());
        Assert.IsNull(await store.GetIsMutedAsync());
        Assert.IsNull(await store.GetPreviousShortcutAsync());
        Assert.IsNull(await store.GetPlayPauseShortcutAsync());
        Assert.IsNull(await store.GetNextShortcutAsync());
    }

    [TestMethod]
    public async Task StringSettings_RoundTripAndPersistAcrossInstances()
    {
        using var database = new TemporarySqliteDatabase();
        var firstStore = database.Store;

        await firstStore.SetLastMusicFolderAsync("C:\\Music");
        await firstStore.SetLastMusicTrackAsync("C:\\Music\\song.mp3");
        await firstStore.SetPreviousShortcutAsync("Alt+Left");
        await firstStore.SetPlayPauseShortcutAsync("Space");
        await firstStore.SetNextShortcutAsync("Alt+Right");

        var reopenedStore = database.Store;

        Assert.AreEqual("C:\\Music", await reopenedStore.GetLastMusicFolderAsync());
        Assert.AreEqual("C:\\Music\\song.mp3", await reopenedStore.GetLastMusicTrackAsync());
        Assert.AreEqual("Alt+Left", await reopenedStore.GetPreviousShortcutAsync());
        Assert.AreEqual("Space", await reopenedStore.GetPlayPauseShortcutAsync());
        Assert.AreEqual("Alt+Right", await reopenedStore.GetNextShortcutAsync());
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
            await store.SetWindowWidthAsync(1234.5);
            await store.SetWindowHeightAsync(567.25);
            await store.SetWindowXAsync(-12.5);
            await store.SetWindowYAsync(45.75);
            await store.SetVolumeAsync(82.5);
            await store.SetVolumeAsync(37.25);

            Assert.AreEqual(1234.5, await store.GetWindowWidthAsync());
            Assert.AreEqual(567.25, await store.GetWindowHeightAsync());
            Assert.AreEqual(-12.5, await store.GetWindowXAsync());
            Assert.AreEqual(45.75, await store.GetWindowYAsync());
            Assert.AreEqual(37.25, await store.GetVolumeAsync());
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
        await using (var connection = new SqliteConnection($"Data Source={database.DatabasePath}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = """
                CREATE TABLE settings (key TEXT PRIMARY KEY, value TEXT NOT NULL);
                INSERT INTO settings (key, value) VALUES ('window_width', 'wide');
                """;
            await command.ExecuteNonQueryAsync();
        }

        Assert.IsNull(await store.GetWindowWidthAsync());
    }

    [TestMethod]
    public async Task WindowAndShortcutBundles_RoundTripTogether()
    {
        using var database = new TemporarySqliteDatabase();
        var store = database.Store;

        await store.SetWindowSettingsAsync(new WindowSettings(800, 600, 10, 20));
        await store.SetShortcutSettingsAsync(
            new ShortcutSettings("Alt+Left", "Alt+P", "Alt+Right"));

        var window = await store.GetWindowSettingsAsync();
        var shortcuts = await store.GetShortcutSettingsAsync();

        Assert.IsNotNull(window);
        Assert.AreEqual(800, window.Width);
        Assert.AreEqual(600, window.Height);
        Assert.AreEqual(10, window.X);
        Assert.AreEqual(20, window.Y);
        Assert.AreEqual("Alt+Left", shortcuts.Previous);
        Assert.AreEqual("Alt+P", shortcuts.PlayPause);
        Assert.AreEqual("Alt+Right", shortcuts.Next);
    }

    [TestMethod]
    public async Task IsMuted_RoundTripsAndHandlesMalformedValues()
    {
        using var database = new TemporarySqliteDatabase();
        var store = database.Store;

        await store.SetIsMutedAsync(true);
        Assert.AreEqual(true, await store.GetIsMutedAsync());

        await store.SetIsMutedAsync(false);
        Assert.AreEqual(false, await store.GetIsMutedAsync());

        await using (var connection = new SqliteConnection($"Data Source={database.DatabasePath}"))
        {
            await connection.OpenAsync();
            await using var command = connection.CreateCommand();
            command.CommandText = "UPDATE settings SET value = 'invalid' WHERE key = 'is_muted';";
            await command.ExecuteNonQueryAsync();
        }

        Assert.IsNull(await store.GetIsMutedAsync());
    }

    [TestMethod]
    public void Constructor_RejectsBlankDatabasePath()
    {
        Assert.ThrowsExactly<ArgumentException>(() => new SqliteSettingsStore(" "));
    }

    [TestMethod]
    public async Task Getter_PropagatesDatabaseOpenFailure()
    {
        using var directory = new TemporaryDirectory();
        var store = new SqliteSettingsStore(directory.Path);

        await Assert.ThrowsExactlyAsync<SqliteException>(
            () => store.GetLastMusicFolderAsync());
    }
}
