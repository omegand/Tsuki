using System.Collections.Concurrent;
using System.Globalization;


using SoundFlow.Backends.MiniAudio;
using SoundFlow.Codecs.FFMpeg;
using SoundFlow.Metadata.Models;
using SoundFlow.Providers;


using Tsuki.Core.Audio;

namespace Tsuki.Tests;

[TestClass]
public sealed class MusicPlayerTests
{
    [TestMethod]
    public void ChunkedDataProvider_Decodes16BitWavAsNormalizedFloats()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"tsuki-sine-test-{Guid.NewGuid():N}.wav");
        try
        {
            WriteSineWav(tempFile, sampleRate: 44100, channels: 2, seconds: 1);

            using var engine = CreateAudioEngineOrInconclusive();
            engine.RegisterCodecFactory(new FFmpegCodecFactory());
            using var stream = File.OpenRead(tempFile);
            using var provider = new ChunkedDataProvider(
                engine,
                stream,
                new ReadOptions
                {
                    ReadTags = false,
                    DurationAccuracy = DurationAccuracy.AccurateScan,
                },
                chunkSize: 44100);

            var buffer = new float[2048];
            var read = provider.ReadBytes(buffer);
            Assert.IsGreaterThan(0, read);

            var maxAbs = 0f;
            for (var i = 0; i < read; i++)
            {
                Assert.IsFalse(float.IsNaN(buffer[i]) || float.IsInfinity(buffer[i]));
                Assert.IsLessThanOrEqualTo(1f, Math.Abs(buffer[i]));
                maxAbs = Math.Max(maxAbs, Math.Abs(buffer[i]));
            }

            Assert.IsGreaterThan(0.4f, maxAbs);
        }
        finally
        {
            if (File.Exists(tempFile))
                File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void Play_StreamsRepeatedTracksWithoutBufferingFullPcmInMemory()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"tsuki-stream-test-{Guid.NewGuid():N}.wav");
        try
        {
            // 60 seconds, 48 kHz, stereo 16-bit PCM (~11 MB on disk, ~22 MB decoded float[] if buffered).
            WriteSilentWav(tempFile, sampleRate: 48000, channels: 2, seconds: 60);

            using var player = CreateMusicPlayerOrInconclusive();
            GC.Collect();
            GC.WaitForPendingFinalizers();
            GC.Collect();
            var baselineBytes = GC.GetTotalMemory(forceFullCollection: false);

            for (var i = 0; i < 20; i++)
            {
                try
                {
                    Assert.IsTrue(player.Play(tempFile));
                }
                catch (Exception ex) when (IsMissingAudioDeviceException(ex))
                {
                    Assert.Inconclusive($"Audio playback device unavailable in test environment: {ex.Message}");
                }
            }

            var afterBytes = GC.GetTotalMemory(forceFullCollection: false);
            var deltaMb = (afterBytes - baselineBytes) / (1024d * 1024d);

            Assert.AreEqual(TimeSpan.FromSeconds(60), player.Duration);
            Assert.IsTrue(player.IsPlaying);
            Assert.IsLessThan(15d, deltaMb, string.Create(CultureInfo.InvariantCulture, $"Expected streaming playback to use < 15 MB managed delta across 20 plays, but used {deltaMb:F2} MB."));

            player.Seek(TimeSpan.FromSeconds(30));
            Assert.IsGreaterThanOrEqualTo(29d, player.Position.TotalSeconds);
        }
        finally
        {
            if (File.Exists(tempFile))
                File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void Play_RapidTrackSwitchesReleasePreviousFileHandles()
    {
        var firstFile = Path.Combine(Path.GetTempPath(), $"tsuki-switch-a-{Guid.NewGuid():N}.wav");
        var secondFile = Path.Combine(Path.GetTempPath(), $"tsuki-switch-b-{Guid.NewGuid():N}.wav");
        try
        {
            WriteSilentWav(firstFile, sampleRate: 44100, channels: 2, seconds: 1);
            WriteSilentWav(secondFile, sampleRate: 44100, channels: 2, seconds: 1);

            using var player = CreateMusicPlayerOrInconclusive();
            try
            {
                Assert.IsTrue(player.Play(firstFile));
                Assert.IsTrue(player.Play(secondFile));
            }
            catch (Exception ex) when (IsMissingAudioDeviceException(ex))
            {
                Assert.Inconclusive($"Audio playback device unavailable in test environment: {ex.Message}");
            }

            using (File.Open(firstFile, FileMode.Open, FileAccess.Read, FileShare.None))
            {
            }

            player.Stop();

            using (File.Open(secondFile, FileMode.Open, FileAccess.Read, FileShare.None))
            {
            }
        }
        finally
        {
            if (File.Exists(firstFile))
                File.Delete(firstFile);

            if (File.Exists(secondFile))
                File.Delete(secondFile);
        }
    }

    [TestMethod]
    public async Task PositionTimer_StopsWhilePausedAndStopped()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"tsuki-timer-test-{Guid.NewGuid():N}.wav");
        try
        {
            WriteSilentWav(tempFile, sampleRate: 44100, channels: 2, seconds: 5);

            using var player = CreateMusicPlayerOrInconclusive();
            try
            {
                Assert.IsTrue(player.Play(tempFile));
            }
            catch (Exception ex) when (IsMissingAudioDeviceException(ex))
            {
                Assert.Inconclusive($"Audio playback device unavailable in test environment: {ex.Message}");
            }

            var positionUpdates = 0;
            player.PositionChanged += (_, _) => Interlocked.Increment(ref positionUpdates);

            await Task.Delay(700).ConfigureAwait(false);
            Assert.IsGreaterThan(0, Volatile.Read(ref positionUpdates));

            player.Pause();
            await Task.Delay(150).ConfigureAwait(false);
            var pausedUpdates = Volatile.Read(ref positionUpdates);
            await Task.Delay(600).ConfigureAwait(false);
            Assert.AreEqual(pausedUpdates, Volatile.Read(ref positionUpdates));

            player.Resume();
            await Task.Delay(700).ConfigureAwait(false);
            Assert.IsGreaterThan(pausedUpdates, Volatile.Read(ref positionUpdates));

            player.Stop();
            await Task.Delay(150).ConfigureAwait(false);
            var stoppedUpdates = Volatile.Read(ref positionUpdates);
            await Task.Delay(600).ConfigureAwait(false);
            Assert.AreEqual(stoppedUpdates, Volatile.Read(ref positionUpdates));
        }
        finally
        {
            if (File.Exists(tempFile))
                File.Delete(tempFile);
        }
    }

    [TestMethod]
    public void TimerMutations_DoNotThrowWhenRacingWithDispose()
    {
        var player = CreateMusicPlayerOrInconclusive();
        var errors = new ConcurrentBag<Exception>();
        using var stopWorkers = new ManualResetEventSlim();
        var workers = Enumerable.Range(0, 4)
            .Select(_ => new Thread(() =>
            {
                while (!stopWorkers.IsSet)
                {
                    try
                    {
                        player.Pause();
                        player.Resume();
                        player.Stop();
                    }
                    catch (ObjectDisposedException exception)
                    {
                        errors.Add(exception);
                    }
                }
            })
            {
                IsBackground = true,
            })
            .ToArray();

        foreach (var worker in workers)
            worker.Start();

        player.Dispose();
        stopWorkers.Set();

        foreach (var worker in workers)
            worker.Join();

        Assert.AreEqual(0, errors.Count);
    }

    private static void WriteSilentWav(string filePath, int sampleRate, int channels, int seconds)
    {
        var bytesPerSecond = sampleRate * channels * 2;
        var dataBytes = bytesPerSecond * seconds;

        using var stream = File.Create(filePath);
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + dataBytes);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)channels);
        writer.Write(sampleRate);
        writer.Write(bytesPerSecond);
        writer.Write((short)(channels * 2));
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(dataBytes);

        var silentSecond = new byte[bytesPerSecond];
        for (var i = 0; i < seconds; i++)
            writer.Write(silentSecond);
    }

    private static void WriteSineWav(string filePath, int sampleRate, int channels, int seconds)
    {
        var totalFrames = sampleRate * seconds;
        var bytesPerSecond = sampleRate * channels * 2;
        var dataBytes = totalFrames * channels * 2;

        using var stream = File.Create(filePath);
        using var writer = new BinaryWriter(stream);
        writer.Write("RIFF"u8);
        writer.Write(36 + dataBytes);
        writer.Write("WAVE"u8);
        writer.Write("fmt "u8);
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)channels);
        writer.Write(sampleRate);
        writer.Write(bytesPerSecond);
        writer.Write((short)(channels * 2));
        writer.Write((short)16);
        writer.Write("data"u8);
        writer.Write(dataBytes);

        for (var frame = 0; frame < totalFrames; frame++)
        {
            var sample = (short)(Math.Sin(2d * Math.PI * 440d * frame / sampleRate) * 16000d);
            for (var ch = 0; ch < channels; ch++)
                writer.Write(sample);
        }
    }

    private static MiniAudioEngine CreateAudioEngineOrInconclusive()
    {
        try
        {
            return new MiniAudioEngine();
        }
        catch (Exception ex) when (IsMissingAudioDeviceException(ex))
        {
            Assert.Inconclusive($"Audio backend unavailable in test environment: {ex.Message}");
            throw;
        }
    }

    private static MusicPlayer CreateMusicPlayerOrInconclusive()
    {
        try
        {
            return new MusicPlayer();
        }
        catch (Exception ex) when (IsMissingAudioDeviceException(ex))
        {
            Assert.Inconclusive($"Audio backend unavailable in test environment: {ex.Message}");
            throw;
        }
    }

    private static bool IsMissingAudioDeviceException(Exception ex)
    {
        return ex switch
        {
            InvalidOperationException => ex.Message.Contains("Unable to init", StringComparison.Ordinal)
                || ex.Message.Contains("Unable to get devices", StringComparison.Ordinal),
            MiniaudioException audioException => audioException.Result is
                SoundFlow.Backends.MiniAudio.Enums.MiniAudioResult.NoDevice
                or SoundFlow.Backends.MiniAudio.Enums.MiniAudioResult.NoBackend
                or SoundFlow.Backends.MiniAudio.Enums.MiniAudioResult.ApiNotFound
                or SoundFlow.Backends.MiniAudio.Enums.MiniAudioResult.Unavailable
                or SoundFlow.Backends.MiniAudio.Enums.MiniAudioResult.DoesNotExist
                or SoundFlow.Backends.MiniAudio.Enums.MiniAudioResult.FailedToInitBackend
                or SoundFlow.Backends.MiniAudio.Enums.MiniAudioResult.FailedToOpenBackendDevice
                or SoundFlow.Backends.MiniAudio.Enums.MiniAudioResult.FailedToStartBackendDevice,
            _ => false,
        };
    }
}
