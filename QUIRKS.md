# UI quirks

## Fluent2 sliders

Fluent2 12.2.1 adds 14px above and below the track, making hover bounds taller than click bounds.

Set local `SliderPreContentMargin` and `SliderPostContentMargin` to `0`. Match `SliderHorizontalHeight`, Slider `MinHeight`, Track, and RepeatButton heights.

Current hitboxes: seek 30px; volume 38px. See [PlayerDockView.axaml](./Features/Player/Views/PlayerDockView.axaml) and [Sliders.axaml](./Common/Styles/Components/Sliders.axaml).

RepeatButton ignores `BorderBrush` and `BorderThickness`; debug outlines require a template overlay.

## Fluent2 buttons

Fluent2 12.2.1's `Button:pointerover` and `Button:pressed` styles set `Background`, `BorderBrush`, and `Foreground` directly on `/template/ ContentPresenter#PART_ContentPresenter`, overriding `TemplateBinding` setters on the `Button` itself.

Custom button state styles (such as `.btn-toggle`) must target `/template/ ContentPresenter#PART_ContentPresenter` for `:pointerover` and `:pressed` states to preserve distinct inactive vs. active hover/pressed visuals. See [Buttons.axaml](./Common/Styles/Components/Buttons.axaml).

## Fluent2 maximize/restore icon

Fluent2 12.2.1's `WindowDrawnDecorations` control theme has a `:maximized` style for the maximize caption button, but it targets `Path#RestoreButtonPath` while the template part is actually `PathIcon#RestoreButtonPath`. The selector never matches, so the button keeps the maximize glyph when the window is maximized.

Override `Data` on `PathIcon#RestoreButtonPath` for both `WindowDrawnDecorations:normal` and `WindowDrawnDecorations:maximized`, using the `IconWindowMaximize` and `IconWindowRestore` resources from [Icons.axaml](./Common/Theme/Icons.axaml). See [WindowChrome.axaml](./Common/Styles/Components/WindowChrome.axaml).

# Global hotkey quirks

Windows global hotkeys use a `WH_KEYBOARD_LL` low-level hook because the shortcut editor accepts arbitrary Avalonia key combinations, including bare keys and keys that `RegisterHotKey` cannot represent. `RegisterHotKey` also requires an HWND/message-pump target, while the hook works without a window.

The hook callback does no blocking work: it maps the virtual key, reads the current modifier state, and raises `KeyPressed`. `MainWindowViewModel` drops keys that do not match a configured shortcut and posts only matches to the UI dispatcher. Keep it that way; Windows can silently unhook a low-level hook if its callback stalls for roughly 300 ms.

Non-Windows builds use `NoOpGlobalHotkeyService` so startup does not try to P/Invoke `user32.dll`.

# Audio quirks

## SoundFlow data providers (`AssetDataProvider` / `StreamDataProvider` / `ChunkedDataProvider`)

`AssetDataProvider` decodes the entire track into an in-memory `float[]` on the LOH, which balloons process memory when skipping tracks.

`StreamDataProvider(AudioEngine, Stream, ReadOptions?)` derives the decoder `SampleFormat` from `FormatInfo.BitsPerSample` (e.g., `S16` for 16-bit `.wav` / `.flac` / ALAC `.m4a`), while `FFmpegDecoder.Decode(Span<float>)` writes raw PCM without converting `S16` to `F32`, causing crackling/`NaN` output and unbuffered audio-thread reads.

Use `ChunkedDataProvider` (e.g., `chunkSize: 44100`), which forces `SampleFormat.F32` and buffers chunks in `ArrayPool<float>`. See [MusicPlayer.cs](./Core/Audio/MusicPlayer.cs).

## WebM duration and seeking

SoundFlow may return no metadata duration for WebM/Opus files, and `FFmpegDecoder.Length` can be negative or wildly too large. `ChunkedDataProvider.Length` is calculated from `FormatInfo.Duration`, and `SoundPlayer.Time` and seeking depend on that length. Correcting only the app's displayed duration does not fix playback position or seeking.

Probe with `FFmpegCodecFactory.TryCreateDecoder` (the format-specific `CreateDecoder` may return `null` for WebM). Treat decoder length as a hint: validate it against file size, then count decoded float samples when it is invalid. Duration from decoded samples is `(sampleCount / channels) / sampleRate`.

Before creating `SoundPlayer`, write the resolved duration back to `ChunkedDataProvider.FormatInfo.Duration`. That updates the provider's sample length so playback time and seeking use the same duration shown by the UI. See [TrackDurationResolver.cs](./Core/Audio/TrackDurationResolver.cs), [TrackDurationValidator.cs](./Core/Audio/TrackDurationValidator.cs), and [MusicPlayer.cs](./Core/Audio/MusicPlayer.cs).

## SoundFlow center-pan attenuation

Every `SoundComponent` applies a constant-power pan law (`MathF.Sqrt(0.5f)`, -3 dB) to stereo and multi-channel audio at default center pan (`0.5f`). Because playback passes through both `SoundPlayer` and `AudioPlaybackDevice.MasterMixer`, uncompensated output sits at `0.5` (-6 dB).

Compensate both stages by `MathF.Sqrt(2f)` when `channels > 1`, and leave mono (`channels == 1`) at `1f` since `SoundComponent` skips pan attenuation for mono. At `Volume == 1f`, this also hits `ApplyStereoVolume`'s unity fast path. See [MusicPlayer.cs](./Core/Audio/MusicPlayer.cs).