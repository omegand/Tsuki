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
        PositionText = FormatTime(position);
        if (_isUserSeeking)
        {
            return;
        }

        _isSeekPending = true;
        _seekDebouncer.Schedule(() =>
        {
            _isSeekPending = false;
            if (!_isUserSeeking)
            {
                _musicPlayer.Seek(position: TimeSpan.FromSeconds(Math.Clamp(PositionSeconds, 0, _durationSeconds)));
            }
        });
    }

    public void BeginSeek()
    {
        _seekDebouncer.Dispose();
        _isSeekPending = false;
        _isUserSeeking = true;
    }

    public void CommitSeek()
    {
        if (!_isUserSeeking)
        {
            return;
        }

        _isUserSeeking = false;
        _isSeekPending = false;
        _seekDebouncer.Dispose();
        if (DurationSeconds > 0)
        {
            _musicPlayer.Seek(TimeSpan.FromSeconds(Math.Clamp(PositionSeconds, 0, DurationSeconds)));
        }
    }

    private void CancelPendingSeek()
    {
        _seekDebouncer.Dispose();
        _isSeekPending = false;
        _isUserSeeking = false;
    }

    partial void OnDurationSecondsChanged(double value)
    {
        IsSeekEnabled = value > 0;
    }

    private void MusicPlayer_PositionChanged(object? sender, TimeSpan position)
    {
        _mainThreadDispatcher.Post(() =>
        {
            if (_isUserSeeking || _isSeekPending)
            {
                return;
            }

            var duration = _musicPlayer.Duration;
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
