namespace Moodwave.Scoring;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using Moodwave.Models;
using Moodwave.Tools;

/// <summary>One row of data/lexicon/energy_lanes_v2.csv / _v3.csv (see README-Lexicon.md).</summary>
public sealed record EnergyLane(
    string Family,
    double BoundLo,
    double BandLo,
    double BandHi,
    double BoundHi,
    double MapA,
    double MapB,
    double? NudgeK,
    double? NudgeOffset)
{
    /// <summary>Identity inside the band; beyond it a tanh knee that approaches (never reaches) the bound.</summary>
    public static double Knee(double e, double boundLo, double lo, double hi, double boundHi)
    {
        if (e > hi)
            return hi + (boundHi - hi) * Math.Tanh((e - hi) / (boundHi - hi));
        if (e < lo)
            return lo - (lo - boundLo) * Math.Tanh((lo - e) / (lo - boundLo));
        return e;
    }

    /// <summary>
    /// Eq. 3k: E1 = a·E + b; E2 = E1 + k·(A + offset) when the lane has a nudge and an arousal is known;
    /// E = knee(E2). Returns whether the nudge was applied.
    /// </summary>
    public (double Value, bool Nudged) Apply(double energy, double? arousal)
    {
        double e = MapA * energy + MapB;
        bool nudged = NudgeK is double k && k != 0 && arousal is not null;
        if (nudged)
            e += NudgeK!.Value * (arousal!.Value + (NudgeOffset ?? 0));
        return (Knee(e, BoundLo, BandLo, BandHi, BoundHi), nudged);
    }
}

/// <summary>AcousticBrainz high-level classifier probabilities of one recording.</summary>
public readonly record struct AcousticMood(double Party, double Aggressive, double Relaxed)
{
    /// <summary>Eq. 3i: A_acoustic = (party + aggressive)/2 − relaxed.</summary>
    public double Arousal => (Party + Aggressive) / 2 - Relaxed;
}

/// <summary>
/// Energy lanes v2/v3 (parametrics §1.7a, Eq. 3k). At the entity that supplied a track's energy, the energy-bearing
/// labels are summed per family (soft membership splits a tag; mood:* families are skipped); a family's weight goes to
/// its own lane, else to its prefix's umbrella lane, else to "no lane". The track's energy is the share-weighted blend
/// of each lane's result; the no-lane share keeps the raw energy.
/// Mirrors lane_shares(), knee(), apply_lane() in research/scripts/pipeline/merge_sources.py.
/// </summary>
public sealed class EnergyLanes
{
    /// <summary>Lanes for the research chain (tags + Discogs).</summary>
    public const string ResearchFile = "energy_lanes_v2.csv";
    /// <summary>Lanes for the product chain (Discogs only, refitted 4 Dec 2026).</summary>
    public const string ProductFile = "energy_lanes_v3.csv";

    private static readonly Dictionary<string, string> DefaultUmbrella = new(StringComparer.Ordinal)
    {
        ["guitar"] = "guitar:rock",
        ["hiphop"] = "hiphop:general"
    };

    private readonly Dictionary<string, EnergyLane> _byFamily;
    private readonly Dictionary<string, string> _umbrella;
    private readonly Lexicon _lexicon;

