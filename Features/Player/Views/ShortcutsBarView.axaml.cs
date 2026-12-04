using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Input;

namespace Tsuki.Features.Player.Views;

[SuppressMessage(
    "Maintainability",
    "MA0182",
    Justification = "Instantiated by compiled Avalonia XAML.")]
internal sealed partial class ShortcutsBarView : UserControl
{
    private MainWindowViewModel ViewModel =>
        DataContext as MainWindowViewModel
        ?? throw new InvalidOperationException("ShortcutsBarView requires a MainWindowViewModel DataContext.");

    public ShortcutsBarView()
    {
        InitializeComponent();
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Async UI event handlers must not crash the process.")]
    private async void ShortcutTextBox_KeyDown(object? sender, KeyEventArgs e)
    {
        try
        {
            if (sender is not TextBox textBox ||
                e.Key is Key.LeftAlt or Key.RightAlt or Key.LeftCtrl or Key.RightCtrl
                    or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
            {
                return;
            }

            var shortcut = PlayerShortcut.Format(e.Key, e.KeyModifiers);
            var target = ReferenceEquals(textBox, PreviousShortcutTextBox)
                ? ShortcutTarget.Previous
                : ReferenceEquals(textBox, PlayPauseShortcutTextBox)
                    ? ShortcutTarget.PlayPause
                    : ShortcutTarget.Next;
            await ViewModel.SaveShortcutAsync(target, shortcut).ConfigureAwait(true);
            e.Handled = true;
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"Failed to save the shortcut: {exception}");
        }
    }
}
