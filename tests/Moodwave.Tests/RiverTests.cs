using Moodwave.River;
using Xunit;

namespace Moodwave.Tests;

/// <summary>
/// The C# River (River/) against values from the Python reference (scripts/river/build_epochs.py). The full golden
/// check runs on real data: dotnet run -- --river, then python3 scripts/river/compare_csharp.py.
/// </summary>
public class RiverTests
{
    [Theory]
    [InlineData(2.675, 2, 2.67)]      // the binary value sits just below .675
    [InlineData(0.125, 2, 0.12)]      // exact halves go to even
    [InlineData(0.375, 2, 0.38)]
    [InlineData(1.005, 2, 1.0)]
    [InlineData(0.285, 2, 0.28)]
    [InlineData(1.5, 0, 2.0)]
    [InlineData(2.5, 0, 2.0)]
    [InlineData(0.12345, 4, 0.1235)]
    [InlineData(0.3333335, 6, 0.333334)]
    public void Round_MatchesPython(double x, int digits, double expected) =>
        Assert.Equal(expected, PyCompat.Round(x, digits));

    [Fact]
    public void KsDistance_OneAfterTheOther_IsOne_Interleaved_IsSmall()
    {
        Assert.Equal(1.0, PyCompat.KsDistance(new() { 1, 2, 3 }, new() { 4, 5, 6 }));
        Assert.Equal(0.33333333333333337, PyCompat.KsDistance(new() { 1, 3, 5 }, new() { 2, 4, 6 }));
    }

    [Fact]
    public void SectorNames_InnerCoreOuter()
    {
        Assert.Equal("Anthemic Triumph", Sectors.SectorName(Sectors.Sector(new Vec3(0.9, 0.9, 0.9))));
        Assert.Equal("Reluctant Triumph", Sectors.SectorName(Sectors.Sector(new Vec3(0.1, 0.1, 0.1))));
        Assert.Equal("Melancholic Nostalgia", Sectors.SectorName(Sectors.Sector(new Vec3(-0.5, -0.5, -0.5))));
    }

    [Fact]
    public void Landscape_TwoFarClusters_AreTwoStreams_OneCluster_IsOneHill()
    {
        var two = new List<RiverEvent>();
        for (int i = 0; i < 50; i++) two.Add(new RiverEvent(1000 + i, new Vec3(0.6, 0.5, -0.4), 1));
        for (int i = 0; i < 50; i++) two.Add(new RiverEvent(2000 + i, new Vec3(-0.6, 0.5, 0.6), 2));
        var land = new Landscape(two);
        Assert.Equal(2, land.Hills.Count);
        Assert.Equal(2, land.Streams.Count);

        var one = new List<RiverEvent>();
        for (int i = 0; i < 60; i++) one.Add(new RiverEvent(1000 + i, new Vec3(0.5 + 0.01 * (i % 3), 0.5, 0.5), 1));
        Assert.Single(new Landscape(one).Hills);
    }

    [Fact]
    public void Series_TwoSoundsSideBySide_Split_OneSound_DoesNot()
    {
        long t0 = 1_700_006_400;   // 2023-11-15 00:00 UTC; 60 days, 20 plays a day
        var mixed = new List<RiverEvent>();
        for (int d = 0; d < 60; d++)
            for (int k = 0; k < 20; k++)
                mixed.Add(new RiverEvent(t0 + d * 86400 + k * 600, k % 2 == 0 ? new Vec3(0.6, 0.5, -0.4) : new Vec3(-0.6, 0.5, 0.6), k % 2));
        var none = new Dictionary<string, double?>();

        var (steps, hills, streams) = RiverSeries.Build(mixed, none, SeriesConfig.Fine);
        var active = steps.Where(s => !s.Pause).ToList();
        Assert.Equal(30, steps.Count);
        Assert.Equal(27, active.Count);                   // the last windows hold fewer than 140 plays: pauses
        Assert.All(active, s => Assert.Equal(2, s.Streams.Count));
        Assert.All(active, s => Assert.Single(s.Splits));
        Assert.Equal(1.0, active[0].Splits[0].Strength);  // clear and fully interleaved
        Assert.Equal(2, hills.Count);
        Assert.Equal(2, streams.Count);

        var calm = mixed.Select(e => e with { S = new Vec3(0.6, 0.5, -0.4) }).ToList();
        var (steps2, hills2, _) = RiverSeries.Build(calm, none, SeriesConfig.Fine);
        Assert.Single(hills2);
        Assert.DoesNotContain(steps2, s => s.Splits.Count > 0);
    }
}
