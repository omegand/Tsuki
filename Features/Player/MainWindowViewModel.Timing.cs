using System;
using System.Globalization;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindowViewModel
{
    partial void OnPositionSecondsChanged(double value)
    {
        if (_isUpdatingPosition || _durationSeconds <= 0)
        {
            return;
        }

        var position = TimeSpan.FromSeconds(Math.Clamp(value, 0, _durationSeconds));
        _musicPlayer.Seek(position: position);
        PositionText = FormatTime(position);
    }

    partial void OnDurationSecondsChanged(double value)
    {
        IsSeekEnabled = value > 0;
    }

    private void UpdatePosition(object? state)
    {
        _mainThreadDispatcher.Post(() =>
        {
            var duration = _musicPlayer.Duration;
            var position = _musicPlayer.Position;
            _isUpdatingPosition = true;
            DurationSeconds = duration.TotalSeconds;
            DurationText = FormatTime(duration);
            PositionSeconds = position.TotalSeconds;
            PositionText = FormatTime(position);
            _isUpdatingPosition = false;
        });
    }

    private void ResetPosition()
    {
        _isUpdatingPosition = true;
        PositionSeconds = 0;
        PositionText = "0:00";
        DurationSeconds = 0;
        DurationText = "0:00";
        _isUpdatingPosition = false;
    }

    private static string FormatTime(TimeSpan time)
    {
        var safeTime = time < TimeSpan.Zero ? TimeSpan.Zero : time;
        return safeTime.TotalHours >= 1
            ? string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}:{2:00}", (int)safeTime.TotalHours, safeTime.Minutes, safeTime.Seconds)
            : string.Format(CultureInfo.InvariantCulture, "{0}:{1:00}", (int)safeTime.TotalMinutes, safeTime.Seconds);
    }
}