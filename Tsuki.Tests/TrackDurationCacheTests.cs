using Microsoft.Data.Sqlite;

using Tsuki.Core.Settings;

namespace Tsuki.Tests;

[TestClass]
public sealed class TrackDurationCacheTests
{
    [TestMethod]
    public async Task GetDurationsAsync_RequiresMatchingFileIdentity()
    {
        using var directory = new TemporaryDirectory();
        var databasePath = Path.Combine(directory.Path, "cache.db");
        var trackPath = directory.CreateFile("song.mp3");
        await File.WriteAllTextAsync(trackPath, "audio").ConfigureAwait(false);
        var file = new FileInfo(trackPath);
        var cache = new SqliteTrackDurationCache(databasePath);
        await cache.SetDurationAsync(trackPath, file.Length, file.LastWriteTimeUtc.Ticks, TimeSpan.FromMinutes(2)).ConfigureAwait(false);

        var valid = await cache.GetDurationsAsync([trackPath]).ConfigureAwait(false);
        Assert.AreEqual(TimeSpan.FromMinutes(2), valid[trackPath]);

        await cache.SetDurationAsync(trackPath, file.Length + 1, file.LastWriteTimeUtc.Ticks, TimeSpan.FromMinutes(4)).ConfigureAwait(false);
        var stale = await cache.GetDurationsAsync([trackPath]).ConfigureAwait(false);
        Assert.IsFalse(stale.ContainsKey(trackPath));
        using var connection = new SqliteConnection($"Data Source={databasePath}");
        SqliteConnection.ClearPool(connection);
    }
}