    public EnergyLanes(IReadOnlyList<EnergyLane> lanes, IReadOnlyDictionary<string, string> umbrellaFor, Lexicon lexicon)
    {
        Lanes = lanes;
        _byFamily = lanes.ToDictionary(l => l.Family, StringComparer.Ordinal);
        _umbrella = umbrellaFor.Count > 0
            ? umbrellaFor.ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.Ordinal)
            : new Dictionary<string, string>(DefaultUmbrella, StringComparer.Ordinal);
        _lexicon = lexicon;
    }

    public IReadOnlyList<EnergyLane> Lanes { get; }

    public EnergyLane this[string family] => _byFamily[family];

    public static EnergyLanes Load(Lexicon lexicon, string directory, string file = ResearchFile)
    {
        static double D(string s) => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);
        static double? Opt(IReadOnlyDictionary<string, string> r, string col) =>
            r.TryGetValue(col, out var s) && !string.IsNullOrWhiteSpace(s) ? D(s) : null;

        var rows = CsvTable.ReadFile(Path.Combine(directory, file));
        var lanes = rows.Select(r => new EnergyLane(
                r["family"], D(r["bound_lo"]), D(r["band_lo"]), D(r["band_hi"]), D(r["bound_hi"]),
                D(r["map_a"]), D(r["map_b"]), Opt(r, "nudge_k"), Opt(r, "nudge_offset")))
            .ToList();
        var umbrella = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var r in rows)
            if (r.TryGetValue("umbrella_for", out var u) && !string.IsNullOrWhiteSpace(u))
                umbrella[u] = r["family"];
        return new EnergyLanes(lanes, umbrella, lexicon);
    }

    /// <summary>
    /// Lane shares of an entity from its labels with weights (archived tags with their weights, or Discogs genres at
    /// 1/n and the first styles at the style weight). In first-seen order; the shares plus the no-lane share sum to 1.
    /// Empty: no energy-bearing labels.
    /// </summary>
    public IReadOnlyList<(EnergyLane Lane, double Share)> Shares(IEnumerable<(string Label, double Weight)> labels)
    {
        var laneW = new Dictionary<string, double>(StringComparer.Ordinal);
        var order = new List<string>();
        double total = 0.0;
        foreach (var (label, w) in labels)
        {
            if (!_lexicon.TryGetEntry(Normalizer.Normalize(label), out var c) || c.E == 0)
                continue;
            foreach (var (family, share) in Membership(c))
            {
                if (family.StartsWith("mood:", StringComparison.Ordinal))
                    continue;
                total += w * share;
                string? lane = _byFamily.ContainsKey(family) ? family
                    : _umbrella.TryGetValue(family.Split(':')[0], out var u) ? u : null;
                if (lane is null)
                    continue;
                if (!laneW.ContainsKey(lane))
                {
                    laneW[lane] = 0;
                    order.Add(lane);
                }
                laneW[lane] += w * share;
            }
        }
        if (total == 0)
            return Array.Empty<(EnergyLane, double)>();
        return order.Select(l => (_byFamily[l], laneW[l] / total)).ToList();
    }

    private static IEnumerable<(string Family, double Share)> Membership(TagCoefficients c)
    {
        yield return (c.Family, c.PrimaryWeight);
        if (!string.IsNullOrEmpty(c.SecondaryFamily))
            yield return (c.SecondaryFamily, 1.0 - c.PrimaryWeight);
    }

    /// <summary>
    /// The blended lane energy (merge_sources.py): Σ share·lane(E) + (1 − Σ share)·E. Also returns the lane with the
    /// largest share (ties: first seen), whether it holds more than half, and whether any lane applied its nudge.
    /// </summary>
    public static (double Value, EnergyLane Top, bool TopMajority, bool Nudged) Blend(
        IReadOnlyList<(EnergyLane Lane, double Share)> shares, double energy, double? arousal)
    {
        var top = shares[0];
        foreach (var s in shares)
            if (s.Share > top.Share)
                top = s;
        double e = 0.0;
        bool nudged = false;
        foreach (var (lane, share) in shares)
        {
            var (v, nd) = lane.Apply(energy, arousal);
            e += share * v;
            nudged |= nd;
        }
        double laneTotal = PreciseSum.Of(shares.Select(s => s.Share));   // Python's sum()
        return (e + (1.0 - laneTotal) * energy, top.Lane, top.Share > 0.5, nudged);
    }

    /// <summary>
    /// Album and artist arousal: play-weighted mean over the tracks that have AcousticBrainz data.
    /// </summary>
    public static (Dictionary<string, double> Album, Dictionary<string, double> Artist) EntityArousal(
        IEnumerable<ScoredTrack> tracks, IReadOnlyDictionary<string, AcousticMood> moods)
    {
        var album = new Dictionary<string, (double Sum, long Plays)>(StringComparer.Ordinal);
        var artist = new Dictionary<string, (double Sum, long Plays)>(StringComparer.Ordinal);
        foreach (var t in tracks)
        {
            if (!moods.TryGetValue(t.TrackKey, out var mood))
                continue;
            double a = mood.Arousal;
            if (!string.IsNullOrEmpty(t.DominantAlbumKey))
                Add(album, t.DominantAlbumKey, a, t.Plays);
            Add(artist, TagScoringRun.ArtistKey(t.Artist), a, t.Plays);
        }
        return (Mean(album), Mean(artist));

        static void Add(Dictionary<string, (double Sum, long Plays)> d, string key, double a, long n) =>
            d[key] = d.TryGetValue(key, out var v) ? (v.Sum + a * n, v.Plays + n) : (a * n, n);
        static Dictionary<string, double> Mean(Dictionary<string, (double Sum, long Plays)> d) =>
            d.Where(kv => kv.Value.Plays > 0).ToDictionary(kv => kv.Key, kv => kv.Value.Sum / kv.Value.Plays, StringComparer.Ordinal);
    }
}

/// <summary>One row of data/lexicon/album_overrides_v1.csv: the album's own values per axis (null = no override).</summary>
public sealed record AlbumOverride(double? V, double? E, double? T, string Source)
{
    public const string File = "album_overrides_v1.csv";

    public double? this[Axis axis] => axis switch { Axis.V => V, Axis.E => E, _ => T };

    /// <summary>album_key → override (parametrics §1.6; last step of the chain).</summary>
    public static Dictionary<string, AlbumOverride> Load(string path)
    {
        static double? Opt(IReadOnlyDictionary<string, string> r, string col) =>
            r.TryGetValue(col, out var s) && !string.IsNullOrWhiteSpace(s) ? double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture) : null;
        var d = new Dictionary<string, AlbumOverride>(StringComparer.Ordinal);
        foreach (var r in CsvTable.ReadFile(path))
            d[r["album_key"]] = new AlbumOverride(Opt(r, "v"), Opt(r, "e"), Opt(r, "t"), r["source"]);
        return d;
    }
}
