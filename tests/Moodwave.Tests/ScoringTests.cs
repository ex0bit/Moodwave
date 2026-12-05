namespace Moodwave.Tests;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Moodwave.Models;
using Moodwave.Scoring;
using Xunit;

/// <summary>
/// Golden values come from research/scripts/lexicon/reality_check_v2.py (score(), fill()) run on the
/// same lexicon files (data/lexicon, linked into the test output as lexicon/). If the lexicon
/// changes, regenerate them there; a mismatch here means C# and Python have drifted apart.
/// </summary>
public class ScoringTests
{
    private const double Tol = 1e-12;

    private static readonly Lexicon Lex = Lexicon.Load(Path.Combine(AppContext.BaseDirectory, "lexicon"));

    private static EntityScore Score(params (string Tag, int Weight)[] tags) =>
        new TagScorer(Lex).Score(tags.Select(t => new EntityTag(t.Tag, t.Weight)).ToList())!;

    private static void AssertVet(EntityScore s, double v, double e, double t, bool cv, bool ce, bool ct)
    {
        Assert.Equal(v, s.Score.V, Tol);
        Assert.Equal(e, s.Score.E, Tol);
        Assert.Equal(t, s.Score.T, Tol);
        Assert.Equal(new Vet<bool>(cv, ce, ct), s.Covered);
    }

    // ---------------------------------------------------------------- CSV + lexicon

    [Fact]
    public void CsvTable_HandlesQuotesCommasCrlfAndBom()
    {
        var rows = CsvTable.Parse("﻿a,b,c\r\n1,\"x, \"\"y\"\"\",3\r\n\r\n4,,\"multi\nline\"\n");
        Assert.Equal(2, rows.Count);
        Assert.Equal("x, \"y\"", rows[0]["b"]);
        Assert.Equal("", rows[1]["b"]);
        Assert.Equal("multi\nline", rows[1]["c"]);
    }

    [Fact]
    public void Lexicon_LoadsAllFiles()
    {
        Assert.True(Lex.TagCount > 250);
        Assert.True(Lex.AliasCount > 30);
        Assert.True(Lex.StopCount > 300);
        Assert.Equal(10, Lex.PatternCount);
    }

    [Theory]
    [InlineData("chill-out", TagResolutionKind.Scored)]      // alias -> chillout
    [InlineData("german dancehall", TagResolutionKind.Scored)] // alias -> dancehall (v1.3 follow-up)
    [InlineData("rap", TagResolutionKind.Scored)]
    [InlineData("1998", TagResolutionKind.Pattern)]
    [InlineData("best of 2022", TagResolutionKind.Pattern)]
    [InlineData("8/10", TagResolutionKind.Pattern)]
    [InlineData("favourite albums", TagResolutionKind.Pattern)]
    [InlineData("seen live", TagResolutionKind.Stop)]
    [InlineData("alligatoah", TagResolutionKind.Stop)]
    [InlineData("german", TagResolutionKind.Stop)]
    [InlineData("totally unknown tag", TagResolutionKind.Unknown)]
    public void Lexicon_Resolve(string tag, TagResolutionKind expected)
    {
        Assert.Equal(expected, Lex.Resolve(tag).Kind);
    }

    [Fact]
    public void Lexicon_AliasesCarryTheCanonicalValues()
    {
        Assert.Equal(Lex.Resolve("chillout").Coefficients, Lex.Resolve("chill-out").Coefficients);
        Assert.Equal(Lex.Resolve("dancehall").Coefficients, Lex.Resolve("german dancehall").Coefficients);
        var rap = Lex.Resolve("rap").Coefficients;
        Assert.Equal(0.0, rap.V);
        Assert.Equal(0.40, rap.E);
        Assert.Equal(0.0, rap.T);
    }

    // ---------------------------------------------------------------- Eq. 3, 3a, 3b, 3j

    [Fact]
    public void Score_NoTags_IsNull()
    {
        Assert.Null(new TagScorer(Lex).Score(Array.Empty<EntityTag>()));
        Assert.Null(new TagScorer(Lex).Score(null));
    }

    [Fact]
    public void Score_SingleTag_QMetaQuarter()
    {
        // rock 100: q = 1/4; E = .25 * 50/80, T = .25 * -60/90; V has no evidence
        AssertVet(Score(("rock", 100)), 0.0, 0.15625, -0.16666666666666666, false, true, true);
    }

    [Fact]
    public void Score_IgnoresStopPatternAndUnknownTags()
    {
        AssertVet(
            Score(("rock", 100), ("acoustic", 40), ("seen live", 80), ("1998", 50), ("totally unknown", 30), ("chill-out", 10)),
            0.15789473684210525, 0.1966019417475728, -0.5307692307692308, false, true, true);
    }

    [Fact]
    public void Score_Eq3j_RenormalizesThinEvidenceUnderAnUmbrellaTopTag()
    {
        // rap (T 0) at 100, gangsta rap (T -0.6) at 20: evidence 12 >= W_min -> covered, factor 100/20 = 5
        AssertVet(Score(("rap", 100), ("gangsta rap", 20)), -0.07142857142857142, 0.3148148148148148, -0.3333333333333333, false, true, true);
    }

    [Fact]
    public void Score_Eq3j_DoesNotRenormalizeUncoveredAxes()
    {
        // gangsta rap at 5: texture evidence 3 < W_min -> uncovered, no boost
        AssertVet(Score(("rap", 100), ("gangsta rap", 5)), -0.02, 0.29381443298969073, -0.045454545454545456, false, true, false);
    }

