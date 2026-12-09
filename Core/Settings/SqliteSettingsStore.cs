using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;


using Microsoft.Data.Sqlite;

namespace Tsuki.Core.Settings;

[SuppressMessage(
    "Design",
    "CA1001:Types that own disposable fields should be disposable",
    Justification = "The store lives for the application lifetime, and the initialization semaphore owns no unmanaged resources.")]
internal sealed class SqliteSettingsStore : ISettingsStore
{
    private const string LastMusicFolderKey = "last_music_folder";
    private const string LastMusicTrackKey = "last_music_track";
    private const string WindowWidthKey = "window_width";
    private const string WindowHeightKey = "window_height";
    private const string WindowXKey = "window_x";
    private const string WindowYKey = "window_y";
    private const string WindowMaximizedKey = "window_maximized";
    private const string VolumeKey = "volume";
    private const string IsMutedKey = "is_muted";
    private const string IsShuffleEnabledKey = "is_shuffle_enabled";
    private const string IsLoopEnabledKey = "is_loop_enabled";
    private const string PreviousShortcutKey = "previous_shortcut";
    private const string PlayPauseShortcutKey = "play_pause_shortcut";
    private const string NextShortcutKey = "next_shortcut";
    private readonly string _databasePath;
    private readonly SemaphoreSlim _initializationLock = new(1, 1);
    private int _isInitialized;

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

    public async Task<SettingsSnapshot> GetSettingsSnapshotAsync()
    {
        var values = await ReadAllValuesAsync().ConfigureAwait(false);
        return new SettingsSnapshot(
            values.GetValueOrDefault(LastMusicFolderKey),
            values.GetValueOrDefault(LastMusicTrackKey),
            ParseDouble(values.GetValueOrDefault(WindowWidthKey)),
            ParseDouble(values.GetValueOrDefault(WindowHeightKey)),
            ParseDouble(values.GetValueOrDefault(WindowXKey)),
            ParseDouble(values.GetValueOrDefault(WindowYKey)),
            ParseDouble(values.GetValueOrDefault(VolumeKey)),
            ParseBool(values.GetValueOrDefault(IsMutedKey)),
            values.GetValueOrDefault(PreviousShortcutKey),
            values.GetValueOrDefault(PlayPauseShortcutKey),
            values.GetValueOrDefault(NextShortcutKey),
            ParseBool(values.GetValueOrDefault(IsShuffleEnabledKey)),
            ParseBool(values.GetValueOrDefault(IsLoopEnabledKey)),
            ParseBool(values.GetValueOrDefault(WindowMaximizedKey)));
    }

    public async Task<string?> GetLastMusicFolderAsync()
    {
        return await GetStringAsync(LastMusicFolderKey).ConfigureAwait(false);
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
        await SetStringAsync(WindowWidthKey, FormatDouble(width)).ConfigureAwait(false);
    }

    public async Task<double?> GetWindowHeightAsync()
    {
        return await GetDoubleAsync(WindowHeightKey).ConfigureAwait(false);
    }

    public async Task SetWindowHeightAsync(double height)
    {
        await SetStringAsync(WindowHeightKey, FormatDouble(height)).ConfigureAwait(false);
    }

    public async Task<double?> GetWindowXAsync()
    {
        return await GetDoubleAsync(WindowXKey).ConfigureAwait(false);
    }

    public async Task SetWindowXAsync(double x)
    {
        await SetStringAsync(WindowXKey, FormatDouble(x)).ConfigureAwait(false);
    }

    public async Task<double?> GetWindowYAsync()
    {
        return await GetDoubleAsync(WindowYKey).ConfigureAwait(false);
    }

    public async Task SetWindowYAsync(double y)
    {
        await SetStringAsync(WindowYKey, FormatDouble(y)).ConfigureAwait(false);
    }

    public async Task<double?> GetVolumeAsync()
    {
        return await GetDoubleAsync(VolumeKey).ConfigureAwait(false);
    }

    public async Task SetVolumeAsync(double volume)
    {
        await SetStringAsync(VolumeKey, FormatDouble(volume)).ConfigureAwait(false);
    }

    public async Task<bool?> GetIsMutedAsync()
    {
        var value = await GetStringAsync(IsMutedKey).ConfigureAwait(false);
        return ParseBool(value);
    }

    public async Task SetIsMutedAsync(bool isMuted)
    {
        await SetStringAsync(IsMutedKey, FormatBool(isMuted)).ConfigureAwait(false);
    }

    public async Task<bool?> GetIsShuffleEnabledAsync()
    {
        var value = await GetStringAsync(IsShuffleEnabledKey).ConfigureAwait(false);
        return ParseBool(value);
    }

    public async Task SetIsShuffleEnabledAsync(bool isShuffleEnabled)
    {
        await SetStringAsync(IsShuffleEnabledKey, FormatBool(isShuffleEnabled)).ConfigureAwait(false);
    }

