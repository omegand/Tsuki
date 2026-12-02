# UI quirks

## Fluent2 sliders

Fluent2 12.2.1 adds 14px above and below the track, making hover bounds taller than click bounds.

Set local `SliderPreContentMargin` and `SliderPostContentMargin` to `0`. Match `SliderHorizontalHeight`, Slider `MinHeight`, Track, and RepeatButton heights.

Current hitboxes: seek 30px; volume 38px. See [MainWindow.axaml](./Features/Player/MainWindow.axaml) and [Sliders.axaml](./Common/Styles/Components/Sliders.axaml).

RepeatButton ignores `BorderBrush` and `BorderThickness`; debug outlines require a template overlay.

# Audio quirks

## SoundFlow data providers (`AssetDataProvider` / `StreamDataProvider` / `ChunkedDataProvider`)

`AssetDataProvider` decodes the entire track into an in-memory `float[]` on the LOH, which balloons process memory when skipping tracks.

`StreamDataProvider(AudioEngine, Stream, ReadOptions?)` derives the decoder `SampleFormat` from `FormatInfo.BitsPerSample` (e.g., `S16` for 16-bit `.wav` / `.flac` / ALAC `.m4a`), while `FFmpegDecoder.Decode(Span<float>)` writes raw PCM without converting `S16` to `F32`, causing crackling/`NaN` output and unbuffered audio-thread reads.

Use `ChunkedDataProvider` (e.g., `chunkSize: 44100`), which forces `SampleFormat.F32` and buffers chunks in `ArrayPool<float>`. See [MusicPlayer.cs](./Core/Audio/MusicPlayer.cs).
