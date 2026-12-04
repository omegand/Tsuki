using System;
using System.Threading;
using System.Threading.Tasks;

namespace Tsuki.Core.Audio;

internal interface ITrackDurationResolver
{
    Task<TimeSpan?> ResolveAsync(string filePath, CancellationToken cancellationToken);
}
