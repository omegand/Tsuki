using Tsuki.Core.Library;

namespace Tsuki.Tests;

internal sealed class StubMusicLibrary : IMusicLibrary
{
    private readonly MusicTrack[]? _tracks;
    private readonly Exception? _exception;
    private readonly Func<Task<MusicTrack[]>>? _scan;

    public StubMusicLibrary(params MusicTrack[] tracks)
    {
        _tracks = tracks;
    }

    public StubMusicLibrary(Exception exception)
    {
        _exception = exception;
    }

    public StubMusicLibrary(Func<Task<MusicTrack[]>> scan)
    {
        _scan = scan;
    }

    public Task<MusicTrack[]> ScanAsync(string folderPath)
    {
        if (_scan is not null)
            return _scan();

        return _exception is not null ? Task.FromException<MusicTrack[]>(_exception) : Task.FromResult(_tracks!);
    }
}
