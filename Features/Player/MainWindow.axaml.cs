using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;

using Tsuki.Core.Settings;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private bool _isClosingFinalized;
    private bool _isClosingInProgress;

    internal MainWindow(MainWindowViewModel viewModel)
    {
        InitializeComponent();
        _viewModel = viewModel;
        DataContext = viewModel;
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
            var settings = await _viewModel.LoadSettingsAsync().ConfigureAwait(true);
            if (settings is not null)
            {
                if (WindowPlacement.IsSizeValid(settings.Width, settings.Height, MinWidth, MinHeight))
                {
                    Width = settings.Width;
                    Height = settings.Height;
                }

                var targetPosition = new PixelPoint((int)settings.X, (int)settings.Y);
                var targetBounds = new PixelRect(
                    targetPosition,
                    PixelSize.FromSize(new Size(Width, Height), RenderScaling));
                IReadOnlyList<PixelRect> workingAreas = [.. Screens.All.Select(screen => screen.WorkingArea)];
                if (WindowPlacement.IntersectsAnyWorkingArea(targetBounds, workingAreas))
                {
                    Position = targetPosition;
                }
            }

            _viewModel.StartGlobalHotkeys(TryGetPlatformHandle()?.Handle);
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"Failed to initialize the main window: {exception}");
        }
    }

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
            await _viewModel.CloseAsync(
                new WindowSettings(Width, Height, Position.X, Position.Y)).ConfigureAwait(true);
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