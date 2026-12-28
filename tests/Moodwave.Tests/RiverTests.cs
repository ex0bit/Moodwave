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

        var (steps, hills, streams, _, _, _, _) = RiverSeries.Build(mixed, none, SeriesConfig.Fine);
        var active = steps.Where(s => !s.Pause).ToList();
        Assert.Equal(30, steps.Count);
        Assert.Equal(27, active.Count);                   // the last windows hold fewer than 140 plays: pauses
        Assert.All(active, s => Assert.Equal(2, s.Streams.Count));
        Assert.All(active, s => Assert.Single(s.Splits));
        Assert.Equal(1.0, active[0].Splits[0].Strength);  // clear and fully interleaved
        Assert.Equal(2, hills.Count);
        Assert.Equal(2, streams.Count);

        var calm = mixed.Select(e => e with { S = new Vec3(0.6, 0.5, -0.4) }).ToList();
        var (steps2, hills2, _, _, _, _, _) = RiverSeries.Build(calm, none, SeriesConfig.Fine);
        Assert.Single(hills2);
        Assert.DoesNotContain(steps2, s => s.Splits.Count > 0);
    }

    [Fact]
    public void StepDown_PondsAndLoopsAreCountedPerHill()
    {
        long t0 = 1_700_006_400;
        var plays = new List<RiverEvent>();                // album 1 sounds one way; after 30 days half of it sounds another
        for (int d = 0; d < 60; d++)
            for (int k = 0; k < 20; k++)
                plays.Add(new RiverEvent(t0 + d * 86400 + k * 600, d >= 30 && k % 2 == 0 ? new Vec3(-0.6, 0.5, 0.6) : new Vec3(0.6, 0.5, -0.4), 1, k % 2));
        var ponds = new Dictionary<int, List<int>> { [0] = new() { 7 } };   // song 0 is in pond 7
        var loops = new Dictionary<int, List<(int, long, long)>> { [1] = new() { (3, t0, t0 + 7 * 86400) } };   // song 1 loops in week 1
        var (steps, hills, _, flows, inLoops, _, _) = RiverSeries.Build(plays, new Dictionary<string, double?>(), SeriesConfig.Fine, ponds, loops);
        Assert.Equal(2, hills.Count);
        Assert.Equal(new[] { 0, 1 }, steps[0].Hills[0].Hills[0].Songs);     // tie: first played first
        Assert.Equal(new[] { 0, 1 }, flows[7].Select(r => r.Hill).Order());
        Assert.Equal(140, flows[7].Single(r => r.Hill == 0).Plays[0]);
        Assert.Equal(new[] { 70, 50, 30 }, Assert.Single(inLoops[3]).Plays);   // only plays inside the loop's days, from 5 % of the hill
    }

    [Fact]
    public void Currents_KeepTheirNumberForLife_ByPlaceNotByAlbum()
    {
        long t0 = 1_300_060_800;
        var there = new Vec3(0.6, 0.5, -0.4);
        var plays = new List<RiverEvent>();
        void Play(int from, int days, Vec3 place, int album)
        {
            for (int d = from; d < from + days; d++)
                for (int k = 0; k < 20; k++) plays.Add(new RiverEvent(t0 + d * 86400L + k * 600, place, album, album));
        }
        Play(0, 60, there, 1);
        Play(60, 60, new Vec3(-0.6, 0.5, 0.6), 1);         // the same album, but another sound: another current
        Play(1500, 60, there, 2);                          // four years later another album in the old place: the first current
        var (steps, hills, _, _, _, currents, homes) = RiverSeries.Build(plays, new Dictionary<string, double?>(), SeriesConfig.Fine);
        Assert.Equal(new[] { 0, 1 }, hills.Select(h => h.Hill).Order());
        Assert.Equal(0, steps.Last(s => !s.Pause).Hills[0].Hills[0].Hill);
        var monthly = RiverSeries.Build(plays, new Dictionary<string, double?>(), SeriesConfig.Monthly, null, null, homes);
        Assert.Equal(new[] { 0, 1 }, monthly.HillRanks.Select(h => h.Hill).Order());     // the same ids in both series

        var (hashes, store) = CurrentHashes.Name(currents, x => $"song {x}", new());
        Assert.Equal(t0, CurrentHashes.FirstPlay(hashes[0]));
        Assert.Equal(2, hashes.Values.Distinct().Count());
        // other scores move the birth: the songs still find the old hash
        var moved = new SortedDictionary<int, Current> { [5] = currents[0] with { Born = "2020-01-01", Place = new Vec3(0, 0, 0) } };
        Assert.Equal(hashes[0], CurrentHashes.Name(moved, x => $"song {x}", store).Hashes[5]);
    }

    [Fact]
    public void Births_SkipPlaysAtTooCloseTimes()
    {
        Assert.Equal(new long[] { 10, 60, 500, 619 }, CurrentHashes.TooClose(new long[] { 10, 60, 180, 500, 619, 739 }).Order());
        long t0 = 1_300_060_800;
        var plays = Enumerable.Range(0, 200).Select(i => new RiverEvent(t0 + i, new Vec3(0.6, 0.5, -0.4), 1, 0)).ToList();       // an import
        for (int d = 100; d < 160; d++)
            for (int k = 0; k < 20; k++) plays.Add(new RiverEvent(t0 + d * 86400L + k * 600, new Vec3(0.6, 0.5, -0.4), 1, 0));
        var none = new Dictionary<string, double?>();
        var close = CurrentHashes.TooClose(plays.Select(p => p.Uts).ToList());
        Assert.Equal(t0 + 100 * 86400L, Assert.Single(RiverSeries.Build(plays, none, SeriesConfig.Fine, tooClose: close).Currents).Value.Plays[0]);
        Assert.Equal(t0, Assert.Single(RiverSeries.Build(plays, none, SeriesConfig.Fine).Currents).Value.Plays[0]);
    }

    [Fact]
    public void Hash_HoldsTheFirstPlay_AndNeverReadsAsAColour()
    {
        for (long uts = 1_100_000_000; uts < 2_000_000_000; uts += 12_345_678)
        {
            Assert.Equal(uts, CurrentHashes.FirstPlay(CurrentHashes.HashOf(uts)));
            var hash = CurrentHashes.Make(Enumerable.Range(0, 100).Select(i => uts + i), new HashSet<string> { CurrentHashes.HashOf(uts) });
            Assert.NotEqual(uts, CurrentHashes.FirstPlay(hash));
            Assert.Contains(hash, c => c > 'F');
        }
    }
}
