namespace Moodwave.River;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Moodwave.Models;
using Moodwave.Tools;

/// <summary>One scored play: when, where in the cube, which album (strand) it was played from, and which song.</summary>
public readonly record struct RiverEvent(long Uts, Vec3 S, int Strand, int Song = 0);

/// <summary>A loop as the River shows it: dates, label, share of the plays in its time (percent), names of its ponds, songs.</summary>
public sealed record RiverLoop(string Started, string? Ended, string Label, int Share, List<string> Ponds, List<int> Songs);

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
    /// <summary>Songs by id: artist and track as first played.</summary>
    public List<(string Artist, string Track)> Songs { get; } = new();
    public List<int> SongPlays { get; } = new();
    /// <summary>Seconds too close to another play to be a birth (CurrentHashes.TooClose).</summary>
    public HashSet<long> TooClose { get; private set; } = new();
    public HashSet<int> Scored { get; } = new();
    /// <summary>Song ponds and loops, found by Loops/ and read from Output/work/loops.json. Empty without the file.</summary>
    public List<(string Name, List<int> Songs)> Ponds { get; } = new();
    public List<RiverLoop> Loops { get; } = new();
    /// <summary>song → (loop, first second, end)</summary>
    public Dictionary<int, List<(int Loop, long From, long To)>> SongLoops { get; } = new();
    /// <summary>song → its ponds</summary>
    public Dictionary<int, List<int>> SongPonds { get; } = new();
    /// <summary>Settledness score per month ("2022-10"), null while there is no baseline yet.</summary>
    public Dictionary<string, double?> MonthScore { get; } = new(StringComparer.Ordinal);
    public int Plays { get; private set; }
    public int Unmatched { get; private set; }

    public static RiverInput Build(IReadOnlyList<ScrobbleRow> plays, string trackVectorsCsv, string? pondsJson = null)
    {
        var tracks = new Dictionary<string, Vec3>(StringComparer.Ordinal);
        foreach (var r in CsvTable.ReadFile(trackVectorsCsv))
            tracks[r["track_key"]] = new Vec3(Parse(r["v"]), Parse(r["e"]), Parse(r["t"]));

        var input = new RiverInput { Plays = plays.Count };
        var strandIx = new Dictionary<(string, string), int>();
        var songIx = new Dictionary<string, int>(StringComparer.Ordinal);
        input.TooClose = CurrentHashes.TooClose(plays.Select(p => p.Uts).ToList());
        foreach (var p in plays)
        {
            var tk = Normalizer.BuildTrackKey(p.Artist, p.Track);
            if (!songIx.TryGetValue(tk, out var song))
            {
                songIx[tk] = song = input.Songs.Count;
                input.Songs.Add((p.Artist, p.Track));
                input.SongPlays.Add(0);
            }
            input.SongPlays[song]++;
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
            input.Scored.Add(song);
            input.Events.Add(new RiverEvent(p.Uts, s, strand, song));
        }
        if (File.Exists(pondsJson))
            input.ReadPonds(pondsJson, songIx);
        if (plays.Count > 0)
            input.Settle(plays);
        return input;
    }

    private void ReadPonds(string file, Dictionary<string, int> songIx)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(file));
        IEnumerable<int> Ids(JsonElement songs) => songs.EnumerateArray()
            .Select(x => songIx.GetValueOrDefault(Normalizer.BuildTrackKey(x.GetProperty("artist").GetString()!, x.GetProperty("track").GetString()!), -1)).Where(x => x >= 0);
        static long DayStart(string iso) =>                        // days start at 4:00
            new DateTimeOffset(DateTime.ParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture), TimeSpan.Zero).ToUnixTimeSeconds() + 4 * 3600;
        if (doc.RootElement.TryGetProperty("loops", out var loops))
            foreach (var x in loops.EnumerateArray())
            {
                string started = x.GetProperty("started").GetString()!;
                var ended = x.GetProperty("ended").GetString();
                var songs = Ids(x.GetProperty("songs")).Distinct().ToList();       // most played in it first
                foreach (var k in songs)
                {
                    if (!SongLoops.TryGetValue(k, out var list)) SongLoops[k] = list = new();
                    list.Add((Loops.Count, DayStart(started), ended is null ? long.MaxValue : DayStart(ended) + 86400));
                }
                Loops.Add(new RiverLoop(started, ended, x.GetProperty("label").GetString()!, x.GetProperty("share").GetInt32(),
                    x.GetProperty("ponds").EnumerateArray().Select(p => p.GetString()!).ToList(), songs));
            }
        if (!doc.RootElement.TryGetProperty("ponds", out var ponds)) return;
        foreach (var p in ponds.EnumerateArray())
        {
            var ids = new SortedSet<int>(Ids(p.GetProperty("songs")));
            foreach (var id in ids)
            {
                if (!SongPonds.TryGetValue(id, out var list)) SongPonds[id] = list = new();
                list.Add(Ponds.Count);
            }
            Ponds.Add((p.GetProperty("name").GetString()!, new List<int>(ids)));
        }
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
