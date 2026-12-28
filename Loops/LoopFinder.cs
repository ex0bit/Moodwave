namespace Moodwave.Loops;

/// <summary>One loop: first play, index after the last one, the play that completed the first fourth lap, songs.</summary>
public sealed class Loop
{
    public int First, End, Noticed;
    public HashSet<int> Songs = new();
    public bool Open;                                      // the next lap could still come in time
    internal HashSet<int> Now = new();
}

/// <summary>
/// Loops by their definition (docs/loops-and-ponds.md; Python reference: scripts/loops/loops.py): four laps in which at least half of the
/// plays of a block of 25 to 100 plays come back. Counts plays only, needs nothing after the play it is asked at.
/// </summary>
public static class LoopFinder
{
    private static readonly int[] Blocks = { 25, 28, 32, 36, 41, 47, 54, 62, 71, 80, 90, 100 };
    private const int Back = 50, Laps = 4, Pace = 10, Silence = 5;
    private const double Same = 0.5;

    private sealed record Streak(int Size, int First, int[] Ends, HashSet<int> Songs);   // Ends: seed, then the laps

    public static List<Loop> Find(History h)
    {
        var live = new List<Loop>();
        var loops = new List<Loop>();
        foreach (var s in Streaks(h))
        {
            live.RemoveAll(x => x.End <= s.First);
            var near = live.FindAll(x => Common(s.Songs, x.Now) >= Same * Math.Min(s.Songs.Count, x.Now.Count));
            Loop x;
            if (near.Count > 0)
            {
                x = near[0];
                foreach (var y in near.Skip(1))            // a streak can join two loops
                {
                    x.Songs.UnionWith(y.Songs);
                    x.First = Math.Min(x.First, y.First);
                    x.End = Math.Max(x.End, y.End);
                    x.Noticed = Math.Min(x.Noticed, y.Noticed);
                    x.Open |= y.Open;
                    live.Remove(y);
                    loops.Remove(y);
                }
            }
            else
            {
                int start = s.First;
                while (!s.Songs.Contains(h.Song[start])) start++;
                x = new Loop { First = start, Noticed = s.Ends[^1] };
                live.Add(x);
                loops.Add(x);
            }
            x.End = Math.Max(x.End, s.Ends[^1]);
            x.Noticed = Math.Min(x.Noticed, s.Ends[^1]);
            x.Songs.UnionWith(s.Songs);
            x.Now = s.Songs;
            x.Open |= h.Song.Count <= s.Ends[^2] + (long)Pace * s.Size
                      && h.Uts[^1] - h.Uts[s.Ends[^1] - 1] <= Silence * UsualGap(h, s.Ends);
        }
        return loops.OrderBy(x => x.First).ThenBy(x => x.End).ToList();
    }

    private static int Common(HashSet<int> a, HashSet<int> b) => a.Count < b.Count ? a.Count(b.Contains) : b.Count(a.Contains);

    private static List<Streak> Streaks(History h)
    {
        var song = h.Song;
        int n = song.Count, songs = h.Names.Count;
        var found = new List<Streak>();
        int[] seed = new int[songs], count = new int[songs], often = new int[songs];
        foreach (int size in Blocks)
        {
            int longest = size * 3 / 2;
            for (int i = 0; i < n - size; i += Math.Max(1, size / 12))
            {
                for (int j = i; j < i + size; j++) seed[song[j]]++;
                var ends = new int[Laps + 1];
                ends[0] = i + size;
                int lap = 1;
                for (; lap <= Laps; lap++)
                {
                    long limit = Math.Min(n, (lap <= 2 ? ends[0] : ends[lap - 2]) + (long)Pace * size);
                    int s = ends[lap - 1], e = s, back = 0;
                    bool full = false;
                    while (e < limit && !full)
                    {
                        int k = song[e++];
                        if (seed[k] > 0 && count[k]++ < seed[k]) back++;
                        if (e - s > longest)
                        {
                            int q = song[s++];
                            if (seed[q] > 0 && count[q]-- <= seed[q]) back--;
                        }
                        full = 100 * back >= Back * size;
                    }
                    while (full)                           // leave out what isn't needed at the front
                    {
                        int q = song[s];
                        if (seed[q] > 0)
                        {
                            if (count[q] <= seed[q])
                            {
                                if (100 * (back - 1) < Back * size) break;
                                back--;
                            }
                            count[q]--;
                        }
                        s++;
                    }
                    for (int j = s; j < e; j++)
                    {
                        int k = song[j];
                        if (full && count[k] > 0) often[k]++;
                        count[k] = 0;
                    }
                    if (!full) break;
                    ends[lap] = e;
                }
                if (lap > Laps && !Silent(h, i, ends))
                {
                    var twice = new HashSet<int>();
                    for (int j = i; j < i + size; j++)
                        if (often[song[j]] >= 2) twice.Add(song[j]);
                    if (twice.Count > 0) found.Add(new Streak(size, i, ends, twice));
                }
                for (int j = i; j < i + size; j++) seed[song[j]] = often[song[j]] = 0;
            }
        }
        return found.OrderBy(x => x.First).ThenBy(x => x.Size).ToList();
    }

    /// <summary>Seconds between two laps: the median, at least a day.</summary>
    private static double UsualGap(History h, int[] ends)
    {
        var gaps = new long[ends.Length - 1];
        for (int i = 0; i < gaps.Length; i++) gaps[i] = h.Uts[ends[i + 1] - 1] - h.Uts[ends[i] - 1];
        Array.Sort(gaps);
        return Math.Max(86400, (gaps[(gaps.Length - 1) / 2] + gaps[gaps.Length / 2]) / 2.0);
    }

    private static bool Silent(History h, int first, int[] ends)
    {
        double longest = Silence * UsualGap(h, ends);
        for (int j = first + 1; j < ends[^1]; j++)
            if (h.Uts[j] - h.Uts[j - 1] > longest) return true;
        return false;
    }

    /// <summary>album: 80 % of the songs from one album; playlist: 90 % of the songs are followed by their usual next one;
    /// pool: anything else.</summary>
    public static string Label(History h, Loop loop)
    {
        var albums = loop.Songs.Where(k => h.Albums[k].Album.Length > 0).GroupBy(k => h.Albums[k]).Select(g => g.Count());
        if (albums.DefaultIfEmpty(0).Max() >= 0.8 * loop.Songs.Count) return "album";
        var next = new Dictionary<int, Dictionary<int, int>>();
        int last = -1;
        for (int i = loop.First; i < loop.End; i++)
        {
            if (!loop.Songs.Contains(h.Song[i])) continue;
            if (last >= 0 && h.Session[last] == h.Session[i] && h.Song[last] != h.Song[i])
            {
                if (!next.TryGetValue(h.Song[last], out var c)) next[h.Song[last]] = c = new();
                c[h.Song[i]] = c.GetValueOrDefault(h.Song[i]) + 1;
            }
            last = i;
        }
        var known = next.Values.Where(c => c.Values.Sum() >= 3).ToList();
        int total = known.Sum(c => c.Values.Sum());
        return total >= 10 && known.Sum(c => c.Values.Max()) >= 0.9 * total ? "playlist" : "pool";
    }
}
