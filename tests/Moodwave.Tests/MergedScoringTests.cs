namespace Moodwave.Tests;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moodwave.Models;
using Moodwave.Scoring;
using Xunit;

/// <summary>
/// Discogs scorer, consensus damping, energy lanes and the cross-source chain. Golden values come
/// from research/scripts/discogs/discogs_score.py and merge_sources.py on the same lexicon files.
/// </summary>
public class MergedScoringTests
{
    private const double Tol = 1e-12;
    private static readonly string LexDir = Path.Combine(AppContext.BaseDirectory, "lexicon");
    private static readonly Lexicon Lex = Lexicon.Load(LexDir);
    private static readonly DiscogsLexicon DLex = DiscogsLexicon.Load(Lex, LexDir);
    private static readonly DiscogsScorer Scorer = new(DLex);

    // ---------------------------------------------------------------- Discogs lexicon + Eq. 3e-3g

    [Fact]
    public void DiscogsLexicon_OwnEntriesAliasesStopsAndLexiconFallback()
    {
        Assert.Equal((0.35, 0.30, -0.20), Vt(DLex.Lookup("Parody")!.Value));     // alias -> comedy
        Assert.Equal((0.20, 0.15, 0.15), Vt(DLex.Lookup("Future Jazz")!.Value)); // own value
        Assert.Equal((0.20, 0.65, 0.70), Vt(DLex.Lookup("House")!.Value));       // main lexicon
        Assert.Null(DLex.Lookup("Soundtrack"));                                   // stop entry
        Assert.Null(DLex.Lookup("Totally Unknown"));
    }

    private static (double, double, double) Vt(TagCoefficients c) => (c.V, c.E, c.T);

    private static void AssertAlbum(DiscogsAlbumScore? s, double v, double e, double t, bool cv, bool ce, bool ct, double q)
    {
        Assert.NotNull(s);
        Assert.Equal(v, s!.Unscaled.V, Tol);
        Assert.Equal(e, s.Unscaled.E, Tol);
        Assert.Equal(t, s.Unscaled.T, Tol);
        Assert.Equal(new Vet<bool>(cv, ce, ct), s.Covered);
        Assert.Equal(q, s.Q);
    }

    [Fact]
    public void ScoreAlbum_HardcoreRap()
    {
        // golden values: discogs_score.album_score() with lexicon v1.6 (Discogs energy review, 2 Dec 2026)
        AssertAlbum(Scorer.ScoreAlbum(new[] { "Hip Hop" }, new[] { "Hardcore Hip-Hop", "Gangsta" }),
            -0.5384615384615384, 0.7735849056603774, -0.7073170731707317, true, true, true, 1.0);
    }

    [Fact]
    public void ScoreAlbum_ElectronicWithStyles()
    {
        AssertAlbum(Scorer.ScoreAlbum(new[] { "Electronic" }, new[] { "Downtempo", "Future Jazz", "House" }),
            0.4, 0.4074074074074074, 0.7948717948717948, true, true, true, 1.0);
    }

    [Fact]
    public void ScoreAlbum_GenreOnly_HalfQ_AndBorderlineCoverageLikePython()
    {
        // Hammer & Michel: valence evidence 1/3·(0 + 15 + 15) sums to 9.999… with Python's sum(),
        // so valence is NOT covered; a naive loop would give exactly 10.0 and cover it.
        AssertAlbum(Scorer.ScoreAlbum(new[] { "Rock", "Funk / Soul", "Pop" }, Array.Empty<string>()),
            0.24999999999999994, 0.5384615384615383, -0.4999999999999999, false, true, true, 0.5);
    }

    [Fact]
    public void ScoreAlbum_OnlyStoppedLabels_IsNull()
    {
        Assert.Null(Scorer.ScoreAlbum(new[] { "Stage & Screen" }, new[] { "Soundtrack" }));
    }

    [Fact]
    public void Calibrated_AppliesQThenOffset()
    {
        var raw = new DiscogsAlbumScore(new Vet<double>(0.5, 0.6, -0.2), new Vet<bool>(true, true, true), 0.5);
        var s = raw.Calibrated(DiscogsParameters.Default.Offset);
        Assert.Equal(0.5 * (0.5 - 0.05), s.Score.V, Tol);
        Assert.Equal(0.5 * (0.6 - 0.40), s.Score.E, Tol);
        Assert.Equal(-0.1, s.Score.T, Tol);
    }

