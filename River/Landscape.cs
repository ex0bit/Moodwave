namespace Moodwave.River;

using System;
using System.Collections.Generic;
using Moodwave.Scoring;

/// <summary>A hill of one window: its summit, the density there, and the plays that belong to it.</summary>
public sealed class Hill
{
    public required Vec3 Summit { get; init; }
    public required double Peak { get; init; }
    public List<RiverEvent> Events { get; } = new();
}

/// <summary>
/// The music of one window as a landscape over the cube (rendering-spec §2.2). Every play is a small Gaussian cloud
/// at its point (rounded to 0.01); width h = mean axis SD × n^(-1/7), at least 0.05. Hilltops by quick shift (each
/// point steps to the nearest denser point within 2h); a hill needs HillMin of the plays, smaller ones join the big
/// hill they are best connected to; hills whose valley stays at Merge or more are one stream.
/// Sums are compensated like Python's sum() (3.12+, PreciseSum), so results match the reference.
/// </summary>
public sealed class Landscape
{
    public const double HillMin = 0.10, Merge = 0.33;

    public double H { get; }
    /// <summary>Hills in order (key = index of the hilltop point).</summary>
    public List<(int Key, Hill Hill)> Hills { get; } = new();
    /// <summary>Streams as lists of hill keys.</summary>
    public List<List<int>> Streams { get; } = new();

    private readonly List<Vec3> _pts = new();
    private readonly List<int> _w = new();
    private readonly double[] _d;
    private readonly double _inv;
    private readonly Dictionary<(int, int), double> _valleyCache = new();

