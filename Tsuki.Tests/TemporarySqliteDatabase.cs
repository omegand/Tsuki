using Microsoft.Data.Sqlite;


using Tsuki.Core.Settings;

namespace Tsuki.Tests;

internal sealed class TemporarySqliteDatabase : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public string DatabasePath => Path.Combine(_directory.Path, "settings.db");
    public SqliteSettingsStore Store => new(DatabasePath);

    public void Dispose()
    {
        using var connection = new SqliteConnection($"Data Source={DatabasePath}");
        SqliteConnection.ClearPool(connection);
        _directory.Dispose();
    }
}