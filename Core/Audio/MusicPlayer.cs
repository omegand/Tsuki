using System;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Threading;

using SoundFlow.Abstracts.Devices;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Codecs.FFMpeg;
using SoundFlow.Components;
using SoundFlow.Enums;
using SoundFlow.Metadata.Models;
using SoundFlow.Providers;
using SoundFlow.Structs;

namespace Tsuki.Core.Audio;

internal sealed class MusicPlayer : IAudioPlayerService
{
    private readonly MiniAudioEngine _engine;
    private readonly ITrackDurationResolver _durationResolver;
    private readonly Timer _positionTimer;
    private readonly object _stateLock = new();
    private readonly Lock _timerLock = new();
    private AudioPlaybackDevice? _device;
    private SoundPlayer? _player;
    private ChunkedDataProvider? _provider;
    private FileStream? _stream;
    private int _disposed;
    private bool _playbackEnded;

    public event EventHandler? EndReached;
    public event EventHandler<TimeSpan>? PositionChanged;

    public bool IsPlaying => _player?.State == PlaybackState.Playing;
    public bool IsPaused => _player?.State == PlaybackState.Paused;
    public float Volume
    {
        get;
        set
        {
            field = value;
            if (_player is { } player)
                player.Volume = value * GetPanGainCompensation(player.Format.Channels);
        }
    } = 1f;
    public TimeSpan Position => TimeSpan.FromSeconds(_player?.Time ?? 0f);
    public TimeSpan Duration { get; private set; }

