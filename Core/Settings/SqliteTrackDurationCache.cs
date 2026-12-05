using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using Microsoft.Data.Sqlite;

namespace Tsuki.Core.Settings;

internal sealed class SqliteTrackDurationCache : ITrackDurationCache
{
    private readonly string _databasePath;

    public SqliteTrackDurationCache()
        : this(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Tsuki", "settings.db")) { }

    public SqliteTrackDurationCache(string databasePath)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(databasePath);
        _databasePath = databasePath;
    }

    public async Task<IReadOnlyDictionary<string, TimeSpan>> GetDurationsAsync(IReadOnlyList<string> filePaths)
    {
        var result = new Dictionary<string, TimeSpan>(StringComparer.OrdinalIgnoreCase);
        if (filePaths.Count == 0)
            return result;

        var connection = await OpenAsync().ConfigureAwait(false);
        await using var connectionLifetime = connection.ConfigureAwait(false);
        var command = connection.CreateCommand();
        await using var commandLifetime = command.ConfigureAwait(false);
        command.CommandText = "SELECT file_path, file_size, last_write_ticks, duration_ms FROM track_durations;";
        var reader = await command.ExecuteReaderAsync().ConfigureAwait(false);
        await using var readerLifetime = reader.ConfigureAwait(false);
        var requested = new HashSet<string>(filePaths, StringComparer.OrdinalIgnoreCase);
        while (await reader.ReadAsync().ConfigureAwait(false))
        {
            var path = reader.GetString(0);
            if (!requested.Contains(path)) continue;
            try
            {
                var file = new FileInfo(path);
                if (file.Exists && file.Length == reader.GetInt64(1) && file.LastWriteTimeUtc.Ticks == reader.GetInt64(2))
                    result[path] = TimeSpan.FromMilliseconds(reader.GetInt64(3));
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
        return result;
    }

    public async Task SetDurationAsync(string filePath, long fileSize, long lastWriteTicks, TimeSpan duration)
    {
        if (duration <= TimeSpan.Zero) return;
        var connection = await OpenAsync().ConfigureAwait(false);
        await using var connectionLifetime = connection.ConfigureAwait(false);
        var command = connection.CreateCommand();
        await using var commandLifetime = command.ConfigureAwait(false);
        command.CommandText = "INSERT INTO track_durations(file_path,file_size,last_write_ticks,duration_ms) VALUES($path,$size,$ticks,$duration) ON CONFLICT(file_path) DO UPDATE SET file_size=excluded.file_size,last_write_ticks=excluded.last_write_ticks,duration_ms=excluded.duration_ms;";
        _ = command.Parameters.AddWithValue("$path", filePath);
        _ = command.Parameters.AddWithValue("$size", fileSize);
        _ = command.Parameters.AddWithValue("$ticks", lastWriteTicks);
        _ = command.Parameters.AddWithValue("$duration", (long)duration.TotalMilliseconds);
        _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);
    }

    private async Task<SqliteConnection> OpenAsync()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_databasePath)!);
        var connection = new SqliteConnection($"Data Source={_databasePath}");
        await connection.OpenAsync().ConfigureAwait(false);
        var command = connection.CreateCommand();
        await using var commandLifetime = command.ConfigureAwait(false);
        command.CommandText = "CREATE TABLE IF NOT EXISTS track_durations (file_path TEXT PRIMARY KEY, file_size INTEGER NOT NULL, last_write_ticks INTEGER NOT NULL, duration_ms INTEGER NOT NULL);";
        _ = await command.ExecuteNonQueryAsync().ConfigureAwait(false);
        return connection;
    }
}