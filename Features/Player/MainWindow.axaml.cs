using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

using Tsuki.Core.Settings;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private WindowSettings? _lastNormalBounds;
    private bool _isClosingFinalized;
    private bool _isClosingInProgress;

    internal MainWindow(MainWindowViewModel viewModel, WindowSettings? startupPlacement)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
        PositionChanged += Window_PositionChanged;
        ApplyStartupPlacement(startupPlacement);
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
        CaptureNormalBounds();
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
            is not { } position)
        {
            return;
        }

        WindowStartupLocation = WindowStartupLocation.Manual;
        Position = position;
    }

    private void CaptureNormalBounds()
    {
        var bounds = WindowPlacement.ResolveBoundsToPersist(
            WindowState,
            ClientSize,
            new Size(Width, Height),
            Position);
        if (bounds is not null)
            _lastNormalBounds = bounds;
    }

    private void Window_PositionChanged(object? sender, PixelPointEventArgs e) => CaptureNormalBounds();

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
            CaptureNormalBounds();
            await _viewModel.CloseAsync(_lastNormalBounds).ConfigureAwait(true);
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