    public MusicPlayer(ITrackDurationResolver? durationResolver = null)
    {
        _durationResolver = durationResolver ?? new TrackDurationResolver();
        _engine = new MiniAudioEngine();
        _engine.RegisterCodecFactory(new FFmpegCodecFactory());
        _positionTimer = new Timer(
            callback: UpdatePosition,
            state: null,
            dueTime: Timeout.InfiniteTimeSpan,
            period: Timeout.InfiniteTimeSpan);
    }

    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "StartPlayer takes ownership on success; the nested catch disposes the player if startup fails.")]
    public bool Play(string filePath, TimeSpan? knownDuration = null)
    {
        lock (_stateLock)
        {
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            StopCore();
            _playbackEnded = false;
            try
            {
                var provider = OpenDataProvider(filePath);
                var playbackFormat = GetPlaybackFormat(provider, filePath, knownDuration);
                var device = EnsurePlaybackDevice(playbackFormat);
                var player = new SoundPlayer(_engine, playbackFormat, provider);
                try
                {
                    player.Volume = Volume * GetPanGainCompensation(player.Format.Channels);
                    if (Duration <= TimeSpan.Zero && double.IsFinite(player.Duration) && player.Duration > 0)
                    {
                        var playerDuration = TimeSpan.FromSeconds(player.Duration);
                        Duration = TrackDurationValidator.IsPlausible(filePath, playerDuration)
                            ? playerDuration
                            : TimeSpan.Zero;
                    }

                    StartPlayer(player, device);
                }
                catch
                {
                    player.PlaybackEnded -= HandlePlaybackEnded;
                    player.Dispose();
                    _player = null;
                    throw;
                }

                StartPositionUpdates();
            }
            catch
            {
                DisposePlaybackResources();
                throw;
            }
        }

        PositionChanged?.Invoke(this, TimeSpan.Zero);
        return true;
    }

    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "ChunkedDataProvider owns the stream; the stream is disposed if provider construction fails.")]
    private ChunkedDataProvider OpenDataProvider(string filePath)
    {
        var stream = new FileStream(
            filePath,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 4096,
            FileOptions.RandomAccess);
        try
        {
            var provider = new ChunkedDataProvider(
                engine: _engine,
                stream: stream,
                options: new ReadOptions
                {
                    ReadTags = false,
                    DurationAccuracy = DurationAccuracy.AccurateScan,
                },
                chunkSize: 44100);
            _stream = stream;
            _provider = provider;
            return provider;
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    private AudioFormat GetPlaybackFormat(ChunkedDataProvider provider, string filePath, TimeSpan? knownDuration)
    {
        var playbackFormat = AudioFormat.DvdHq;
        var formatInfo = provider.FormatInfo;
        playbackFormat.SampleRate = provider.SampleRate > 0 ? provider.SampleRate : playbackFormat.SampleRate;
        playbackFormat.Channels = formatInfo?.ChannelCount is > 0
            ? formatInfo.ChannelCount
            : playbackFormat.Channels;
        playbackFormat.Layout = AudioFormat.GetLayoutFromChannels(playbackFormat.Channels);
        var duration = formatInfo?.Duration ?? TimeSpan.Zero;
        if (!TrackDurationValidator.IsPlausible(filePath, duration)
            && knownDuration is { } cachedDuration
            && TrackDurationValidator.IsPlausible(filePath, cachedDuration))
        {
            duration = cachedDuration;
            formatInfo?.Duration = duration;
        }
        if (!TrackDurationValidator.IsPlausible(filePath, duration))
        {
            Monitor.Exit(_stateLock);
            try
            {
                duration = _durationResolver.ResolveAsync(filePath, CancellationToken.None).GetAwaiter().GetResult() ?? TimeSpan.Zero;
            }
            finally { Monitor.Enter(_stateLock); }
            ObjectDisposedException.ThrowIf(Volatile.Read(ref _disposed) != 0, this);
            if (formatInfo is not null && TrackDurationValidator.IsPlausible(filePath, duration))
                formatInfo.Duration = duration;
        }

        Duration = TrackDurationValidator.IsPlausible(filePath, duration) ? duration : TimeSpan.Zero;
        return playbackFormat;
    }

    private AudioPlaybackDevice EnsurePlaybackDevice(AudioFormat playbackFormat)
    {
        if (_device is not null && _device.Format != playbackFormat)
        {
            _device.Dispose();
            _device = null;
        }

        _device ??= _engine.InitializePlaybackDevice(deviceInfo: null, format: playbackFormat);
        _device.MasterMixer.Volume = GetPanGainCompensation(playbackFormat.Channels);
        return _device;
    }

    private void StartPlayer(SoundPlayer player, AudioPlaybackDevice device)
    {
        player.PlaybackEnded += HandlePlaybackEnded;
        var componentAdded = false;
        try
        {
            device.MasterMixer.AddComponent(player);
            componentAdded = true;
            _player = player;
            device.Start();
            player.Play();
        }
        catch
        {
            if (device.IsRunning)
                device.Stop();

            if (componentAdded)
                device.MasterMixer.RemoveComponent(player);

            player.PlaybackEnded -= HandlePlaybackEnded;
            _player = null;
            throw;
        }
    }

    public void Pause()
    {
        lock (_stateLock)
        {
            if (Volatile.Read(ref _disposed) != 0)
                return;

            _player?.Pause();
            StopPositionUpdates();
        }
    }

    public void Resume()
    {
        lock (_stateLock)
        {
            if (Volatile.Read(ref _disposed) != 0)
                return;

            _player?.Play();
            StartPositionUpdates();
        }

        PositionChanged?.Invoke(this, Position);
    }

    public void Seek(TimeSpan position)
    {
        lock (_stateLock)
        {
            if (Volatile.Read(ref _disposed) != 0 || _player is null)
                return;

            _ = _player.Seek(time: position, seekOrigin: SeekOrigin.Begin);
        }

        PositionChanged?.Invoke(this, position);
    }

    public void Stop()
    {
        lock (_stateLock)
        {
            if (Volatile.Read(ref _disposed) != 0)
                return;

            StopCore();
        }
    }

    private void StopCore()
    {
        StopPositionUpdates();
        _playbackEnded = false;

        if (_device?.IsRunning == true)
            _device.Stop();

        DisposePlaybackResources();
    }

    private void DisposePlaybackResources()
    {
        if (_player is { } player)
        {
            player.PlaybackEnded -= HandlePlaybackEnded;
            _device?.MasterMixer.RemoveComponent(player);
            player.Dispose();
            _player = null;
        }

        _provider?.Dispose();
        _provider = null;
        _stream?.Dispose();
        _stream = null;
    }

    private void HandlePlaybackEnded(object? sender, EventArgs e)
    {
        if (Volatile.Read(ref _disposed) != 0 || _playbackEnded)
            return;

        _playbackEnded = true;
        StopPositionUpdates();
        EndReached?.Invoke(this, e);
    }

    private void StartPositionUpdates()
    {
        if (Volatile.Read(ref _disposed) != 0 || !IsPlaying || _playbackEnded)
            return;

        lock (_timerLock)
        {
            if (Volatile.Read(ref _disposed) != 0)
                return;

            _ = _positionTimer.Change(
                TimeSpan.FromMilliseconds(250),
                TimeSpan.FromMilliseconds(250));
        }
    }

    private void StopPositionUpdates()
    {
        lock (_timerLock)
        {
            if (Volatile.Read(ref _disposed) != 0)
                return;

            _ = _positionTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }

    private void UpdatePosition(object? state)
    {
        if (Volatile.Read(ref _disposed) != 0 || !IsPlaying || _playbackEnded)
            return;

        PositionChanged?.Invoke(this, Position);
    }
    private static float GetPanGainCompensation(int channels)
    {
        return channels == 1 ? 1f : MathF.Sqrt(2f);
    }

    public void Dispose()
    {
        lock (_stateLock)
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;

            StopCore();

            lock (_timerLock)
                _positionTimer.Dispose();

            _device?.Dispose();
            _device = null;
            _engine.Dispose();
        }
    }
}
