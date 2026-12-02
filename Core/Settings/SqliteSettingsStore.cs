using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Data.Sqlite;

namespace Tsuki.Core.Settings;

internal sealed class SqliteSettingsStore : ISettingsStore
{
    private const string LastMusicFolderKey = "last_music_folder";
    private const string LastMusicTrackKey = "last_music_track";
    private const string WindowWidthKey = "window_width";
    private const string WindowHeightKey = "window_height";
    private const string WindowXKey = "window_x";
    private const string WindowYKey = "window_y";
    private const string VolumeKey = "volume";
    private const string IsMutedKey = "is_muted";
    private const string PreviousShortcutKey = "previous_shortcut";
    private const string PlayPauseShortcutKey = "play_pause_shortcut";
    private const string NextShortcutKey = "next_shortcut";
    private readonly string _databasePath;

    public SqliteSettingsStore()
        : this(Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Tsuki",
            "settings.db"))
    {
    }

    public SqliteSettingsStore(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        _databasePath = databasePath;
    }

    public async Task<string?> GetLastMusicFolderAsync()
    {
        var connection = await OpenConnectionAsync().ConfigureAwait(false);
        await using var connectionLifetime = connection.ConfigureAwait(false);
        var command = connection.CreateCommand();
        await using var commandLifetime = command.ConfigureAwait(false);
        command.CommandText = "SELECT value FROM settings WHERE key = $key;";
        _ = command.Parameters.AddWithValue("$key", LastMusicFolderKey);

        return await command.ExecuteScalarAsync().ConfigureAwait(false) as string;
    }

    public async Task SetLastMusicFolderAsync(string folderPath)
    {
        await SetStringAsync(LastMusicFolderKey, folderPath).ConfigureAwait(false);
    }

    public async Task<string?> GetLastMusicTrackAsync()
    {
        return await GetStringAsync(LastMusicTrackKey).ConfigureAwait(false);
    }

    public async Task SetLastMusicTrackAsync(string trackPath)
    {
        await SetStringAsync(LastMusicTrackKey, trackPath).ConfigureAwait(false);
    }

    public async Task<double?> GetWindowWidthAsync()
    {
        return await GetDoubleAsync(WindowWidthKey).ConfigureAwait(false);
    }

    public async Task SetWindowWidthAsync(double width)
    {
        await SetStringAsync(WindowWidthKey, width.ToString(System.Globalization.CultureInfo.InvariantCulture)).ConfigureAwait(false);
    }

    public async Task<double?> GetWindowHeightAsync()
    {
        return await GetDoubleAsync(WindowHeightKey).ConfigureAwait(false);
    }

    public async Task SetWindowHeightAsync(double height)
    {
        await SetStringAsync(WindowHeightKey, height.ToString(System.Globalization.CultureInfo.InvariantCulture)).ConfigureAwait(false);
    }

    public async Task<double?> GetWindowXAsync()
    {
        return await GetDoubleAsync(WindowXKey).ConfigureAwait(false);
    }

    public async Task SetWindowXAsync(double x)
    {
        await SetStringAsync(WindowXKey, x.ToString(System.Globalization.CultureInfo.InvariantCulture)).ConfigureAwait(false);
    }

    public async Task<double?> GetWindowYAsync()
    {
        return await GetDoubleAsync(WindowYKey).ConfigureAwait(false);
    }

    public async Task SetWindowYAsync(double y)
    {
        await SetStringAsync(WindowYKey, y.ToString(System.Globalization.CultureInfo.InvariantCulture)).ConfigureAwait(false);
    }

    public async Task<double?> GetVolumeAsync()
    {
        return await GetDoubleAsync(VolumeKey).ConfigureAwait(false);
    }

    public async Task SetVolumeAsync(double volume)
    {
        await SetStringAsync(VolumeKey, volume.ToString(System.Globalization.CultureInfo.InvariantCulture)).ConfigureAwait(false);
    }

    public async Task<bool?> GetIsMutedAsync()
    {
        var value = await GetStringAsync(IsMutedKey).ConfigureAwait(false);
        return bool.TryParse(value, out var result) ? result : null;
    }

    public async Task SetIsMutedAsync(bool isMuted)
    {
        await SetStringAsync(IsMutedKey, isMuted ? "true" : "false").ConfigureAwait(false);
    }

    public async Task<string?> GetPreviousShortcutAsync()
    {
        return await GetStringAsync(PreviousShortcutKey).ConfigureAwait(false);
    }

    public async Task SetPreviousShortcutAsync(string shortcut)
    {
        await SetStringAsync(PreviousShortcutKey, shortcut).ConfigureAwait(false);
    }

    public async Task<string?> GetPlayPauseShortcutAsync()
    {
        return await GetStringAsync(PlayPauseShortcutKey).ConfigureAwait(false);
    }

    public async Task SetPlayPauseShortcutAsync(string shortcut)
    {
        await SetStringAsync(PlayPauseShortcutKey, shortcut).ConfigureAwait(false);
    }

    public async Task<string?> GetNextShortcutAsync()
    {
        return await GetStringAsync(NextShortcutKey).ConfigureAwait(false);
    }

    public async Task SetNextShortcutAsync(string shortcut)
    {
        await SetStringAsync(NextShortcutKey, shortcut).ConfigureAwait(false);
    }

    public async Task<WindowSettings?> GetWindowSettingsAsync()
    {
        var width = await GetWindowWidthAsync().ConfigureAwait(false);
        var height = await GetWindowHeightAsync().ConfigureAwait(false);
        var x = await GetWindowXAsync().ConfigureAwait(false);
        var y = await GetWindowYAsync().ConfigureAwait(false);
        return width.HasValue && height.HasValue && x.HasValue && y.HasValue
            ? new WindowSettings(width.Value, height.Value, x.Value, y.Value)
            : null;
    }

    public async Task SetWindowSettingsAsync(WindowSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var connection = await OpenConnectionAsync().ConfigureAwait(false);
        await using var connectionLifetime = connection.ConfigureAwait(false);
        var transaction = (SqliteTransaction)await connection.BeginTransactionAsync().ConfigureAwait(false);
        await using var transactionLifetime = transaction.ConfigureAwait(false);
        await SetStringAsync(connection, transaction, WindowWidthKey, settings.Width.ToString(System.Globalization.CultureInfo.InvariantCulture)).ConfigureAwait(false);
        await SetStringAsync(connection, transaction, WindowHeightKey, settings.Height.ToString(System.Globalization.CultureInfo.InvariantCulture)).ConfigureAwait(false);
        await SetStringAsync(connection, transaction, WindowXKey, settings.X.ToString(System.Globalization.CultureInfo.InvariantCulture)).ConfigureAwait(false);
        await SetStringAsync(connection, transaction, WindowYKey, settings.Y.ToString(System.Globalization.CultureInfo.InvariantCulture)).ConfigureAwait(false);
        await transaction.CommitAsync().ConfigureAwait(false);
    }

    public async Task<ShortcutSettings> GetShortcutSettingsAsync()
    {
        return new ShortcutSettings(
            await GetPreviousShortcutAsync().ConfigureAwait(false) ?? "Ctrl+Left",
            await GetPlayPauseShortcutAsync().ConfigureAwait(false) ?? "Ctrl+P",
            await GetNextShortcutAsync().ConfigureAwait(false) ?? "Ctrl+Right");
    }

    public async Task SetShortcutSettingsAsync(ShortcutSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        await SetPreviousShortcutAsync(settings.Previous).ConfigureAwait(false);
        await SetPlayPauseShortcutAsync(settings.PlayPause).ConfigureAwait(false);
        await SetNextShortcutAsync(settings.Next).ConfigureAwait(false);
    }

    private async Task<string?> GetStringAsync(string key)
    {
        var connection = await OpenConnectionAsync().ConfigureAwait(false);
        await using var connectionLifetime = connection.ConfigureAwait(false);
        var command = connection.CreateCommand();
        await using var commandLifetime = command.ConfigureAwait(false);
        command.CommandText = "SELECT value FROM settings WHERE key = $key;";
        _ = command.Parameters.AddWithValue("$key", key);
        return await command.ExecuteScalarAsync().ConfigureAwait(false) as string;
    }

    private async Task<double?> GetDoubleAsync(string key)
    {
        var value = await GetStringAsync(key).ConfigureAwait(false);
        return double.TryParse(value, System.Globalization.NumberStyles.Float,
            System.Globalization.CultureInfo.InvariantCulture, out var result)
            ? result
            : null;
    }

    private async Task SetStringAsync(string key, string value)
    {
        var connection = await OpenConnectionAsync().ConfigureAwait(false);
        await using var connectionLifetime = connection.ConfigureAwait(false);
        await SetStringAsync(
            connection: connection,
            transaction: null,
            key: key,
            value: value).ConfigureAwait(false);
    }

    private static async Task SetStringAsync(
        SqliteConnection connection,
        SqliteTransaction? transaction,
        string key,
        string value)
    {
        var command = connection.CreateCommand();
        await using var commandLifetime = command.ConfigureAwait(false);
        command.Transaction = transaction;
        command.CommandText =
            "INSERT INTO settings (key, value)\n" +
            "VALUES ($key, $value)\n" +
            "ON CONFLICT(key) DO UPDATE SET value = excluded.value;";
        _ = command.Parameters.AddWithValue("$key", key);
        _ = command.Parameters.AddWithValue("$value", value);
        _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    private async Task<SqliteConnection> OpenConnectionAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_databasePath)!);

        var connection = new SqliteConnection($"Data Source={_databasePath}");
        try
        {
            await connection.OpenAsync().ConfigureAwait(false);

            var command = connection.CreateCommand();
            await using var commandLifetime = command.ConfigureAwait(false);
            command.CommandText =
                "CREATE TABLE IF NOT EXISTS settings (\n" +
                "key TEXT PRIMARY KEY,\n" +
                "value TEXT NOT NULL\n" +
                ");";
            _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);

            return connection;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }
}