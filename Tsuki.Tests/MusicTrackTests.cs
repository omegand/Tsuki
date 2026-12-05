using Tsuki.Core.Library;

namespace Tsuki.Tests;

[TestClass]
public sealed class MusicTrackTests
{
    [TestMethod]
    public void Name_ReturnsFileNameOnly()
    {
        var track = new MusicTrack(Path.Combine("library", "song.mp3"));

        Assert.AreEqual("song.mp3", track.Name, StringComparer.Ordinal);
    }

    [TestMethod]
    public void Name_IsCachedForRepeatedReads()
    {
        var track = new MusicTrack(Path.Combine("library", "song.mp3"));

        var firstRead = track.Name;
        var secondRead = track.Name;
        Assert.AreSame(firstRead, secondRead);
    }

    [TestMethod]
    public void DisplayName_RemovesExtensionAndDownloadId()
    {
        var track = new MusicTrack(Path.Combine("library", "Song title [Xly3095mial].opus"));

        Assert.AreEqual("Song title", track.DisplayName, StringComparer.Ordinal);
        Assert.AreEqual("Song title [Xly3095mial].opus", track.Name, StringComparer.Ordinal);
    }

    [TestMethod]
    public void Metadata_ParsesArtistAndTitleFromFilename()
    {
        var track = new MusicTrack(
            Path.Combine("library", "@Cynthoni - Fallen Angel [Xly3095mial].opus"));

        Assert.AreEqual("@Cynthoni", track.Artist, StringComparer.Ordinal);
        Assert.AreEqual("Fallen Angel", track.DisplayName, StringComparer.Ordinal);
    }

    [TestMethod]
    public void IsPlaying_RaisesPropertyChangedWhenValueChanges()
    {
        var track = new MusicTrack("song.mp3");
        var changedProperties = new List<string?>();
        track.PropertyChanged += (_, args) => changedProperties.Add(args.PropertyName);

        track.IsPlaying = true;

        CollectionAssert.AreEqual(new[] { nameof(MusicTrack.IsPlaying) }, changedProperties);
    }

    [TestMethod]
    public void IsPlaying_DoesNotRaisePropertyChangedWhenValueIsUnchanged()
    {
        var track = new MusicTrack("song.mp3");
        var notificationCount = 0;
        track.PropertyChanged += (_, _) => notificationCount++;

        track.IsPlaying = false;

        Assert.AreEqual(0, notificationCount);
    }

    [TestMethod]
    public void Duration_UpdatesDurationTextAndNotification()
    {
        var track = new MusicTrack("song.mp3");
        var changed = new List<string?>();
        track.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        track.Duration = TimeSpan.FromMinutes(3) + TimeSpan.FromSeconds(5);

        Assert.AreEqual("3:05", track.DurationText, StringComparer.Ordinal);
        CollectionAssert.AreEquivalent(
            new[] { nameof(MusicTrack.Duration), nameof(MusicTrack.DurationText), nameof(MusicTrack.HasDuration) },
            changed);
    }
}
