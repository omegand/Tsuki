using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.VisualTree;
using System;
using System.ComponentModel;

using Tsuki.Common.Threading;
using Tsuki.Core.Audio;
using Tsuki.Core.Library;
using Tsuki.Core.Settings;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;
    private readonly ISettingsStore _settingsStore;

    internal MainWindow()
        : this(new MainWindowViewModel(
            new MusicLibrary(),
            new MusicPlayer(),
            new AvaloniaMainThreadDispatcher()), new SqliteSettingsStore())
    {
    }

    internal MainWindow(MainWindowViewModel viewModel, ISettingsStore settingsStore)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _settingsStore = settingsStore;
        DataContext = viewModel;
        _viewModel.PropertyChanged += ViewModel_PropertyChanged;
    }

    private async void ViewModel_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (string.Equals(
                e.PropertyName,
                nameof(MainWindowViewModel.SelectedTrack),
                comparisonType: StringComparison.Ordinal) &&
            _viewModel.SelectedTrack is { } track)
        {
            await SaveTrackAsync(track).ConfigureAwait(true);
        }
        else if (string.Equals(
                     e.PropertyName,
                     nameof(MainWindowViewModel.IsMuted),
                     comparisonType: StringComparison.Ordinal))
        {
            await SaveIsMutedAsync(_viewModel.IsMuted).ConfigureAwait(true);
        }
    }

    private void TrackList_DoubleTapped(object? sender, TappedEventArgs e)
    {
        if (e.Source is Control source &&
            source.FindAncestorOfType<ListBoxItem>()?.DataContext is MusicTrack track)
        {
            _viewModel.ToggleTrackCommand.Execute(track);
        }
    }

    protected override async void OnOpened(EventArgs e)
    {
        base.OnOpened(e);
        await LoadSettingsAsync().ConfigureAwait(true);
        RegisterGlobalShortcutHook();
    }

    private async void ChooseFolder_Click(object? sender, RoutedEventArgs e)
    {
        var folders = await StorageProvider.OpenFolderPickerAsync(options: new FolderPickerOpenOptions
        {
            AllowMultiple = false,
            Title = "Choose music folder",
        }).ConfigureAwait(true);

        if (folders.Count == 0)
        {
            return;
        }

        await ChooseFolderAsync(folders[0].Path.LocalPath).ConfigureAwait(true);
    }

    private async void ShortcutTextBox_KeyDown(object? sender, KeyEventArgs e)
    {
        if (sender is not TextBox textBox ||
            e.Key is Key.LeftAlt or Key.RightAlt or Key.LeftCtrl or Key.RightCtrl
                or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            return;
        }

        var shortcut = FormatShortcut(e.Key, e.KeyModifiers);
        textBox.Text = shortcut;
        await SaveShortcutAsync(textBox, shortcut).ConfigureAwait(true);
        e.Handled = true;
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
        if (e.Source is TextBox)
        {
            return;
        }

        if (MatchesShortcut(e.Key, e.KeyModifiers, _viewModel.PreviousShortcut))
        {
            _viewModel.PreviousCommand.Execute(parameter: null);
            e.Handled = true;
        }
        else if (MatchesShortcut(e.Key, e.KeyModifiers, _viewModel.PlayPauseShortcut))
        {
            _viewModel.TogglePlayCommand.Execute(parameter: null);
            e.Handled = true;
        }
        else if (MatchesShortcut(e.Key, e.KeyModifiers, _viewModel.NextShortcut))
        {
            _viewModel.NextCommand.Execute(parameter: null);
            e.Handled = true;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        UnregisterGlobalShortcutHook();
        _viewModel.PropertyChanged -= ViewModel_PropertyChanged;
        _ = SaveWindowAndVolumeAsync();
        _viewModel.Dispose();
        base.OnClosed(e);
    }
}
