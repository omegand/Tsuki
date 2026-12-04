# UI quirks

## Fluent2 sliders

Fluent2 12.2.1 adds 14px above and below the track, making hover bounds taller than click bounds.

Set local `SliderPreContentMargin` and `SliderPostContentMargin` to `0`. Match `SliderHorizontalHeight`, Slider `MinHeight`, Track, and RepeatButton heights.

Current hitboxes: seek 30px; volume 38px. See [PlayerDockView.axaml](./Features/Player/Views/PlayerDockView.axaml) and [Sliders.axaml](./Common/Styles/Components/Sliders.axaml).

RepeatButton ignores `BorderBrush` and `BorderThickness`; debug outlines require a template overlay.

# Global hotkey quirks

Windows global hotkeys use a `WH_KEYBOARD_LL` low-level hook because the shortcut editor accepts arbitrary Avalonia key combinations, including bare keys and keys that `RegisterHotKey` cannot represent. `RegisterHotKey` also requires an HWND/message-pump target, while the hook works without a window.

The hook callback does no blocking work: it maps the virtual key, reads the current modifier state, and raises `KeyPressed`. `MainWindowViewModel` drops keys that do not match a configured shortcut and posts only matches to the UI dispatcher. Keep it that way; Windows can silently unhook a low-level hook if its callback stalls for roughly 300 ms.

Non-Windows builds use `NoOpGlobalHotkeyService` so startup does not try to P/Invoke `user32.dll`.

# Audio quirks

## SoundFlow data providers (`AssetDataProvider` / `StreamDataProvider` / `ChunkedDataProvider`)

`AssetDataProvider` decodes the entire track into an in-memory `float[]` on the LOH, which balloons process memory when skipping tracks.

`StreamDataProvider(AudioEngine, Stream, ReadOptions?)` derives the decoder `SampleFormat` from `FormatInfo.BitsPerSample` (e.g., `S16` for 16-bit `.wav` / `.flac` / ALAC `.m4a`), while `FFmpegDecoder.Decode(Span<float>)` writes raw PCM without converting `S16` to `F32`, causing crackling/`NaN` output and unbuffered audio-thread reads.

Use `ChunkedDataProvider` (e.g., `chunkSize: 44100`), which forces `SampleFormat.F32` and buffers chunks in `ArrayPool<float>`. See [MusicPlayer.cs](./Core/Audio/MusicPlayer.cs).
