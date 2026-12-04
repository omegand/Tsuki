using System;
using System.Diagnostics.CodeAnalysis;

namespace Tsuki.Core.Audio;

internal interface IAudioPlayerService : IDisposable
{
    event EventHandler? EndReached;

    [SuppressMessage(
        "Usage",
        "MA0046:The second parameter must be of type System.EventArgs or a derived type",
        Justification = "Position is the event payload.")]
    event EventHandler<TimeSpan>? PositionChanged;

    bool IsPlaying { get; }
    bool IsPaused { get; }
    float Volume { get; set; }
    TimeSpan Position { get; }
    TimeSpan Duration { get; }

    bool Play(string filePath, TimeSpan? knownDuration = null);
    void Pause();
    void Resume();
    void Stop();
    void Seek(TimeSpan position);
}
