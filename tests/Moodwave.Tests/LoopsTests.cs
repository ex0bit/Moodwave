namespace Moodwave.Tests;

using Moodwave.Loops;
using Moodwave.Models;
using Xunit;

/// <summary>The rules on small made-up histories. The real check is scripts/loops/compare_csharp.py.</summary>
public class LoopsTests
{
    private const long Day = 86400;

    /// <summary>Plays 4 minutes apart: rounds of the same 30 songs, each round starting after the given number of days.</summary>
    private static History Rounds(params int[] startDays)
    {
        var rows = new List<ScrobbleRow>();
        for (int i = 0; i < 400; i++) rows.Add(new(1_600_000_000 + i * 240, "Old", null, $"before {i}"));
        for (int r = 0; r < startDays.Length; r++)
            for (int i = 0; i < 30; i++)
                rows.Add(new(1_610_000_000 + startDays[r] * Day + i * 240, "Band", "Album", $"song {i}"));
        return new History(rows);
    }

    [Fact]
    public void FiveRounds_AreALoop()
    {
        var loop = Assert.Single(LoopFinder.Find(Rounds(0, 2, 4, 6, 8)));
        Assert.Equal(400, loop.First);
        Assert.Equal(30, loop.Songs.Count);
        Assert.True(loop.Open);                            // the next round could still come
        Assert.Equal("album", LoopFinder.Label(Rounds(0, 2, 4, 6, 8), loop));
    }

    [Fact]
    public void PlayingItTwice_IsNoLoop() => Assert.Empty(LoopFinder.Find(Rounds(0, 2)));

    [Fact]
    public void SilenceOfMoreThanFiveUsualGaps_EndsIt() => Assert.Empty(LoopFinder.Find(Rounds(0, 2, 40, 42)));

    [Fact]
    public void ALoopIsNoticedWithoutLaterPlays()
    {
        var all = Assert.Single(LoopFinder.Find(Rounds(0, 2, 4, 6, 8, 10, 12)));
        var early = Assert.Single(LoopFinder.Find(Rounds(0, 2, 4, 6, 8)));
        Assert.Equal(early.Noticed, all.Noticed);
    }

    [Theory]                                               // golden values from pond_names.py
    [InlineData(0.3, 0.3, 0.3, "Resonant")]
    [InlineData(0.1, 0.1, 0.1, "Reluctant")]
    [InlineData(-0.3, -0.3, 0.3, "Deep")]
    [InlineData(1.0, 1.0, 1.0, "Anthemic")]
    public void Mood_MatchesPython(double v, double e, double t, string expected) => Assert.Equal(expected, PondNames.MoodOf(new[] { v, e, t }));

    [Fact]
    public void FunName_IsAlwaysTheSame_AndNeverTaken()
    {
        var name = PondNames.FunName(("Fettes Brot", "Jein"), new());
        Assert.Equal(name, PondNames.FunName(("fettes brot", "JEIN"), new()));
        Assert.NotEqual(name, PondNames.FunName(("Fettes Brot", "Jein"), new() { Moodwave.Tools.Normalizer.Normalize(name) }));
    }
}
