using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Tsuki.Core.Settings;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;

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
                if (settings.Width >= 420)
                {
                    Width = settings.Width;
                }

                if (settings.Height >= 320)
                {
                    Height = settings.Height;
                }

                Position = new Avalonia.PixelPoint((int)settings.X, (int)settings.Y);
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

        var focusManager = TopLevel.GetTopLevel(this)?.FocusManager;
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
    protected override async void OnClosed(EventArgs e)
    {
        try
        {
            base.OnClosed(e);
            await _viewModel.CloseAsync(
                new WindowSettings(Width, Height, Position.X, Position.Y)).ConfigureAwait(true);
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"Failed to close the main window cleanly: {exception}");
        }
    }
}
