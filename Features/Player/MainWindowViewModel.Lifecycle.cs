using System;
using System.Threading;
using System.Threading.Tasks;


using Tsuki.Core.Settings;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindowViewModel
{
    public void Dispose()
    {
        if (!TryBeginDispose())
        {
            return;
        }

        if (_playbackSemaphore.Wait(0, CancellationToken.None))
        {
            try
            {
                _musicPlayer.Dispose();
            }
            finally
            {
                _ = _playbackSemaphore.Release();
            }
        }
        else
        {
            _ = DisposeMusicPlayerAsync();
        }

        GC.SuppressFinalize(this);
    }

    public async ValueTask ShutdownAsync()
    {
        if (!TryBeginDispose())
        {
            return;
        }

        await DisposeMusicPlayerAsync().ConfigureAwait(false);
    }

    public async Task CloseAsync(WindowSettings settings)
    {
        await SaveWindowAndVolumeAsync(settings).ConfigureAwait(true);
        await ShutdownAsync().ConfigureAwait(true);
    }

    private bool TryBeginDispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
        {
            return false;
        }

        _ = Interlocked.Increment(ref _playRequestVersion);
        _searchDebouncer.Dispose();
        CancelDurationResolution();
        CancelPendingSeek();
        _seekDebouncer.Dispose();
        _globalHotkeyService.KeyPressed -= GlobalHotkeyService_KeyPressed;
        _globalHotkeyService.Stop();
        _globalHotkeyService.Dispose();
        _musicPlayer.EndReached -= MusicPlayer_EndReached;
        _musicPlayer.PositionChanged -= MusicPlayer_PositionChanged;
        return true;
    }

    private void CancelDurationResolution()
    {
        var source = Interlocked.Exchange(ref _durationResolutionCts, null);
        if (source is null) return;
        source.Cancel();
        source.Dispose();
    }

    private async Task DisposeMusicPlayerAsync()
    {
        await _playbackSemaphore.WaitAsync(CancellationToken.None).ConfigureAwait(false);
        try
        {
            _musicPlayer.Dispose();
        }
        finally
        {
            _ = _playbackSemaphore.Release();
        }
    }
}
