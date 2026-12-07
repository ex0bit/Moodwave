namespace Moodwave.River;

using System;
using System.Collections.Generic;
using System.Linq;

/// <summary>How a series reads the history (rendering-spec §2.1).</summary>
public sealed record SeriesConfig(string Name, int StepDays, int[] WindowDays, int MinPlays)
{
    /// <summary>2 weeks every 2 days, widened to 3 / 4 weeks below 140 plays.</summary>
    public static readonly SeriesConfig Fine = new("steps", 2, new[] { 14, 21, 28 }, 140);
    /// <summary>Monthly: 6 weeks (4 weeks plus a week either side) every 7 days, at least 280 plays.</summary>
    public static readonly SeriesConfig Monthly = new("steps_m", 7, new[] { 42 }, 280);
}

/// <summary>One reading as written to the JSON.</summary>
public sealed class StepOut
{
    public required DateTime Start { get; init; }
    public required int Days { get; init; }
    public bool Pause { get; init; }
    public int Plays { get; init; }
    public double? Settle { get; init; }
    /// <summary>stream id → (share, main hill's summit, its sector name)</summary>
    public List<(string Id, double Share, Vec3 Summit, string Name)> Streams { get; } = new();
    /// <summary>stream id → hills: (hill id, plays, summit, top albums)</summary>
    public List<(string Id, List<(int Hill, int Plays, Vec3 Summit, List<(int Strand, int Count)> Albums)> Hills)> Hills { get; } = new();
    /// <summary>"a|b" → (strength, valley, mud)</summary>
    public List<(string Key, double Strength, double Valley, double Mud)> Splits { get; } = new();
}

/// <summary>
/// One series of River readings (rendering-spec §2.1-§2.4; Python reference: build_epochs.py, river_series):
/// a landscape per window, hill identities over time, the 2-week rule, stream ids handed on by music, splits by
/// valleys, and the ranks the build keeps (the drawing places hills itself).
/// </summary>
public static class RiverSeries
{
    public const double Clear = 0.10, ShareMin = 0.50, KsFull = 0.3, KsNone = 0.6;
    public const int SleepDays = 365, NewMinDays = 14, CellAlbums = 6;

    private sealed class Known
    {
        public Vec3 Summit;
        public HashSet<int> Albums = new();
        public int Last;
        public double T;
    }

    private sealed class RawStep
    {
        public DateTime Start;
        public int Days;
        public bool Pause;
        public int N;
        public Landscape? Land;
        public Dictionary<int, Hill> Hills = new();       // hill id → hill
        public List<List<int>> Streams = new();            // hill ids per stream
        public Dictionary<int, int> Mid = new();           // hill id → landscape key
        public List<string> Sids = new();
        public double Valley(int a, int b) => Land!.Valley(Mid[a], Mid[b]);
    }

    private static double Timestamp(DateTime t) => (t - DateTime.UnixEpoch).TotalSeconds;

