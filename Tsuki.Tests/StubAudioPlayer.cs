using Tsuki.Core.Audio;

namespace Tsuki.Tests;

internal sealed class StubAudioPlayer : IAudioPlayerService
{
    private readonly List<string> _playedPaths = [];
    private EventHandler<TimeSpan>? _positionChanged;

    public event EventHandler? EndReached;
    public event EventHandler<TimeSpan>? PositionChanged
    {
        add => _positionChanged += value;
        remove => _positionChanged -= value;
    }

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
    public int PositionChangedSubscriberCount => _positionChanged?.GetInvocationList().Length ?? 0;

    public bool Play(string filePath, TimeSpan? knownDuration = null)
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

    public void Seek(TimeSpan position)
    {
        SoughtPositions.Add(position);
    }

    public void RaiseEndReached()
    {
        EndReached?.Invoke(this, EventArgs.Empty);
    }

    public void RaisePositionChanged(TimeSpan position)
    {
        Position = position;
        _positionChanged?.Invoke(this, position);
    }

    public void Dispose()
    {
        if (IsDisposed)
        {
            return;
        }

        Stop();
        IsDisposed = true;
    }
}
