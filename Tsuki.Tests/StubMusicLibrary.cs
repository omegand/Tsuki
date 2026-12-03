using Tsuki.Core.Library;

namespace Tsuki.Tests;

internal sealed class StubMusicLibrary : IMusicLibrary
{
    private readonly MusicTrack[]? _tracks;
    private readonly Exception? _exception;

    public StubMusicLibrary(params MusicTrack[] tracks)
    {
        _tracks = tracks;
    }

    public StubMusicLibrary(Exception exception)
    {
        _exception = exception;
    }

    public Task<MusicTrack[]> ScanAsync(string folderPath)
    {
        return _exception is not null ? Task.FromException<MusicTrack[]>(_exception) : Task.FromResult(_tracks!);
    }
}
