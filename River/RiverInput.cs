namespace Moodwave.River;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Moodwave.Scoring;
using Moodwave.Tools;

/// <summary>One scored play: when, where in the cube, and which album (strand) it was played from.</summary>
public readonly record struct RiverEvent(long Uts, Vec3 S, int Strand);

/// <summary>
/// The River's input (Python reference: build_epochs.py, "scored tracks" and the replay loop): every play looked up
/// in a scored baseline (track_vectors_merged.csv), albums as listened (strands, named in the hover), and the
/// settledness score per calendar month (rendering-spec §2.5).
/// </summary>
public sealed class RiverInput
{
    private const double Eps = 1e-6;
    private static readonly Regex Separators = new(
        @",\s+|\s+&\s+|\s+x\s+|\s+(?:feat\.?|ft\.?|featuring|with|vs\.?)\s+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>Scored plays (not 0/0/0, not unknown), in time order.</summary>
    public List<RiverEvent> Events { get; } = new();
    /// <summary>Album names as listened ("Artist — Album", or "Artist (no album)"), by strand id.</summary>
    public List<string> Strands { get; } = new();
    /// <summary>Settledness score per month ("2022-10"), null while there is no baseline yet.</summary>
    public Dictionary<string, double?> MonthScore { get; } = new(StringComparer.Ordinal);
    public int Plays { get; private set; }
    public int Unmatched { get; private set; }

    public static RiverInput Build(IReadOnlyList<ScrobbleRow> plays, string trackVectorsCsv)
    {
        var tracks = new Dictionary<string, Vec3>(StringComparer.Ordinal);
        foreach (var r in CsvTable.ReadFile(trackVectorsCsv))
            tracks[r["track_key"]] = new Vec3(Parse(r["v"]), Parse(r["e"]), Parse(r["t"]));

        var input = new RiverInput { Plays = plays.Count };
        var strandIx = new Dictionary<(string, string), int>();
        foreach (var p in plays)
        {
            if (!Lookup(tracks, p.Artist, p.Track, out var s))
            {
                input.Unmatched++;
                continue;
            }
            var key = (Normalizer.BuildArtistKey(p.Artist), string.IsNullOrEmpty(p.Album) ? "" : Normalizer.Normalize(p.Album));
            if (!strandIx.TryGetValue(key, out var strand))
            {
                strand = input.Strands.Count;
                strandIx[key] = strand;
                input.Strands.Add(string.IsNullOrEmpty(p.Album) ? $"{p.Artist} (no album)" : $"{p.Artist} — {p.Album}");
            }
            double r = Math.Sqrt(s.V * s.V + s.E * s.E + s.T * s.T);
            if (r <= Eps)
                continue;                                  // unscored (0/0/0): left out
            input.Events.Add(new RiverEvent(p.Uts, s, strand));
        }
        if (plays.Count > 0)
            input.Settle(plays);
        return input;
    }

    private static double Parse(string x) => double.Parse(x, NumberStyles.Float, CultureInfo.InvariantCulture);

    private static bool Lookup(Dictionary<string, Vec3> tracks, string artist, string track, out Vec3 s)
    {
        if (tracks.TryGetValue(Normalizer.BuildTrackKey(artist, track), out s))
            return true;
        var first = Separators.Split(artist)[0];
        return tracks.TryGetValue(Normalizer.BuildTrackKey(first, track), out s);
    }

    public static string MonthKey(long uts)
    {
        var d = DateTimeOffset.FromUnixTimeSeconds(uts).UtcDateTime;
        return $"{d.Year:D4}-{d.Month:D2}";
    }

    // ---- settledness (rendering-spec §2.5): per play, does the track come back within 30 days of its last play
    // (repeat), is it played for the first time ever (new), or does it return after a year or more (back)? Per month
    // the three shares are ranked against the 24 months BEFORE it (months with at least 100 plays); score 0..1 =
    // 0.4 rank(repeat) + 0.4 (1 - rank(new)) + 0.2 (1 - rank(back)); needs 12 months of baseline.
    private const long RepSeconds = 30L * 86400, BackSeconds = 365L * 86400;
    private const int SettleWindow = 24, SettleMinPlays = 100, SettleMinBase = 12;

    private void Settle(IReadOnlyList<ScrobbleRow> plays)
    {
        var flags = new Dictionary<string, int[]>(StringComparer.Ordinal);   // n, rep, new, back
        var last = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var p in plays)
        {
            var tk = Normalizer.BuildTrackKey(p.Artist, p.Track);
            var mk = MonthKey(p.Uts);
            if (!flags.TryGetValue(mk, out var c)) flags[mk] = c = new int[4];
            c[0]++;
            if (!last.TryGetValue(tk, out var prev)) c[2]++;
            else if (p.Uts - prev >= BackSeconds) c[3]++;
            else if (p.Uts - prev < RepSeconds) c[1]++;
            last[tk] = p.Uts;
        }

        // continuous calendar from the first to the last play (empty months stay in the series)
        var months = new List<string>();
        var first = DateTimeOffset.FromUnixTimeSeconds(plays[0].Uts).UtcDateTime;
        var lastDay = DateTimeOffset.FromUnixTimeSeconds(plays[^1].Uts).UtcDateTime;
        for (int y = first.Year, m = first.Month; (y, m).CompareTo((lastDay.Year, lastDay.Month)) <= 0;)
        {
            months.Add($"{y:D4}-{m:D2}");
            if (++m == 13) { y++; m = 1; }
        }
        var shares = new List<double[]?>();
        foreach (var k in months)
        {
            flags.TryGetValue(k, out var c);
            int n = c?[0] ?? 0;
            shares.Add(n >= SettleMinPlays ? new[] { (double)c![1] / n, (double)c[2] / n, (double)c[3] / n } : null);
        }
        static double Rank(double x, List<double> vals)
        {
            int below = 0, equal = 0;
            foreach (var v in vals) { if (v < x) below++; else if (v == x) equal++; }
            return (below + 0.5 * equal) / vals.Count;
        }
        for (int i = 0; i < months.Count; i++)
        {
            var sh = shares[i];
            if (sh is null)
                continue;                                  // not enough plays: no settledness at all
            var baseline = new List<double[]>();
            for (int j = Math.Max(0, i - SettleWindow); j < i; j++)
                if (shares[j] is { } b) baseline.Add(b);
            if (baseline.Count < SettleMinBase)
            {
                MonthScore[months[i]] = null;              // still learning
                continue;
            }
            List<double> Col(int a) => baseline.ConvertAll(b => b[a]);
            MonthScore[months[i]] = PyCompat.Round(0.4 * Rank(sh[0], Col(0)) + 0.4 * (1 - Rank(sh[1], Col(1)))
                                                   + 0.2 * (1 - Rank(sh[2], Col(2))), 3);
        }
    }
}
