using System;
using System.Buffers;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using SoundFlow.Codecs.FFMpeg;
using SoundFlow.Metadata;
using SoundFlow.Metadata.Models;
using SoundFlow.Structs;


namespace Tsuki.Core.Audio;

internal sealed class TrackDurationResolver : ITrackDurationResolver
{
    public Task<TimeSpan?> ResolveAsync(string filePath, CancellationToken cancellationToken) =>
        Task.Run(() => Resolve(filePath, cancellationToken), cancellationToken);

    private static TimeSpan? Resolve(string filePath, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        try
        {
            var metadata = SoundMetadataReader.Read(filePath, new ReadOptions
            {
                ReadTags = false,
                DurationAccuracy = DurationAccuracy.AccurateScan,
            });
            if (metadata.IsSuccess && metadata.Value?.Duration is { } duration && TrackDurationValidator.IsPlausible(filePath, duration))
            {
                return duration;
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Metadata probing can fail while decoder probing still succeeds.
        }

        FileStream? stream = null;
        SoundFlow.Interfaces.ISoundDecoder? decoder = null;
        float[]? buffer = null;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            stream = File.OpenRead(filePath);
            decoder = new FFmpegCodecFactory().TryCreateDecoder(stream, out _, AudioFormat.DvdHq);
            if (decoder is null) return null;
            if (decoder.Length > 0 && decoder.SampleRate > 0)
            {
                var known = TimeSpan.FromSeconds(decoder.Length / (double)decoder.SampleRate);
                if (TrackDurationValidator.IsPlausible(filePath, known)) return known;
            }

            if (decoder.SampleRate <= 0) return null;
            buffer = ArrayPool<float>.Shared.Rent(16384);
            long decodedSamples = 0;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var count = decoder.Decode(buffer.AsSpan(0, 16384));
                if (count <= 0) break;
                decodedSamples += count;
            }
            var frames = decodedSamples / Math.Max(decoder.Channels, 1);
            var duration = TimeSpan.FromSeconds(frames / (double)decoder.SampleRate);
            return duration > TimeSpan.Zero ? duration : null;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            return null;
        }
        finally
        {
            if (buffer is not null) ArrayPool<float>.Shared.Return(buffer);
            decoder?.Dispose();
            stream?.Dispose();
        }
    }
}
