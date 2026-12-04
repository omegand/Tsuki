using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Tsuki.Core.Library;

namespace Tsuki.Features.Player;

internal sealed partial class MainWindowViewModel
{
    private void ScheduleVisibleTracksRefresh()
    {
        if (Volatile.Read(ref _disposed) != 0)
        {
            return;
        }

        _searchDebouncer.Schedule(() =>
        {
            if (Volatile.Read(ref _disposed) == 0)
            {
                RefreshVisibleTracks();
            }
        });
    }

    private void RefreshVisibleTracks()
    {
        if (string.IsNullOrWhiteSpace(SearchText))
        {
            VisibleTracks.ReplaceAll(_tracks);
            return;
        }

        var matches = new List<MusicTrack>();
        foreach (var track in _tracks)
        {
            if (MatchesSearch(track))
            {
                matches.Add(track);
            }
        }

        VisibleTracks.ReplaceAll(matches);
    }

    private bool MatchesSearch(MusicTrack track)
    {
        return track.Name.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
               track.DisplayName.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ||
               track.Artist.Contains(SearchText, StringComparison.OrdinalIgnoreCase);
    }

    private async Task MoveTrackAsync(int offset)
    {
        if (VisibleTracks.Count == 0)
        {
            return;
        }

        var visibleIndex = _currentTrackIndex >= 0 && _currentTrackIndex < _tracks.Count
            ? VisibleTracks.IndexOf(_tracks[_currentTrackIndex])
            : -1;

        var nextVisibleIndex = visibleIndex < 0
            ? (offset < 0 ? VisibleTracks.Count - 1 : 0)
            : (visibleIndex + offset + VisibleTracks.Count) % VisibleTracks.Count;

        var nextTrack = VisibleTracks[nextVisibleIndex];
        _currentTrackIndex = _tracks.IndexOf(nextTrack);
        SelectedTrack = nextTrack;
        await StartTrackAsync(_currentTrackIndex).ConfigureAwait(true);
    }
}
