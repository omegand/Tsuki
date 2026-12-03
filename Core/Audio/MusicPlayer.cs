using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using SoundFlow.Abstracts.Devices;
using SoundFlow.Backends.MiniAudio;
using SoundFlow.Backends.MiniAudio.Enums;
using SoundFlow.Codecs.FFMpeg;
using SoundFlow.Components;
using SoundFlow.Enums;
using SoundFlow.Metadata.Models;
using SoundFlow.Providers;
using SoundFlow.Structs;

namespace Tsuki.Core.Audio;

[SuppressMessage(
    "Reliability",
    "CA2213:Disposable fields should be disposed",
    Justification = "Dispose calls Stop, which unsubscribes and disposes the active SoundPlayer.")]
internal sealed class MusicPlayer : IAudioPlayerService
{
    private readonly MiniAudioEngine _engine;
    private AudioPlaybackDevice? _device;
    private SoundPlayer? _player;
    private bool _playbackEnded;

    public event EventHandler? EndReached;

    public bool IsPlaying => _player?.State == PlaybackState.Playing;
    public bool IsPaused => _player?.State == PlaybackState.Paused;
    public float Volume
    {
        get;
        set
        {
            field = value;
            _player?.Volume = value;
        }
    } = 1f;
    public TimeSpan Position => TimeSpan.FromSeconds(_player?.Time ?? 0f);
    public TimeSpan Duration { get; private set; }

    public MusicPlayer()
        : this(backendPriority: null)
    {
    }

    internal MusicPlayer(IEnumerable<MiniAudioBackend>? backendPriority)
    {
        _engine = new MiniAudioEngine(backendPriority);
        _engine.RegisterCodecFactory(new FFmpegCodecFactory());
    }

    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "SoundPlayerBase.Dispose owns and disposes the provider (and its underlying stream); this method disposes it if ownership transfer fails.")]
    public bool Play(string filePath)
    {
        Stop();
        _playbackEnded = false;

        var provider = OpenDataProvider(filePath);
        var providerTransferred = false;
        try
        {
            var playbackFormat = GetPlaybackFormat(provider);
            var device = EnsurePlaybackDevice(playbackFormat);
            var player = new SoundPlayer(_engine, playbackFormat, provider);
            providerTransferred = true;
            try
            {
                player.Volume = Volume;
                if (Duration <= TimeSpan.Zero)
                {
                    Duration = TimeSpan.FromSeconds(player.Duration);
                }

                StartPlayer(player, device);
            }
            catch
            {
                player.PlaybackEnded -= HandlePlaybackEnded;
                player.Dispose();
                throw;
            }

            return true;
        }
        finally
        {
            if (!providerTransferred)
            {
                provider.Dispose();
            }
        }
    }

    [SuppressMessage(
        "Reliability",
        "CA2000:Dispose objects before losing scope",
        Justification = "ChunkedDataProvider.Dispose owns and disposes the stream; this method disposes the stream if provider construction fails.")]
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
            return new ChunkedDataProvider(
                engine: _engine,
                stream: stream,
                options: new ReadOptions
                {
                    ReadTags = false,
                    ReadAlbumArt = false,
                    DurationAccuracy = DurationAccuracy.AccurateScan,
                },
                chunkSize: 44100);
        }
        catch
        {
            stream.Dispose();
            throw;
        }
    }

    private AudioFormat GetPlaybackFormat(ChunkedDataProvider provider)
    {
        var playbackFormat = AudioFormat.DvdHq;
        var formatInfo = provider.FormatInfo;
        playbackFormat.SampleRate = provider.SampleRate > 0 ? provider.SampleRate : playbackFormat.SampleRate;
        playbackFormat.Channels = formatInfo?.ChannelCount is > 0
            ? formatInfo.ChannelCount
            : playbackFormat.Channels;
        playbackFormat.Layout = AudioFormat.GetLayoutFromChannels(playbackFormat.Channels);
        Duration = formatInfo?.Duration ?? TimeSpan.Zero;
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
            {
                device.Stop();
            }

            if (componentAdded)
            {
                device.MasterMixer.RemoveComponent(player);
            }

            player.PlaybackEnded -= HandlePlaybackEnded;
            _player = null;
            throw;
        }
    }

    public void Pause()
    {
        _player?.Pause();
    }

    public void Resume()
    {
        _player?.Play();
    }

    public void Seek(TimeSpan position)
    {
        if (_player is not null)
        {
            _ = _player.Seek(time: position, seekOrigin: System.IO.SeekOrigin.Begin);
        }
    }

    public void Stop()
    {
        _playbackEnded = false;

        if (_device?.IsRunning == true)
        {
            _device.Stop();
        }

        if (_player is not { } player)
        {
            return;
        }

        player.PlaybackEnded -= HandlePlaybackEnded;
        _device?.MasterMixer.RemoveComponent(player);
        player.Dispose();
        _player = null;
    }

    private void HandlePlaybackEnded(object? sender, EventArgs e)
    {
        if (_playbackEnded)
        {
            return;
        }

        _playbackEnded = true;
        EndReached?.Invoke(this, e);
    }

    public void Dispose()
    {
        Stop();
        _device?.Dispose();
        _engine.Dispose();
    }
}