    [Theory]
    [InlineData(new[] { 0.5, 0.7, 0.8 }, new[] { 1.0, 1.0, 1.0 })]
    [InlineData(new[] { 0.5, 0.7, 1.0 }, new[] { 1.0, 1.0, 0.5 })]
    [InlineData(new[] { 0.6, 0.7, -0.6 }, new[] { 1.0, 1.0, 0.5 })]
    [InlineData(new[] { 0.45, -0.6 }, new[] { 1.0, 1.0 })]
    [InlineData(new[] { 0.1, 0.9, 0.5 }, new[] { 1.0, 1.0, 1.0 })]
    [InlineData(new[] { 0.2, 0.4, 0.6, 0.8 }, new[] { 1.0, 1.0, 1.0, 1.0 })]
    [InlineData(new[] { 0.1, 0.2 }, new[] { 1.0, 1.0 })]
    public void ConsensusFactors_MatchResearch(double[] values, double[] expected)
    {
        Assert.Equal(expected, DiscogsScorer.ConsensusFactors(values));
    }

    [Fact]
    public void PreciseSum_MatchesPythonSum()
    {
        double w = 1.0 / 3;
        var parts = new[] { 100 * w * 0.05, 100 * w * 0.15, 100 * w * 0.10 };
        Assert.Equal(9.999999999999998, PreciseSum.Of(parts));
    }

    // ---------------------------------------------------------------- catalog: artist resolution

    [Fact]
    public void Catalog_ResolvesArtistByVotesThenUniqueName()
    {
        var catalog = new DiscogsCatalog(
            new Dictionary<long, IReadOnlyList<string>>(),
            new Dictionary<long, IReadOnlyList<string>>(),
            mainArtists: new[] { (1L, 100L), (2L, 100L), (3L, 200L), (4L, 300L), (5L, 301L) },
            albumMatches: new[] { ("dmx:::a", 1L), ("dmx:::b", 2L), ("dmx:::c", 3L), ("dmx:::a", 3L) },
            names: new[] { (400L, "name", "unique"), (300L, "name", "yusuf"), (301L, "name", "yusuf"), (500L, "alias", "unique") },
            artistsWithMasters: new[] { 100L, 200L, 300L, 301L, 400L });

        Assert.Equal(100L, catalog.ResolveArtist("dmx"));        // 2 votes vs 1; duplicate album key ignored
        Assert.Equal(400L, catalog.ResolveArtist("unique"));     // one exact-name match with masters
        Assert.Null(catalog.ResolveArtist("yusuf"));             // ambiguous
        Assert.Null(catalog.ResolveArtist("nobody"));
        Assert.Equal(new[] { 1L, 2L }, catalog.MastersOf(100L));
    }

    // ---------------------------------------------------------------- Eq. 3k energy lanes v2/v3

    private static readonly EnergyLanes Lanes = EnergyLanes.Load(Lex, LexDir, EnergyLanes.ResearchFile);
    private static readonly EnergyLanes ProductLanes = EnergyLanes.Load(Lex, LexDir, EnergyLanes.ProductFile);

    [Fact]
    public void Knee_IdentityInsideBand_ApproachesBounds()
    {
        Assert.Equal(0.45, EnergyLane.Knee(0.45, 0.1, 0.2, 0.6, 0.7));
        Assert.Equal(0.6 + 0.1 * Math.Tanh(0.3 / 0.1), EnergyLane.Knee(0.9, 0.1, 0.2, 0.6, 0.7), Tol);
        Assert.True(EnergyLane.Knee(0.8, 0.1, 0.2, 0.6, 0.7) < 0.7);                  // tanh saturates to 1.0 only far out
        Assert.Equal(0.2 - 0.1 * Math.Tanh(0.2 / 0.1), EnergyLane.Knee(0.0, 0.1, 0.2, 0.6, 0.7), Tol);
    }

