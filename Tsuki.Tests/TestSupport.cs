using Tsuki.Common.Threading;
using Tsuki.Core.Audio;
using Tsuki.Core.Library;
using Tsuki.Core.Settings;
using Microsoft.Data.Sqlite;

namespace Tsuki.Tests;

internal sealed class TemporaryDirectory : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(
        System.IO.Path.GetTempPath(),
        $"Tsuki.Tests.{Guid.NewGuid():N}");

    public TemporaryDirectory()
    {
        Directory.CreateDirectory(Path);
    }

    public string CreateFile(string relativePath)
    {
        var path = System.IO.Path.Combine(Path, relativePath);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(path)!);
        File.WriteAllText(path, string.Empty);
        return path;
    }

    public void Dispose()
    {
        Directory.Delete(Path, recursive: true);
    }
}

internal sealed class TemporarySqliteDatabase : IDisposable
{
    private readonly TemporaryDirectory _directory = new();

    public string DatabasePath => System.IO.Path.Combine(_directory.Path, "settings.db");
    public SqliteSettingsStore Store => new(DatabasePath);

    public void Dispose()
    {
        using var connection = new SqliteConnection($"Data Source={DatabasePath}");
        SqliteConnection.ClearPool(connection);
        _directory.Dispose();
    }
}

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
        if (_exception is not null)
        {
            return Task.FromException<MusicTrack[]>(_exception);
        }

        return Task.FromResult(_tracks!);
    }
}

internal sealed class StubAudioPlayer : IAudioPlayerService
{
    private readonly List<string> _playedPaths = [];

    public event EventHandler? EndReached;

    public IReadOnlyList<string> PlayedPaths => _playedPaths;
    public bool IsPlaying { get; private set; }
    public bool IsPaused { get; private set; }
    public float Volume { get; set; } = 1;
    public TimeSpan Position { get; set; }
    public TimeSpan Duration { get; set; }
    public bool PlayResult { get; set; } = true;
    public Exception? PlayException { get; set; }
    public Func<string, bool>? PlayHandler { get; set; }
    public int StopCount { get; private set; }
    public int PauseCount { get; private set; }
    public int ResumeCount { get; private set; }
    public List<TimeSpan> SoughtPositions { get; } = [];
    public bool IsDisposed { get; private set; }

    public bool Play(string filePath)
    {
        _playedPaths.Add(filePath);
        if (PlayException is not null)
        {
            throw PlayException;
        }

        var result = PlayHandler?.Invoke(filePath) ?? PlayResult;
        IsPlaying = result;
        IsPaused = false;
        return result;
    }

    public void Pause()
    {
        PauseCount++;
        IsPlaying = false;
        IsPaused = true;
    }

    public void Resume()
    {
        ResumeCount++;
        IsPlaying = true;
        IsPaused = false;
    }

    public void Stop()
    {
        StopCount++;
        IsPlaying = false;
        IsPaused = false;
    }

    public void Seek(TimeSpan position) => SoughtPositions.Add(position);

    public void RaiseEndReached() => EndReached?.Invoke(this, EventArgs.Empty);

    public void Dispose() => IsDisposed = true;
}

internal sealed class QueuedDispatcher : IMainThreadDispatcher
{
    private readonly Queue<Action> _actions = new();
    private readonly object _gate = new();

    public void Post(Action action)
    {
        lock (_gate)
        {
            _actions.Enqueue(action);
            Monitor.PulseAll(_gate);
        }
    }

    public bool WaitAndRunPending(TimeSpan timeout)
    {
        lock (_gate)
        {
            if (_actions.Count == 0)
            {
                Monitor.Wait(_gate, timeout);
            }

            if (_actions.Count == 0)
            {
                return false;
            }
        }

        RunPending();
        return true;
    }

    public void RunPending()
    {
        while (true)
        {
            Action? action;
            lock (_gate)
            {
                action = _actions.TryDequeue(out var pending) ? pending : null;
            }

            if (action is null)
            {
                return;
            }

            action();
        }
    }
}
