using Avalonia.Controls;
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
    }
}