    public static (List<StepOut> Steps, List<(int Hill, double Rank)> HillRanks, List<(string Stream, double Rank)> StreamRanks)
        Build(IReadOnlyList<RiverEvent> events, IReadOnlyDictionary<string, double?> monthScore, SeriesConfig cfg)
    {
        int newMin = Math.Max(2, (int)Math.Round((double)NewMinDays / cfg.StepDays, MidpointRounding.ToEven));
        var times = events.Select(e => e.Uts).ToList();
        List<RiverEvent> Window(double t0, double t1)
        {
            int a = PyCompat.BisectLeft(times, (long)Math.Ceiling(t0)), b = PyCompat.BisectLeft(times, (long)Math.Ceiling(t1));
            return events.Skip(a).Take(b - a).ToList();
        }

        // ---- readings and hill identities
        var raw = new List<RawStep>();
        var knownOrder = new List<int>();
        var known = new Dictionary<int, Known>();
        int nid = 0;
        var t = DateTimeOffset.FromUnixTimeSeconds(events[0].Uts).UtcDateTime.Date;
        var end = DateTimeOffset.FromUnixTimeSeconds(events[^1].Uts).UtcDateTime;
        for (int si = 0; t <= end; si++, t = t.AddDays(cfg.StepDays))
        {
            List<RiverEvent> W = new();
            int days = cfg.WindowDays[0];
            foreach (var d in cfg.WindowDays)
            {
                days = d;
                W = Window(Timestamp(t), Timestamp(t.AddDays(d)));
                if (W.Count >= cfg.MinPlays) break;
            }
            if (W.Count < cfg.MinPlays)
            {
                raw.Add(new RawStep { Start = t, Days = days, Pause = true });
                continue;
            }
            var land = new Landscape(W);
            double ts = Timestamp(t), reach = (2 * land.H) * (2 * land.H);
            var cand = new List<(double Score, double NegD2, int M, int Hid)>();
            foreach (var (m, hill) in land.Hills)
            {
                var alb = new Dictionary<int, int>();
                foreach (var e in hill.Events) alb[e.Strand] = alb.GetValueOrDefault(e.Strand) + 1;
                foreach (var hid in knownOrder)
                {
                    var k = known[hid];
                    if (ts - k.T > SleepDays * 86400.0) continue;
                    int inside = 0;
                    foreach (var (a, c) in alb) if (k.Albums.Contains(a)) inside += c;
                    double share = (double)inside / hill.Events.Count;
                    double d2 = PyCompat.D2(hill.Summit, k.Summit);
                    bool near = k.Last == si - 1 && d2 <= reach;
                    if (near || share >= ShareMin)
                        cand.Add((share + (near ? 1.0 : 0.0), -d2, m, hid));
                }
            }
            cand.Sort((p, q) => q.CompareTo(p));
            var usedM = new HashSet<int>(); var usedH = new HashSet<int>(); var ids = new Dictionary<int, int>();
            foreach (var (_, _, m, hid) in cand)
            {
                if (usedM.Contains(m) || usedH.Contains(hid)) continue;
                ids[m] = hid; usedM.Add(m); usedH.Add(hid);
            }
            var step = new RawStep { Start = t, Days = days, N = W.Count, Land = land };
            foreach (var (m, hill) in land.Hills)
            {
                if (!ids.ContainsKey(m)) ids[m] = nid++;
                int id = ids[m];
                if (!known.ContainsKey(id)) knownOrder.Add(id);
                known[id] = new Known { Summit = hill.Summit, Albums = hill.Events.Select(e => e.Strand).ToHashSet(), Last = si, T = ts };
                step.Hills[id] = hill;
                step.Mid[id] = m;
            }
            foreach (var g in land.Streams) step.Streams.Add(g.Select(m => ids[m]).ToList());
            raw.Add(step);
        }

        // ---- the 2-week rule for hills: a hill living fewer than newMin readings folds into its nearest established hill
        var life = new Dictionary<int, int>();
        foreach (var st in raw.Where(s => !s.Pause))
            foreach (var id in st.Hills.Keys) life[id] = life.GetValueOrDefault(id) + 1;
        foreach (var st in raw.Where(s => !s.Pause))
            foreach (var grp in st.Streams)
            {
                var est = grp.Where(x => life[x] >= newMin).ToList();
                foreach (var x in grp.Where(x => life[x] < newMin).ToList())
                {
                    if (est.Count == 0) continue;
                    int tgt = est[0];
                    double best = PyCompat.D2(st.Hills[x].Summit, st.Hills[tgt].Summit);
                    foreach (var y in est.Skip(1))
                    {
                        double d = PyCompat.D2(st.Hills[x].Summit, st.Hills[y].Summit);
                        if (d < best) { best = d; tgt = y; }
                    }
                    st.Hills[tgt].Events.AddRange(st.Hills[x].Events);
                    st.Hills.Remove(x);
                    grp.Remove(x);
                }
            }

        // ---- stream ids: every stream hands its id to the stream now holding most of its music; folds; again
        int sidNext = 0;
        void AssignSids()
        {
            var prevOf = new Dictionary<int, string>();
            foreach (var st in raw.Where(s => !s.Pause))
            {
                var massOrder = new List<(int I, string K)>();
                var mass = new Dictionary<(int, string), int>();
                for (int i = 0; i < st.Streams.Count; i++)
                    foreach (var x in st.Streams[i])
                        if (prevOf.TryGetValue(x, out var k))
                        {
                            if (!mass.ContainsKey((i, k))) { mass[(i, k)] = 0; massOrder.Add((i, k)); }
                            mass[(i, k)] += st.Hills[x].Events.Count;
                        }
                var ordered = massOrder.Select((key, pos) => (key, pos, v: mass[key]))
                                       .OrderByDescending(z => z.v).ThenBy(z => z.pos).ToList();   // stable, like Python
                var sids = new string?[st.Streams.Count];
                var used = new HashSet<string>();
                foreach (var z in ordered)
                    if (sids[z.key.I] is null && !used.Contains(z.key.K)) { sids[z.key.I] = z.key.K; used.Add(z.key.K); }
                for (int i = 0; i < sids.Length; i++) sids[i] ??= $"S{sidNext++}";
                st.Sids = sids.Select(s => s!).ToList();
                for (int i = 0; i < st.Streams.Count; i++)
                    foreach (var x in st.Streams[i]) prevOf[x] = st.Sids[i];
            }
        }
        int Mass(RawStep st, List<int> g) => g.Sum(x => st.Hills[x].Events.Count);
        for (int round = 0; round < 3; round++)
        {
            AssignSids();
            var slife = new Dictionary<string, int>();
            foreach (var st in raw.Where(s => !s.Pause))
                foreach (var k in st.Sids) slife[k] = slife.GetValueOrDefault(k) + 1;
            bool folded = false;
            foreach (var st in raw.Where(s => !s.Pause))
            {
                if (st.Streams.Count < 2) continue;
                var keep = Enumerable.Range(0, st.Streams.Count).Where(i => slife[st.Sids[i]] >= newMin).ToList();
                if (keep.Count == 0)
                {
                    int bi = 0;
                    for (int i = 1; i < st.Streams.Count; i++) if (Mass(st, st.Streams[i]) > Mass(st, st.Streams[bi])) bi = i;
                    keep.Add(bi);
                }
                foreach (var i in Enumerable.Range(0, st.Streams.Count).Where(i => !keep.Contains(i)).ToList())
                {
                    double Conn(int j) => st.Streams[i].SelectMany(a => st.Streams[j].Select(b => st.Valley(a, b))).Max();
                    int jb = keep[0]; double best = Conn(jb);
                    foreach (var j in keep.Skip(1)) { double c = Conn(j); if (c > best) { best = c; jb = j; } }
                    st.Streams[jb].AddRange(st.Streams[i]);
                    st.Streams[i] = new List<int>();
                    folded = true;
                }
                var keepIx = Enumerable.Range(0, st.Streams.Count).Where(i => st.Streams[i].Count > 0).ToList();
                st.Sids = keepIx.Select(i => st.Sids[i]).ToList();
                st.Streams = keepIx.Select(i => st.Streams[i]).ToList();
            }
            if (!folded) break;
        }
        AssignSids();

        // ---- ranks: a newcomer sits next to its nearest neighbour, then keeps its place
        var hillRank = new Dictionary<int, double>(); var hillOrder = new List<int>();
        var streamRank = new Dictionary<string, double>(); var streamOrder = new List<string>();
        void Place<TK>(Dictionary<TK, double> rank, List<TK> order, TK key, List<TK> others, TK? near) where TK : notnull
        {
            if (others.Count == 0) rank[key] = rank.Count;
            else
            {
                double r0 = rank[near!];
                var above = others.Select(o => rank[o]).Where(r => r > r0).ToList();
                rank[key] = above.Count > 0 ? (r0 + above.Min()) / 2 : r0 + 1.0;
            }
            order.Add(key);
        }
        TK? Nearest<TK>(List<TK> others, Func<TK, double> dist)
        {
            if (others.Count == 0) return default;
            TK best = others[0]; double bd = dist(best);
            foreach (var o in others.Skip(1)) { double d = dist(o); if (d < bd) { bd = d; best = o; } }
            return best;
        }
        foreach (var st in raw.Where(s => !s.Pause))
        {
            var main = new Dictionary<string, int>();
            for (int i = 0; i < st.Streams.Count; i++)
            {
                int bx = st.Streams[i][0];
                foreach (var x in st.Streams[i].Skip(1)) if (st.Hills[x].Events.Count > st.Hills[bx].Events.Count) bx = x;
                main[st.Sids[i]] = bx;
            }
            for (int i = 0; i < st.Streams.Count; i++)
            {
                var k = st.Sids[i];
                if (!streamRank.ContainsKey(k))
                {
                    var others = st.Sids.Where(o => streamRank.ContainsKey(o)).ToList();
                    var near = Nearest(others, o => PyCompat.D2(st.Hills[main[o]].Summit, st.Hills[main[k]].Summit));
                    Place(streamRank, streamOrder, k, others, near);
                }
                foreach (var x in st.Streams[i])
                    if (!hillRank.ContainsKey(x))
                    {
                        var others = st.Streams[i].Where(o => hillRank.ContainsKey(o)).ToList();
                        var near = Nearest(others, o => PyCompat.D2(st.Hills[o].Summit, st.Hills[x].Summit));
                        Place(hillRank, hillOrder, x, others, near);
                    }
            }
        }

        // ---- output: streams, hills with their top albums, splits by valleys (if played at the same time)
        var steps = new List<StepOut>();
        foreach (var st in raw)
        {
            if (st.Pause) { steps.Add(new StepOut { Start = st.Start, Days = st.Days, Pause = true }); continue; }
            var mid = st.Start.AddSeconds(st.Days / 2.0 * 86400);
            monthScore.TryGetValue($"{mid.Year:D4}-{mid.Month:D2}", out var settle);
            var rec = new StepOut { Start = st.Start, Days = st.Days, Plays = st.N, Settle = settle };
            var hillLists = new List<(string Id, List<int> Hills)>();
            for (int i = 0; i < st.Streams.Count; i++)
            {
                var grp = st.Streams[i];
                int total = Mass(st, grp);
                if (total == 0) continue;
                int mx = grp[0];
                foreach (var x in grp.Skip(1)) if (st.Hills[x].Events.Count > st.Hills[mx].Events.Count) mx = x;
                var summit = st.Hills[mx].Summit;
                rec.Streams.Add((st.Sids[i], PyCompat.Round((double)total / st.N, 4), R3(summit), Sectors.SectorName(Sectors.Sector(summit))));
                rec.Hills.Add((st.Sids[i], grp.Select(x => (x, st.Hills[x].Events.Count, R3(st.Hills[x].Summit),
                    PyCompat.MostCommon(st.Hills[x].Events.Select(e => e.Strand), CellAlbums))).ToList()));
                hillLists.Add((st.Sids[i], grp));
            }
            for (int i = 0; i < hillLists.Count; i++)
                for (int j = i + 1; j < hillLists.Count; j++)
                {
                    var A = hillLists[i].Hills; var B = hillLists[j].Hills;
                    double v = A.SelectMany(a => B.Select(b => st.Valley(a, b))).Max();
                    if (v >= Landscape.Merge) continue;
                    var ta = A.SelectMany(x => st.Hills[x].Events.Select(e => e.Uts)).ToList();
                    var tb = B.SelectMany(x => st.Hills[x].Events.Select(e => e.Uts)).ToList();
                    double tf = Math.Max(0.0, Math.Min(1.0, (KsNone - PyCompat.KsDistance(ta, tb)) / (KsNone - KsFull)));
                    if (tf <= 0) continue;
                    double mud = v < Clear ? 0.0 : (v - Clear) / (Landscape.Merge - Clear);
                    rec.Splits.Add(($"{hillLists[i].Id}|{hillLists[j].Id}",
                        PyCompat.Round(tf * (mud == 0 ? 1.0 : 0.3 + 0.7 * (1 - mud)), 3), PyCompat.Round(v, 3), PyCompat.Round(mud, 3)));
                }
            steps.Add(rec);
        }
        return (steps,
                hillOrder.Select(h => (h, PyCompat.Round(hillRank[h], 6))).ToList(),
                streamOrder.Select(s => (s, PyCompat.Round(streamRank[s], 6))).ToList());
    }

    private static Vec3 R3(Vec3 s) => new(PyCompat.Round(s.V, 3), PyCompat.Round(s.E, 3), PyCompat.Round(s.T, 3));
}