    public async Task<bool?> GetIsLoopEnabledAsync()
    {
        var value = await GetStringAsync(IsLoopEnabledKey).ConfigureAwait(false);
        return ParseBool(value);
    }

    public async Task SetIsLoopEnabledAsync(bool isLoopEnabled)
    {
        await SetStringAsync(IsLoopEnabledKey, FormatBool(isLoopEnabled)).ConfigureAwait(false);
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
        var snapshot = await GetSettingsSnapshotAsync().ConfigureAwait(false);
        return snapshot.ToWindowSettings();
    }

    public Task SetWindowSettingsAsync(WindowSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return WriteBatchAsync(
            (WindowWidthKey, FormatDouble(settings.Width)),
            (WindowHeightKey, FormatDouble(settings.Height)),
            (WindowXKey, FormatDouble(settings.X)),
            (WindowYKey, FormatDouble(settings.Y)),
            (WindowMaximizedKey, FormatBool(settings.IsMaximized)));
    }

    public Task SetWindowAndVolumeAsync(WindowSettings settings, double volume, bool isMuted)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return WriteBatchAsync(
            (WindowWidthKey, FormatDouble(settings.Width)),
            (WindowHeightKey, FormatDouble(settings.Height)),
            (WindowXKey, FormatDouble(settings.X)),
            (WindowYKey, FormatDouble(settings.Y)),
            (WindowMaximizedKey, FormatBool(settings.IsMaximized)),
            (VolumeKey, FormatDouble(volume)),
            (IsMutedKey, FormatBool(isMuted)));
    }

    public async Task<ShortcutSettings> GetShortcutSettingsAsync()
    {
        var snapshot = await GetSettingsSnapshotAsync().ConfigureAwait(false);
        return snapshot.ToShortcutSettings();
    }

    public Task SetShortcutSettingsAsync(ShortcutSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return WriteBatchAsync(
            (PreviousShortcutKey, settings.Previous),
            (PlayPauseShortcutKey, settings.PlayPause),
            (NextShortcutKey, settings.Next));
    }

    private async Task<Dictionary<string, string>> ReadAllValuesAsync()
    {
        var connection = await OpenConnectionAsync().ConfigureAwait(false);
        await using var connectionLifetime = connection.ConfigureAwait(false);
        var command = connection.CreateCommand();
        await using var commandLifetime = command.ConfigureAwait(false);
        command.CommandText = "SELECT key, value FROM settings;";

        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        await using var readerLifetime = reader.ConfigureAwait(false);
        while (await reader.ReadAsync().ConfigureAwait(false))
            values[reader.GetString(0)] = reader.GetString(1);

        return values;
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
        return ParseDouble(value);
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

    private async Task WriteBatchAsync(params (string Key, string Value)[] values)
    {
        var connection = await OpenConnectionAsync().ConfigureAwait(false);
        await using var connectionLifetime = connection.ConfigureAwait(false);
        var transaction = (SqliteTransaction)await connection.BeginTransactionAsync().ConfigureAwait(false);
        await using var transactionLifetime = transaction.ConfigureAwait(false);
        foreach (var (key, value) in values)
        {
            await SetStringAsync(
                connection: connection,
                transaction: transaction,
                key: key,
                value: value).ConfigureAwait(false);
        }

        await transaction.CommitAsync().ConfigureAwait(false);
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
        await EnsureInitializedAsync().ConfigureAwait(false);

        var connection = new SqliteConnection($"Data Source={_databasePath}");
        try
        {
            await connection.OpenAsync().ConfigureAwait(false);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private async Task EnsureInitializedAsync()
    {
        if (Volatile.Read(ref _isInitialized) != 0)
            return;

        await _initializationLock.WaitAsync().ConfigureAwait(false);
        try
        {
            if (Volatile.Read(ref _isInitialized) != 0)
                return;

            Directory.CreateDirectory(Path.GetDirectoryName(_databasePath)!);

            var connection = new SqliteConnection($"Data Source={_databasePath}");
            await using var connectionLifetime = connection.ConfigureAwait(false);
            await connection.OpenAsync().ConfigureAwait(false);

            var command = connection.CreateCommand();
            await using var commandLifetime = command.ConfigureAwait(false);
            command.CommandText =
                "CREATE TABLE IF NOT EXISTS settings (\n" +
                "key TEXT PRIMARY KEY,\n" +
                "value TEXT NOT NULL\n" +
                ");";
            _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);

            Volatile.Write(ref _isInitialized, 1);
        }
        finally
        {
            _ = _initializationLock.Release();
        }
    }

    private static double? ParseDouble(string? value)
    {
        return double.TryParse(
            value,
            NumberStyles.Float,
            CultureInfo.InvariantCulture,
            out var result)
            ? result
            : null;
    }

    private static bool? ParseBool(string? value)
    {
        return bool.TryParse(value, out var result) ? result : null;
    }

    private static string FormatDouble(double value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }

    private static string FormatBool(bool value)
    {
        return value ? "true" : "false";
    }
}