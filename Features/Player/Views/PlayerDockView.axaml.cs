using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using System.Diagnostics.CodeAnalysis;

namespace Tsuki.Features.Player.Views;

[SuppressMessage(
    "Maintainability",
    "MA0182",
    Justification = "Instantiated by compiled Avalonia XAML.")]
internal sealed partial class PlayerDockView : UserControl
{
    public PlayerDockView()
    {
        InitializeComponent();
        SeekSlider.AddHandler(PointerPressedEvent, SeekSlider_PointerPressed, RoutingStrategies.Tunnel);
        SeekSlider.AddHandler(PointerReleasedEvent, SeekSlider_PointerReleased, RoutingStrategies.Tunnel);
    }

    private void SeekSlider_PointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (DataContext is MainWindowViewModel viewModel)
        {
            viewModel.BeginSeek();
        }
    }

    private void SeekSlider_PointerReleased(object? sender, PointerReleasedEventArgs e)
    {
        (DataContext as MainWindowViewModel)?.CommitSeek();
    }

    private void SeekSlider_PointerCaptureLost(object? sender, PointerCaptureLostEventArgs e)
    {
        (DataContext as MainWindowViewModel)?.CommitSeek();
    }
}
