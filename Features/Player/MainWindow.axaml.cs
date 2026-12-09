using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;

using Tsuki.Core.Settings;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private WindowSettings? _lastNormalBounds;
    private bool _isOpened;
    private bool _isClosingFinalized;
    private bool _isClosingInProgress;
    private bool _isNormalBoundsCaptureScheduled;

    internal MainWindow(MainWindowViewModel viewModel, WindowSettings? startupPlacement)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        ApplyStartupPlacement(startupPlacement);
        PositionChanged += Window_PositionChanged;
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Async UI lifecycle handlers must not crash the process.")]
    protected override async void OnOpened(EventArgs e)
    {
        try
        {
            base.OnOpened(e);
            _isOpened = true;
            CaptureNormalBounds();
            _viewModel.StartGlobalHotkeys(TryGetPlatformHandle()?.Handle);
            await _viewModel.RestoreStartupLibraryAsync().ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"Failed to initialize the main window: {exception}");
        }
    }

    protected override void OnResized(WindowResizedEventArgs e)
    {
        base.OnResized(e);
        ScheduleNormalBoundsCapture();
    }

    private void ApplyStartupPlacement(WindowSettings? settings)
    {
        if (settings is null)
            return;

        if (WindowPlacement.IsSizeValid(settings.Width, settings.Height, MinWidth, MinHeight))
        {
            Width = settings.Width;
            Height = settings.Height;
        }

        var screens = new List<WindowPlacement.ScreenGeometry>(Screens.All.Count);
        foreach (var screen in Screens.All)
        {
            screens.Add(new WindowPlacement.ScreenGeometry(
                screen.Bounds,
                screen.WorkingArea,
                screen.Scaling));
        }

        var scaling = Screens.Primary?.Scaling ?? RenderScaling;
        if (WindowPlacement.ResolvePosition(settings, new Size(Width, Height), screens, scaling)
            is { } position)
        {
            WindowStartupLocation = WindowStartupLocation.Manual;
            Position = position;
            _lastNormalBounds = new WindowSettings(
                Width,
                Height,
                position.X,
                position.Y,
                IsMaximized: false);
        }

        if (settings.IsMaximized)
            WindowState = WindowState.Maximized;
    }

    private void ScheduleNormalBoundsCapture()
    {
        if (!_isOpened || _isClosingInProgress || _isNormalBoundsCaptureScheduled)
            return;

        _isNormalBoundsCaptureScheduled = true;
        Dispatcher.UIThread.Post(
            () =>
            {
                _isNormalBoundsCaptureScheduled = false;
                CaptureNormalBounds();
            },
            DispatcherPriority.Background);
    }

    private void CaptureNormalBounds()
    {
        if (!_isOpened || _isClosingInProgress)
            return;

        var bounds = WindowPlacement.ResolveBoundsToPersist(
            WindowState,
            ClientSize,
            new Size(Width, Height),
            Position);
        if (bounds is not null)
            _lastNormalBounds = bounds;
    }

    private void Window_PositionChanged(object? sender, PixelPointEventArgs e) =>
        ScheduleNormalBoundsCapture();

    private void Window_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.Source is TextBox ||
            (e.Source is Control sourceControl && sourceControl.FindAncestorOfType<TextBox>() is not null))
        {
            return;
        }

        var focusManager = GetTopLevel(this)?.FocusManager;
        _ = focusManager?.Focus(
            element: null,
            method: NavigationMethod.Unspecified,
            keyModifiers: KeyModifiers.None);
    }

    private void Window_KeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Source is TextBox ||
            (e.Source is Control sourceControl && sourceControl.FindAncestorOfType<TextBox>() is not null))
        {
            return;
        }

        e.Handled = _viewModel.ExecuteShortcut(e.Key, e.KeyModifiers);
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Async UI lifecycle handlers must not crash the process.")]
    protected override async void OnClosing(WindowClosingEventArgs e)
    {
        if (_isClosingFinalized)
        {
            base.OnClosing(e);
            return;
        }

        if (_isClosingInProgress)
        {
            e.Cancel = true;
            return;
        }

        _isClosingInProgress = true;

        base.OnClosing(e);
        e.Cancel = true;

        try
        {
            var settings = WindowPlacement.ResolveSettingsToPersist(
                WindowState,
                ClientSize,
                new Size(Width, Height),
                Position,
                _lastNormalBounds);
            await _viewModel.CloseAsync(settings).ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"Failed to close the main window cleanly: {exception}");
        }
        finally
        {
            _isClosingFinalized = true;
            _isClosingInProgress = false;
            Close();
        }
    }
}
