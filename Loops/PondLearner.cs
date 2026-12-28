namespace Moodwave.Loops;

/// <summary>
/// Song ponds: songs played together on more days than chance explains (loops.py: learn_ponds, merge_ponds). Every song
/// has the group of songs it belongs with; groups that share half their songs are merged, so each pond exists once.
/// </summary>
public static class PondLearner
{
    private const int Size = 10, Near = 20, Relearn = 182, Year = 365;
    private const double Fdr = 0.01, Shared = 0.5, Keep = 0.2;

    private static readonly List<double> LogFact = new() { 0.0, 0.0 };

    private static double LogFactorial(int k)
    {
        while (LogFact.Count <= k) LogFact.Add(LogFact[^1] + Math.Log(LogFact.Count));
        return LogFact[k];
    }

    /// <summary>ln P(X >= k) for a Poisson variable with mean lam.</summary>
    private static double LogTail(int k, double lam)
    {
        if (k <= 0) return 0.0;
        double first = -lam + k * Math.Log(lam) - LogFactorial(k), total = 1.0, term = 1.0;
        for (int i = k; term > 1e-12 * total || i < lam;)
        {
            i++;
            term *= lam / i;
            total += term;
        }
        return Math.Min(0.0, first + Math.Log(total));
    }

    /// <summary>The newest ponds, updated every half year: (founder song, songs). Empty in the first year.</summary>
    public static List<(int Founder, HashSet<int> Songs)> Learn(History h)
    {
        if (h.Song.Count == 0 || h.Day[^1] < h.Day[0] + Year) return new();
        int due = h.Day[0] + Year;
        while (due + Relearn <= h.Day[^1]) due += Relearn;

        var pairs = new Dictionary<long, int>();
        var daysOf = new Dictionary<int, int>();
        var near = new Dictionary<int, double>();
        int active = 0;
        for (int i = 0, j; i < h.Song.Count && h.Day[i] < due; i = j)
        {
            for (j = i; j < h.Song.Count && h.Day[j] == h.Day[i];) j++;
            var seen = new HashSet<long>();
            for (int x = i; x < j; x++)
                for (int y = x + 1; y < Math.Min(j, x + Near + 1) && h.Session[y] == h.Session[x]; y++)
                    if (h.Song[x] != h.Song[y]) seen.Add(Pair(h.Song[x], h.Song[y]));
            foreach (var p in seen) pairs[p] = pairs.GetValueOrDefault(p) + 1;
            active++;
            foreach (var k in h.Song.GetRange(i, j - i).Distinct())
            {
                daysOf[k] = daysOf.GetValueOrDefault(k) + 1;
                near[k] = near.GetValueOrDefault(k) + Math.Min(1.0, 2.0 * Near / (j - i));
            }
        }

        var partners = new Dictionary<int, List<int>>();
        foreach (var (p, v) in pairs)
        {
            if (v < 2) continue;
            int a = (int)(p >> 32), b = (int)(p & 0xFFFFFFFF);
            Add(partners, a, b);
            Add(partners, b, a);
        }
        var own = new List<(int Song, HashSet<int> Pond)>();
        foreach (var (s, qs) in partners)
        {
            if (qs.Count < Size - 1) continue;
            double bar = Math.Log(Fdr * qs.Count / daysOf.Count);  // no member can be above this
            var cand = new List<(double P, int Song)>();
            foreach (int q in qs)
            {
                int v = pairs[Pair(s, q)];
                double lam = daysOf[q] * near[s] / active;
                if (-lam + v * Math.Log(lam) - LogFactorial(v) <= bar) cand.Add((LogTail(v, lam), q));
            }
            cand.Sort();
            int size = 0;
            for (int r = 1; r <= cand.Count; r++)
                if (cand[r - 1].P <= Math.Log(Fdr * r / daysOf.Count)) size = r;
            if (size >= Size - 1) own.Add((s, cand.Take(size).Select(c => c.Song).Append(s).ToHashSet()));
        }
        return Merge(own);
    }

    /// <summary>From the largest song pond down, each joins the founder it shares most with (at least half of its songs)
    /// or founds a new one. Then ponds that share at least half of the smaller one's songs are joined.</summary>
    private static List<(int, HashSet<int>)> Merge(List<(int Song, HashSet<int> Pond)> own)
    {
        var founders = new List<int>();
        var joined = new List<List<HashSet<int>>>();
        var where = new Dictionary<int, List<int>>();
        foreach (var (song, pond) in own.OrderByDescending(x => x.Pond.Count).ThenBy(x => x.Song))
        {
            var common = new Dictionary<int, int>();
            foreach (int k in pond)
                foreach (int f in where.GetValueOrDefault(k) ?? new()) common[f] = common.GetValueOrDefault(f) + 1;
            int best = -1;
            foreach (var (f, c) in common)
                if (best < 0 || c > common[best] || (c == common[best] && f < best)) best = f;
            if (best >= 0 && common[best] >= Shared * pond.Count)
                joined[best].Add(pond);
            else
            {
                foreach (int k in pond) Add(where, k, founders.Count);
                founders.Add(song);
                joined.Add(new() { pond });
            }
        }
        // then the ponds themselves: as long as two are alike, the most similar two become one, and its songs are counted again
        HashSet<int> Songs(List<HashSet<int>> group) => group.SelectMany(p => p).GroupBy(k => k)
            .Where(g => g.Count() >= Keep * group.Count).Select(g => g.Key).ToHashSet();
        var ponds = new SortedDictionary<int, HashSet<int>>();
        for (int f = 0; f < founders.Count; f++) ponds[f] = Songs(joined[f]);
        double Share(int a, int b) => (double)ponds[a].Count(ponds[b].Contains) / Math.Min(ponds[a].Count, ponds[b].Count);
        var alike = new Dictionary<(int A, int B), double>();
        void Compare(int a, int b)
        {
            double x = Share(a, b);
            if (x >= Shared) alike[(Math.Min(a, b), Math.Max(a, b))] = x;
        }
        for (int a = 0; a < founders.Count; a++)
            for (int b = a + 1; b < founders.Count; b++) Compare(a, b);
        while (alike.Count > 0)
        {
            var (a, b) = alike.OrderByDescending(x => x.Value).ThenBy(x => x.Key).First().Key;
            joined[a].AddRange(joined[b]);
            ponds[a] = Songs(joined[a]);
            ponds.Remove(b);
            foreach (var key in alike.Keys.Where(k => k.A == a || k.B == a || k.A == b || k.B == b).ToList()) alike.Remove(key);
            foreach (int c in ponds.Keys)
                if (c != a) Compare(a, c);
        }
        return ponds.Select(p => (founders[p.Key], p.Value)).ToList();
    }

    private static long Pair(int a, int b) => a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;

    private static void Add(Dictionary<int, List<int>> d, int key, int value)
    {
        if (!d.TryGetValue(key, out var list)) d[key] = list = new();
        list.Add(value);
    }
}
