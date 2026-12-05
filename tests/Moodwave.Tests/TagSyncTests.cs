namespace Moodwave.Tests;

using System;
using System.Linq;
using Moodwave.Models;
using Moodwave.Tools;
using Xunit;

public class TagSyncTests
{
    private static readonly TagSyncOptions Options = new();

    [Fact]
    public void BuildCandidates_Artists_MergesSpellings_UsesMostPlayedSpelling()
    {
        var rows = new[]
        {
            new PlayRow("Parov Stelar", "The Princess", "All Night", 40),
            new PlayRow("PAROV STELAR", "The Princess", "Booty Swing", 5),
            new PlayRow("Portishead", "Dummy", "Roads", 12),
        };

        var candidates = TagSync.BuildCandidates(rows, TagLevel.Artist, Options);

        Assert.Equal(2, candidates.Count);
        var parov = candidates[0];
        Assert.Equal("parov stelar", parov.Key);
        Assert.Equal("Parov Stelar", parov.Artist);
        Assert.Null(parov.Name);
        Assert.Equal(45, parov.Plays);
        Assert.Equal("portishead", candidates[1].Key);
    }

    [Fact]
    public void BuildCandidates_Albums_SkipsEmptyAlbums_StopsAtCoverage()
    {
        var rows = new[]
        {
            new PlayRow("A", "Big Album", "t1", 90),
            new PlayRow("B", "Small Album", "t2", 6),
            new PlayRow("C", "Tiny Album", "t3", 4),
            new PlayRow("D", "", "t4", 500),     // no album: never an album candidate
            new PlayRow("E", null, "t5", 500),
        };

        var candidates = TagSync.BuildCandidates(rows, TagLevel.Album, new TagSyncOptions { AlbumPlayCoverage = 0.95 });

        // 100 album plays in total, target 95: Big (90) + Small (6) = 96 >= 95, Tiny is not needed
        Assert.Equal(new[] { "a:::big album", "b:::small album" }, candidates.Select(c => c.Key).ToArray());
        Assert.Equal("Big Album", candidates[0].Name);
    }

    [Fact]
    public void BuildCandidates_Tracks_OnlyFrequentlyPlayed()
    {
        var rows = new[]
        {
            new PlayRow("Led Zeppelin", "Led Zeppelin IV", "Black Dog", 12),
            new PlayRow("Led Zeppelin", "Mothership", "Black Dog", 3), // same track on a compilation: merged
            new PlayRow("Led Zeppelin", "Led Zeppelin IV", "Four Sticks", 9),
        };

        var candidates = TagSync.BuildCandidates(rows, TagLevel.Track, new TagSyncOptions { TrackMinPlays = 10 });

        var only = Assert.Single(candidates);
        Assert.Equal("led zeppelin:::black dog", only.Key);
        Assert.Equal(15, only.Plays);
    }

    [Fact]
    public void IsDue_FollowsRefreshPolicy()
    {
        long now = 1_800_000_000;
        long day = 86_400;

        Assert.True(TagSync.IsDue(null, now, Options));                                                     // never fetched
        Assert.False(TagSync.IsDue(new TagFetchState(TagFetchStatus.Ok, now - 100 * day), now, Options));   // ok, 100 days old
        Assert.True(TagSync.IsDue(new TagFetchState(TagFetchStatus.Ok, now - 400 * day), now, Options));    // ok, older than a year
        Assert.False(TagSync.IsDue(new TagFetchState(TagFetchStatus.Empty, now - 30 * day), now, Options));
        Assert.True(TagSync.IsDue(new TagFetchState(TagFetchStatus.NotFound, now - 91 * day), now, Options));
        Assert.True(TagSync.IsDue(new TagFetchState(TagFetchStatus.Error, now - 60), now, Options));        // errors: always retried
    }

    [Fact]
    public void TagStore_SaveAndReload_ErrorKeepsEarlierTags()
    {
        string db = System.IO.Path.Combine(System.IO.Path.GetTempPath(), $"moodwave-tagstore-{Guid.NewGuid():N}.db");
        try
        {
            var store = new TagStore(db);
            var ok = new TagFetchResult(TagFetchStatus.Ok, new[] { new EntityTag("stoner rock", 100), new EntityTag("rock", 60) });

            store.Save(TagLevel.Album, "queens of the stone age:::songs for the deaf", ok, 1000);
            store.Save(TagLevel.Album, "queens of the stone age:::songs for the deaf", TagFetchResult.Failed(8), 2000);

            var tags = store.GetTags(TagLevel.Album, "queens of the stone age:::songs for the deaf");
            Assert.Equal(2, tags.Count);                 // the temporary error didn't wipe the tags
            Assert.Equal("stoner rock", tags[0].Tag);

            var state = store.GetFetchStates(TagLevel.Album)["queens of the stone age:::songs for the deaf"];
            Assert.Equal(TagFetchStatus.Error, state.Status); // ...but the error is recorded, so it's retried
            Assert.Equal(2000, state.FetchedAt);
        }
        finally
        {
            Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
            System.IO.File.Delete(db);
        }
    }
}