    public Landscape(IReadOnlyList<RiverEvent> window)
    {
        var index = new Dictionary<Vec3, int>();
        var pointOf = new int[window.Count];
        for (int e = 0; e < window.Count; e++)
        {
            var s = window[e].S;
            var q = new Vec3(PyCompat.Round(s.V, 2), PyCompat.Round(s.E, 2), PyCompat.Round(s.T, 2));
            if (!index.TryGetValue(q, out var i)) { i = _pts.Count; index[q] = i; _pts.Add(q); _w.Add(0); }
            _w[i]++;
            pointOf[e] = i;
        }
        int n = window.Count, P = _pts.Count;
        var mu = new double[3];
        var sd = new double[3];
        var terms = new double[P];
        for (int a = 0; a < 3; a++)
        {
            for (int i = 0; i < P; i++) terms[i] = _w[i] * _pts[i][a];
            mu[a] = PreciseSum.Of(terms) / n;
        }
        for (int a = 0; a < 3; a++)
        {
            for (int i = 0; i < P; i++) { double x = _pts[i][a] - mu[a]; terms[i] = _w[i] * (x * x); }
            sd[a] = Math.Sqrt(PreciseSum.Of(terms) / n);
        }
        H = Math.Max(0.05, (PreciseSum.Of(sd) / 3) * Math.Pow(n, -1.0 / 7));
        _inv = -1.0 / (2 * H * H);

        _d = new double[P];
        for (int i = 0; i < P; i++) _d[i] = Density(_pts[i]);

        // quick shift
        var parent = new int[P];
        double reach = (2 * H) * (2 * H);
        for (int i = 0; i < P; i++)
        {
            parent[i] = i;
            double best = double.PositiveInfinity;
            for (int j = 0; j < P; j++)
            {
                if (_d[j] > _d[i])
                {
                    double dd = PyCompat.D2(_pts[i], _pts[j]);
                    if (dd <= reach && dd < best) { best = dd; parent[i] = j; }
                }
            }
        }
        int Root(int i) { while (parent[i] != i) i = parent[i]; return i; }

        var basinOrder = new List<int>();
        var basin = new Dictionary<int, List<int>>();
        for (int i = 0; i < P; i++)
        {
            int r = Root(i);
            if (!basin.TryGetValue(r, out var list)) { basin[r] = list = new List<int>(); basinOrder.Add(r); }
            list.Add(i);
        }
        int Size(int m) { int t = 0; foreach (var i in basin[m]) t += _w[i]; return t; }
        var big = new List<int>();
        foreach (var m in basinOrder) if (Size(m) >= HillMin * n) big.Add(m);
        if (big.Count == 0)
        {
            int best = basinOrder[0];
            foreach (var m in basinOrder) if (Size(m) > Size(best)) best = m;
            big.Add(best);
        }
        var bigSet = new HashSet<int>(big);
        foreach (var m in basinOrder.ToArray())
        {
            if (bigSet.Contains(m)) continue;
            int t = big[0];
            (double V, double D) bestKey = (Valley(m, t), -PyCompat.D2(_pts[m], _pts[t]));
            for (int b = 1; b < big.Count; b++)
            {
                var key = (Valley(m, big[b]), -PyCompat.D2(_pts[m], _pts[big[b]]));
                if (key.Item1 > bestKey.V || (key.Item1 == bestKey.V && key.Item2 > bestKey.D)) { bestKey = key; t = big[b]; }
            }
            basin[t].AddRange(basin[m]);
            basin.Remove(m);
            basinOrder.Remove(m);
        }

        // hills joined without a valley below Merge are one stream (union, strongest pairs first)
        var grp = new Dictionary<int, int>();
        foreach (var m in big) grp[m] = m;
        int G(int x) { while (grp[x] != x) x = grp[x]; return x; }
        var pairs = new List<(double V, int A, int B)>();
        for (int i = 0; i < big.Count; i++)
            for (int j = i + 1; j < big.Count; j++)
                pairs.Add((Valley(big[i], big[j]), big[i], big[j]));
        pairs.Sort((p, q) => q.CompareTo(p));          // Python: sorted(..., reverse=True) on (valley, a, b)
        foreach (var (v, a, b) in pairs)
            if (v >= Merge && G(a) != G(b))
                grp[G(b)] = G(a);

        var hillOfPoint = new int[P];
        foreach (var m in basinOrder)
            foreach (var i in basin[m]) hillOfPoint[i] = m;
        var hillByKey = new Dictionary<int, Hill>();
        foreach (var m in big)
        {
            var hill = new Hill { Summit = _pts[m], Peak = _d[m] };
            hillByKey[m] = hill;
            Hills.Add((m, hill));
        }
        for (int e = 0; e < window.Count; e++)
            hillByKey[hillOfPoint[pointOf[e]]].Events.Add(window[e]);

        var streamOf = new Dictionary<int, List<int>>();
        foreach (var m in big)
        {
            int r = G(m);
            if (!streamOf.TryGetValue(r, out var list)) { streamOf[r] = list = new List<int>(); Streams.Add(list); }
            list.Add(m);
        }
    }

    private double Density(Vec3 x)
    {
        var terms = new double[_pts.Count];
        for (int i = 0; i < _pts.Count; i++) terms[i] = _w[i] * Math.Exp(_inv * PyCompat.D2(x, _pts[i]));
        return PreciseSum.Of(terms);                   // Python's sum() (compensated since 3.12)
    }

    /// <summary>Lowest density on the straight line between two hilltops, over the lower summit's density (1 = no dip).</summary>
    public double Valley(int a, int b)
    {
        if (_valleyCache.TryGetValue((a, b), out var cached)) return cached;
        Vec3 qa = _pts[a], qb = _pts[b];
        double m = double.PositiveInfinity;
        for (int t = 1; t < 20; t++)
        {
            var x = new Vec3(qa.V + (qb.V - qa.V) * t / 20, qa.E + (qb.E - qa.E) * t / 20, qa.T + (qb.T - qa.T) * t / 20);
            double d = Density(x);
            if (d < m) m = d;
        }
        double v = m / Math.Min(_d[a], _d[b]);
        _valleyCache[(a, b)] = v;
        return v;
    }
}
