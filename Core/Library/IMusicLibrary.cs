using System.Threading.Tasks;

namespace Tsuki.Core.Library;

internal interface IMusicLibrary
{
    Task<MusicTrack[]> ScanAsync(string folderPath);
}