    [Fact]
    public void Shares_UmbrellaLanes_SplitMixedEntities()
    {
        // golden values from merge_sources.py lane_shares() with lexicon v1.6 and energy_lanes_v2.csv
        var rap = Lanes.Shares(new[] { ("rap", 100.0), ("gangsta rap", 13.0), ("german", 50.0) });
        Assert.Equal("hiphop:general", Assert.Single(rap).Lane.Family);        // "german" carries no energy
        Assert.Equal(1.0, rap[0].Share);

        var mixed = Lanes.Shares(new[] { ("Rock", 1.0 / 3), ("Funk / Soul", 1.0 / 3), ("Pop", 1.0 / 3) });   // Hammer & Michel
        Assert.Equal(new[] { ("guitar:rock", 0.5), ("pop:mainstream", 0.5) }, mixed.Select(x => (x.Lane.Family, x.Share)));
        Assert.Empty(Lanes.Shares(Array.Empty<(string, double)>()));
    }

    [Fact]
    public void Blend_MatchesPython()
    {
        // merge_sources.py: E 0.3, arousal -0.2 (golden, energy_lanes_v2 / _v3)
        var rap = Lanes.Shares(new[] { ("rap", 100.0), ("gangsta rap", 13.0), ("german", 50.0) });
        var (e, top, majority, nudged) = EnergyLanes.Blend(rap, 0.3, -0.2);
        Assert.Equal(0.40936999999999996, e, 1e-12);
        Assert.Equal("hiphop:general", top.Family);
        Assert.True(majority);
        Assert.True(nudged);                                                     // the hip-hop lane has a nudge

        var mixed = Lanes.Shares(new[] { ("Rock", 1.0 / 3), ("Funk / Soul", 1.0 / 3), ("Pop", 1.0 / 3) });
        var b = EnergyLanes.Blend(mixed, 0.3, -0.2);
        Assert.Equal(0.357135, b.Value, 1e-12);
        Assert.False(b.TopMajority);                                             // 0.5 is not more than half
        Assert.False(b.Nudged);

        Assert.Equal(0.46360999999999997, EnergyLanes.Blend(ProductLanes.Shares(new[] { ("rap", 100.0) }), 0.3, -0.2).Value, 1e-12);
        Assert.Equal(0.3706, EnergyLanes.Blend(ProductLanes.Shares(new[] { ("Rock", 1.0 / 3), ("Funk / Soul", 1.0 / 3), ("Pop", 1.0 / 3) }), 0.3, -0.2).Value, 1e-12);
    }

    [Fact]
    public void AcousticMood_Arousal()
    {
        Assert.Equal((0.60 + 0.19) / 2 - 0.40, new AcousticMood(0.60, 0.19, 0.40).Arousal, Tol);
    }

    // ---------------------------------------------------------------- §2 chain

    [Fact]
    public void Merge_ChainPerAxis_DiscogsFillsWhereTagsAreSilent()
    {
        // tags: album "rap" covers E only (V and T are 0 since lexicon v1.4)
        var scrobbles = new List<ScrobbleRow> { new(1, "DMX", "Album", "Song"), new(2, "DMX", "Album", "Song") };
        var tags = new Dictionary<(TagLevel, string), IReadOnlyList<EntityTag>>
        {
            [(TagLevel.Album, "dmx:::album")] = new[] { new EntityTag("rap", 100) },
        };
        IReadOnlyList<EntityTag>? TagsFor(TagLevel l, string k) => tags.TryGetValue((l, k), out var t) ? t : null;
        var tagScores = new TagScoringRun(Lex).Run(scrobbles, TagsFor);

        var catalog = new DiscogsCatalog(
            new Dictionary<long, IReadOnlyList<string>> { [7] = new[] { "Hip Hop" } },
            new Dictionary<long, IReadOnlyList<string>> { [7] = new[] { "Hardcore Hip-Hop", "Gangsta" } },
            new[] { (7L, 70L) }, new[] { ("dmx:::album", 7L) }, Array.Empty<(long, string, string)>(), new[] { 70L });
        var discogs = new DiscogsScoringRun(catalog, Scorer);

        var merged = new MergedScoringRun(discogs, catalog, Lanes).Run(tagScores, TagsFor, new Dictionary<string, AcousticMood>());
        var m = Assert.Single(merged);

        Assert.Equal(new Vet<MergedSource>(MergedSource.DiscogsAlbum, MergedSource.TagsAlbum, MergedSource.DiscogsAlbum), m.Source);
        Assert.Equal(1.0 * (-0.5384615384615384 - 0.05), m.Value.V, Tol);
        Assert.Equal(1.0 * (-0.7073170731707317 - 0.0), m.Value.T, Tol);
        Assert.Equal("hiphop:general", m.Lane);                                  // lanes apply without arousal (no nudge)
        Assert.Equal("tags_album+lane_hiphop:general", m.Label.E);
    }

