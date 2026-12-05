namespace Moodwave.Tests;

using System.Collections.Generic;
using Moodwave.Scoring;
using Xunit;

/// <summary>Main artist per play; cases from the ListenBrainz Spotify import of 1 Dec 2026.</summary>
public class MainArtistTests
{
    private static readonly HashSet<string> Tagged = new() { "hugel", "seeed", "matt sassari", "earth, wind & fire", "warp brothers" };

    private static Dictionary<string, string> Map(
        (string, long)[] plays, (string, string, long)[]? mbids = null) =>
        MainArtist.Map(plays, mbids ?? System.Array.Empty<(string, string, long)>(), Tagged);

    [Fact]
    public void SpotifyCredits_MapToTheTaggedFirstArtist_InTheLibrarysSpelling()
    {
        var m = Map(new[] { ("Hugel", 40L), ("HUGEL", 3L), ("HUGEL, SOLTO (FR)", 1L), ("Matt Sassari, HUGEL, Sonique", 1L),
                            ("Seeed, CeeLo Green", 1L), ("Warp Brothers Vs New Order", 3L) });

        Assert.Equal("Hugel", m["HUGEL, SOLTO (FR)"]);
        Assert.Equal("Matt Sassari", m["Matt Sassari, HUGEL, Sonique"]);
        Assert.Equal("Seeed", m["Seeed, CeeLo Green"]);
        Assert.Equal("Warp Brothers", m["Warp Brothers Vs New Order"]);
        Assert.False(m.ContainsKey("HUGEL"));   // same key as "Hugel": tagged as is, unchanged
    }

    [Fact]
    public void TaggedNamesWithCommas_AndSingleArtists_StayWhole()
    {
        var m = Map(new[] { ("Earth, Wind & Fire", 5L), ("Maxamillion", 5L), ("Jan Delay, Disko No.1", 2L) },
                    new[] { ("Maxamillion", "mozart;someone", 5L), ("Jan Delay, Disko No.1", "one-artist-mbid", 2L) });

        Assert.Empty(m);   // tagged as is; no separator; MusicBrainz says one artist
    }

    [Fact]
    public void UntaggedFirstArtist_FallsBackToMbidThenToTheLibrary()
    {
        var m = Map(
            new[] { ("Hugel", 10L), ("Zoé, Someone", 1L), ("Robert Georgescu", 4L), ("Robert Georgescu, White", 1L), ("New Act, Other", 1L) },
            new[] { ("Hugel", "mbid-hugel", 10L), ("Zoé, Someone", "mbid-hugel;mbid-someone", 1L) });

        Assert.Equal("Hugel", m["Zoé, Someone"]);                       // first MBID belongs to tagged Hugel
        Assert.Equal("Robert Georgescu", m["Robert Georgescu, White"]);  // known artist without tags
        Assert.False(m.ContainsKey("New Act, Other"));                   // nothing known: unchanged
    }
}
