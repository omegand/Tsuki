using System;

namespace Tsuki.Core.Audio;

internal interface IAudioPlayerService : IDisposable
{
    event EventHandler? EndReached;

    bool IsPlaying { get; }
    bool IsPaused { get; }
    float Volume { get; set; }
    TimeSpan Position { get; }
    TimeSpan Duration { get; }

    bool Play(string filePath);
    void Pause();
    void Resume();
    void Stop();
    void Seek(TimeSpan position);
}
