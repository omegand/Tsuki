using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace Tsuki.Core.Settings;

internal interface ITrackDurationCache
{
    Task<IReadOnlyDictionary<string, TimeSpan>> GetDurationsAsync(IReadOnlyList<string> filePaths);
    Task SetDurationAsync(string filePath, long fileSize, long lastWriteTicks, TimeSpan duration);
}