    [Fact]
    public void Merge_LaneNudgeUsesAlbumArousal()
    {
        var scrobbles = new List<ScrobbleRow> { new(1, "DMX", "Album", "Song A"), new(2, "DMX", "Album", "Song B") };
        var tags = new Dictionary<(TagLevel, string), IReadOnlyList<EntityTag>>
        {
            [(TagLevel.Album, "dmx:::album")] = new[] { new EntityTag("rap", 100), new EntityTag("gangsta rap", 40) },
        };
        IReadOnlyList<EntityTag>? TagsFor(TagLevel l, string k) => tags.TryGetValue((l, k), out var t) ? t : null;
        var tagScores = new TagScoringRun(Lex).Run(scrobbles, TagsFor);
        var emptyCatalog = new DiscogsCatalog(new Dictionary<long, IReadOnlyList<string>>(), new Dictionary<long, IReadOnlyList<string>>(),
            Array.Empty<(long, long)>(), Array.Empty<(string, long)>(), Array.Empty<(long, string, string)>(), Array.Empty<long>());
        var moods = new Dictionary<string, AcousticMood> { ["dmx:::song a"] = new(0.6, 0.2, 0.4) };

        var merged = new MergedScoringRun(new DiscogsScoringRun(emptyCatalog, Scorer), emptyCatalog, Lanes).Run(tagScores, TagsFor, moods);

        var hiphop = Lanes["hiphop:general"];
        foreach (var m in merged)
        {
            Assert.Equal("hiphop:general", m.Lane);
            Assert.Equal("tags_album+lane_hiphop:general(album)", m.Label.E);   // both songs share the album value
            Assert.Equal(hiphop.Apply(m.Tags.Vector.Value.E, new AcousticMood(0.6, 0.2, 0.4).Arousal).Value, m.Value.E, Tol);
        }
    }

    [Fact]
    public void ProductChain_SkipsTags_ExceptionsWinLast()
    {
        var scrobbles = new List<ScrobbleRow> { new(1, "DMX", "Album", "Song") };
        var tags = new Dictionary<(TagLevel, string), IReadOnlyList<EntityTag>>
        {
            [(TagLevel.Album, "dmx:::album")] = new[] { new EntityTag("rap", 100) },
        };
        IReadOnlyList<EntityTag>? TagsFor(TagLevel l, string k) => tags.TryGetValue((l, k), out var t) ? t : null;
        var tagScores = new TagScoringRun(Lex).Run(scrobbles, TagsFor);
        var catalog = new DiscogsCatalog(
            new Dictionary<long, IReadOnlyList<string>> { [7] = new[] { "Hip Hop" } },
            new Dictionary<long, IReadOnlyList<string>> { [7] = new[] { "Hardcore Hip-Hop", "Gangsta" } },
            new[] { (7L, 70L) }, new[] { ("dmx:::album", 7L) }, Array.Empty<(long, string, string)>(), new[] { 70L });
        var run = new MergedScoringRun(new DiscogsScoringRun(catalog, Scorer), catalog, ProductLanes);

        var plain = Assert.Single(run.Run(tagScores, TagsFor, new Dictionary<string, AcousticMood>(), new MergeOptions(NoTags: true)));
        Assert.Equal(new Vet<MergedSource>(MergedSource.DiscogsAlbum, MergedSource.DiscogsAlbum, MergedSource.DiscogsAlbum), plain.Source);
        Assert.StartsWith("discogs_album+lane", plain.Label.E);

        var ov = new Dictionary<string, AlbumOverride> { ["dmx:::album"] = new(-0.75, null, null, "jens") };
        var m = Assert.Single(run.Run(tagScores, TagsFor, new Dictionary<string, AcousticMood>(), new MergeOptions(NoTags: true, Overrides: ov)));
        Assert.Equal(-0.75, m.Value.V);
        Assert.Equal("override_jens", m.Label.V);
        Assert.Equal(MergedSource.Override, m.Source.V);
        Assert.Equal(plain.Value.E, m.Value.E);                                  // blank axes keep the chain's value
        Assert.Equal(plain.Label.E, m.Label.E);
    }
}
