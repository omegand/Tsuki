using System;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;

namespace Tsuki.Features.Player.Views;

[SuppressMessage(
    "Maintainability",
    "MA0182",
    Justification = "Instantiated by compiled Avalonia XAML.")]
internal sealed partial class LibraryView : UserControl
{
    private MainWindowViewModel ViewModel =>
        DataContext as MainWindowViewModel
        ?? throw new InvalidOperationException("LibraryView requires a MainWindowViewModel DataContext.");

    public LibraryView()
    {
        InitializeComponent();
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Async UI event handlers must not crash the process.")]
    private async void ChooseFolder_Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            var storageProvider = TopLevel.GetTopLevel(this)?.StorageProvider
                ?? throw new InvalidOperationException("LibraryView requires a top-level storage provider.");
            var folders = await storageProvider.OpenFolderPickerAsync(options: new FolderPickerOpenOptions
            {
                AllowMultiple = false,
                Title = "Choose music folder",
            }).ConfigureAwait(true);

            if (folders.Count > 0)
            {
                await ViewModel.ChooseFolderAsync(folders[0].Path.LocalPath).ConfigureAwait(true);
            }
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"Failed to choose a music folder: {exception}");
        }
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "Async UI event handlers must not crash the process.")]
    private async void TrackList_DoubleTapped(object? sender, TappedEventArgs e)
    {
        try
        {
            if (e.Source is Control source &&
                source.FindAncestorOfType<ListBoxItem>()?.DataContext is Tsuki.Core.Library.MusicTrack track)
            {
                await ViewModel.ToggleTrackCommand.ExecuteAsync(track).ConfigureAwait(true);
            }
        }
        catch (Exception exception)
        {
            Debug.WriteLine($"Failed to start the selected track: {exception}");
        }
    }
}
