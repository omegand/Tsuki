using System;
using System.Threading.Tasks;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindowViewModel
{
    private void RefreshVisibleTracks()
    {
        VisibleTracks.Clear();

        foreach (var track in Tracks)
        {
            if (track.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase))
            {
                VisibleTracks.Add(track);
            }
        }
    }

    private async Task MoveTrackAsync(int offset)
    {
        if (VisibleTracks.Count == 0)
        {
            return;
        }

        var visibleIndex = _currentTrackIndex >= 0 && _currentTrackIndex < Tracks.Count
            ? VisibleTracks.IndexOf(Tracks[_currentTrackIndex])
            : -1;

        var nextVisibleIndex = visibleIndex < 0
            ? (offset < 0 ? VisibleTracks.Count - 1 : 0)
            : (visibleIndex + offset + VisibleTracks.Count) % VisibleTracks.Count;

        var nextTrack = VisibleTracks[nextVisibleIndex];
        _currentTrackIndex = Tracks.IndexOf(nextTrack);
        SelectedTrack = nextTrack;
        await StartTrackAsync(_currentTrackIndex).ConfigureAwait(true);
    }
}