    [Fact]
    public void Score_Golden_DmxItsDarkAndHellIsHot()
    {
        // Real Last.fm album tags (scrobbles.db, Nov 2026)
        AssertVet(
            Score(("rap", 100), ("dmx", 60), ("gangsta rap", 13), ("hip-hop", 13), ("1998", 7), ("hardcore rap", 7),
                  ("east coast rap", 4), ("angry", 1), ("hip hop", 1), ("my collection great 150 albumz of rap", 1)),
            -0.2, 0.671592775041051, -0.8129496402877698, false, true, true);
    }

    [Fact]
    public void Score_Golden_AlligatoahTriebwerke()
    {
        AssertVet(
            Score(("german", 100), ("rap", 100), ("deutschrap", 66), ("hip hop", 17), ("2013", 8),
                  ("albums christian alexander tietgen owns", 8), ("hip-hop", 8), ("asses that make you believe", 3),
                  ("comedyrap", 3), ("omg er ist nackt auf dem cover", 3)),
            0.0, 0.7265268915223336, 0.0, false, true, false);
    }

    // ---------------------------------------------------------------- §2 fallback + Eq. 3d

    private static EntityScore Entity(double v, double e, double t, bool cv, bool ce, bool ct) =>
        new(new Vet<double>(v, e, t), new Vet<bool>(cv, ce, ct));

    [Fact]
    public void Resolve_PerAxisFallback_BlendAndOffset()
    {
        var track = Entity(0.1, 0.5, 0.0, true, true, false);
        var album = Entity(0.4, 0.2, -0.5, true, false, true);
        var artist = Entity(0.3, 0.6, 0.2, true, true, true);

        var r = new VetResolver().Resolve(track, album, artist);

        Assert.Equal(new Vet<ScoreSource>(ScoreSource.AlbumBlend, ScoreSource.Track, ScoreSource.Album), r.Source);
        Assert.Equal(0.22000000000000003, r.Value.V, Tol); // 0.6*0.1 + 0.4*0.4
        Assert.Equal(0.2, r.Value.E, Tol);                 // 0.5 - 0.30
        Assert.Equal(-0.5, r.Value.T, Tol);
        Assert.Equal(0.5, r.RawEnergy, Tol);
    }

    [Fact]
    public void Resolve_ArtistOnly_OffsetBeforeScaling()
    {
        var artist = Entity(0.3, 0.6, 0.2, true, true, true);

        var r = new VetResolver().Resolve(null, null, artist);

        Assert.Equal(new Vet<ScoreSource>(ScoreSource.Artist, ScoreSource.Artist, ScoreSource.Artist), r.Source);
        Assert.Equal(0.15, r.Value.V, Tol);
        Assert.Equal(0.15, r.Value.E, Tol); // 0.5 * (0.6 - 0.30)
        Assert.Equal(0.10, r.Value.T, Tol);
    }

    [Fact]
    public void Resolve_NothingCovered_IsZeroAndUnshifted()
    {
        var r = new VetResolver().Resolve(null, Entity(0.9, 0.9, 0.9, false, false, false), null);
        Assert.Equal(new Vet<double>(0, 0, 0), r.Value);
        Assert.Equal(new Vet<ScoreSource>(ScoreSource.None, ScoreSource.None, ScoreSource.None), r.Source);
    }

    // ---------------------------------------------------------------- §2.2 dominant album + run

    [Fact]
    public void DominantAlbum_MostPlays_TieGoesToEarliest()
    {
        var scrobbles = new List<ScrobbleRow>
        {
            new(100, "PJ Harvey", "B-Sides", "One Time Too Many"),
            new(200, "PJ Harvey", "Iron Man", "One Time Too Many"),
            new(300, "PJ Harvey", "Iron Man", "One Time Too Many"),
            new(400, "PJ Harvey", "B-Sides", "One Time Too Many"),
            new(500, "PJ Harvey", null, "Memphis"),
            new(600, "PJ Harvey", "  ", "Snake"),
        };

        var dominant = TagScoringRun.DominantAlbums(scrobbles);

        Assert.Equal("pj harvey:::b-sides", dominant["pj harvey:::one time too many"]); // 2:2, B-Sides first
        Assert.False(dominant.ContainsKey("pj harvey:::memphis"));
        Assert.False(dominant.ContainsKey("pj harvey:::snake"));
    }

    [Fact]
    public void Run_UsesDominantAlbumAndMergesSpellings()
    {
        var scrobbles = new List<ScrobbleRow>
        {
            new(1, "Band", "Loud Album", "Song"),
            new(2, "BAND", "Loud Album", "song"),   // same track key
            new(3, "Band", "Other", "Song"),
        };
        var tags = new Dictionary<(TagLevel, string), IReadOnlyList<EntityTag>>
        {
            [(TagLevel.Album, "band:::loud album")] = new[] { new EntityTag("rock", 100) },
            [(TagLevel.Artist, "band")] = new[] { new EntityTag("jazz", 100) },
        };

        var results = new TagScoringRun(Lex).Run(scrobbles, (level, key) => tags.TryGetValue((level, key), out var t) ? t : null);

        var song = Assert.Single(results);
        Assert.Equal(3, song.Plays);
        Assert.Equal("band:::loud album", song.DominantAlbumKey);
        Assert.Equal(ScoreSource.Album, song.Vector.Source.E);          // rock album covers E
        Assert.Equal(0.15625 - 0.30, song.Vector.Value.E, Tol);
        Assert.Equal("Band", song.Artist);                              // first-seen spelling
    }
}
