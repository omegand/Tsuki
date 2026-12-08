# Project Guidelines & AI Agent Instructions

Architectural principles, coding standards, and operational rules for this Avalonia music player. All AI agents and contributors must follow these rules.

## 1. Architecture & Organization

- **Vertical Slice Architecture (VSA):** Group code by feature slice (Views, ViewModels, feature logic) rather than global layer folders. Put genuinely shared code in `Core/` or `Common/`.
- **Slice Isolation:** Do not directly reference another feature's UI or ViewModels. Coordinate across slices via shared services (such as `IAudioPlayerService`) or decoupled messaging (`WeakReferenceMessenger`).
- **Strict MVVM:** Keep Views, XAML, and code-behind free of business logic, state management, and direct audio-engine calls.
- **Dependency Injection:** Inject dependencies via constructors. Avoid static state and unmanaged singletons.
- **Lean & Modular:** Keep memory, startup, and CPU overhead low. Avoid unnecessary NuGet packages. Treat ~300 lines per `.cs` or `.axaml` file as a soft ceiling—split large ViewModels, Views, or classes into focused components or helpers.

*Example layout:*
```text
Features/
  Playback/       # PlaybackView.axaml, PlaybackViewModel.cs, etc.
  Library/        # LibraryView.axaml, LibraryViewModel.cs, etc.
Core/             # Shared audio engine, metadata parsing, domain models
Common/           # Shared styles, custom controls, converters
Sandbox/          # [TBD] Test files, experimental prototypes, and scratchpads

```

## 2. Stack, Avalonia & Audio

* **Modern & AOT-Friendly:** Target current stable .NET and Avalonia versions, avoid deprecated APIs, and write code compatible with Native AOT and trimming.
* **CommunityToolkit.Mvvm:** Use source generators (`[ObservableProperty]`, `[RelayCommand]`) instead of manual `INotifyPropertyChanged` boilerplate.
* **Compiled Bindings:** Use `x:DataType` compiled bindings in XAML and avoid heavy runtime reflection.
* **UI Virtualization & Threading:** Use virtualized panels (`VirtualizingStackPanel` in `ListBox` or `ItemsRepeater`) for large collections. Run file I/O, tag/metadata parsing, image decoding, and indexing off the UI thread (`async`/`await`, `Task.Run`).
* **Resource Disposal:** Dispose bitmaps, audio streams, and unmanaged resources (`IDisposable` / `IAsyncDisposable`) when switching tracks or scrolling artwork.
* **Decoupled Audio:** Hide the audio backend behind `IAudioPlayerService` and push playback state changes (play, pause, seek, track end, volume) via events, observables, or async streams.

## 3. Code Quality, Testing & Tooling

* **C# Style & Code-Behind:** Enable nullable reference types (`<Nullable>enable</Nullable>`), treat warnings as errors where practical, and use modern C# syntax. Keep `.axaml.cs` limited to `InitializeComponent()` and pure view interactions.
* **Regression Tests for New Features:** Every new feature must include backing regression tests covering its core behavior and edge cases so later iterations do not break it.
* **Assembly Inspection:** Use the globally installed `ilspycmd` .NET tool to inspect compiled assemblies when needed.


## 4. Optional Playback API

- The local playback API is opt-in at build time. `EnablePlaybackApi` defaults to `false`; this excludes the API source files and ASP.NET Core/OpenAPI references from default builds.
- Use `npm run run:withapi` to build and launch Tsuki with the API enabled. Standard `run`, `dev`, and `debug` scripts keep it disabled.
- API-enabled builds listen on `http://127.0.0.1:37831` only. OpenAPI is available at `/openapi/v1.json`.
- Routes: `GET /api/player/`, `GET /api/tracks`, `POST /api/player/play`, `POST /api/player/pause`, `POST /api/player/next`, `POST /api/player/previous`, `POST /api/player/seek`, `PUT /api/player/volume`, and `POST /api/tracks/{index}/play`.
- Run API-enabled tests with `dotnet test Tsuki.Tests\Tsuki.Tests.csproj -p:EnablePlaybackApi=true`. Default tests omit API-specific test files.

## 5. Themes and Custom Styles

- `App/App.axaml` loads `Fluent2Theme`, theme resource dictionaries, and global styles in that order.
- Theme colors, metrics, and icons live in `Common/Theme/`. Reusable utilities and components live in `Common/Styles/Utilities/` and `Common/Styles/Components/`.
- Prefer existing resource keys and utility classes such as `rounded-*`, `text-*`, `btn-*`, `track-row`, `cursor-hand`, and `p-1`.
- Use `DynamicResource` for theme values and `Classes` for reusable visual variants. Define states with Avalonia pseudo-classes such as `:pointerover`, `:focus`, `:pressed`, `:selected`, and dynamic `Classes.foo` bindings.
- Add new global dictionaries or style includes to `App/App.axaml`. Keep colors, brushes, spacing, radius, icons, and window chrome out of feature code and code-behind.

## 6. UX & Error Handling

- **No Modal Error Popups:** Never show modal error popups, message boxes, or disruptive dialogs. When an operation fails, gracefully revert any invalid/failed state change and surface a subtle, non-blocking inline status message in the relevant UI surface.