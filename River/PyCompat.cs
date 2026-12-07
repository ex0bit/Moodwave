namespace Moodwave.River;

using System;
using System.Collections.Generic;
using System.Numerics;

/// <summary>
/// Small helpers that behave exactly like the Python reference (scripts/river/build_epochs.py), so the C# River
/// gives the same readings, hill ids and numbers. Golden check: scripts/river/compare_csharp.py.
/// </summary>
public static class PyCompat
{
    /// <summary>Python's round(x, digits): round half to even on the exact binary value, then the nearest double.</summary>
    public static double Round(double x, int digits)
    {
        if (double.IsNaN(x) || double.IsInfinity(x) || x == 0)
            return x;
        long bits = BitConverter.DoubleToInt64Bits(x);
        bool negative = bits < 0;
        int exp = (int)((bits >> 52) & 0x7FF);
        long mantissa = bits & 0xFFFFFFFFFFFFFL;
        if (exp == 0) exp = 1; else mantissa |= 1L << 52;
        exp -= 1075;                                   // |x| = mantissa * 2^exp
        var scale = BigInteger.Pow(10, digits);
        var num = new BigInteger(mantissa) * scale;
        var den = BigInteger.One;
        if (exp >= 0) num <<= exp; else den <<= -exp;
        var q = BigInteger.DivRem(num, den, out var r);
        int cmp = (r * 2).CompareTo(den);
        if (cmp > 0 || (cmp == 0 && !q.IsEven)) q += 1;
        double result = (double)q / (double)scale;   // exact operands, one correctly rounded division
        return negative ? -result : result;
    }

    /// <summary>Squared distance, summed in Python's order.</summary>
    public static double D2(Vec3 a, Vec3 b)
    {
        double x = a.V - b.V, y = a.E - b.E, z = a.T - b.T;
        return x * x + y * y + z * z;
    }

    /// <summary>bisect.bisect_right on a sorted list.</summary>
    public static int BisectRight(List<long> sorted, long value)
    {
        int lo = 0, hi = sorted.Count;
        while (lo < hi) { int mid = (lo + hi) >> 1; if (value < sorted[mid]) hi = mid; else lo = mid + 1; }
        return lo;
    }

    /// <summary>bisect.bisect_left on a sorted list.</summary>
    public static int BisectLeft(List<long> sorted, long value)
    {
        int lo = 0, hi = sorted.Count;
        while (lo < hi) { int mid = (lo + hi) >> 1; if (sorted[mid] < value) lo = mid + 1; else hi = mid; }
        return lo;
    }

    /// <summary>Kolmogorov-Smirnov distance between two sets of play times: 0 = fully interleaved, 1 = one after the other.</summary>
    public static double KsDistance(List<long> a, List<long> b)
    {
        var ta = new List<long>(a); ta.Sort();
        var tb = new List<long>(b); tb.Sort();
        double best = double.NegativeInfinity;
        foreach (var list in new[] { ta, tb })
            foreach (var t in list)
            {
                double d = Math.Abs((double)BisectRight(ta, t) / ta.Count - (double)BisectRight(tb, t) / tb.Count);
                if (d > best) best = d;
            }
        return best;
    }

    /// <summary>Counter(items).most_common(k): by count, ties in order of first appearance.</summary>
    public static List<(int Key, int Count)> MostCommon(IEnumerable<int> items, int k)
    {
        var order = new List<int>();
        var count = new Dictionary<int, int>();
        foreach (var x in items)
        {
            if (count.TryGetValue(x, out var c)) count[x] = c + 1;
            else { count[x] = 1; order.Add(x); }
        }
        var list = new List<(int Key, int Count)>();
        foreach (var x in order) list.Add((x, count[x]));
        // stable sort by count, descending (List.Sort isn't stable: sort by (count desc, first appearance))
        var pos = new Dictionary<int, int>();
        for (int i = 0; i < order.Count; i++) pos[order[i]] = i;
        list.Sort((p, q) => p.Count != q.Count ? q.Count.CompareTo(p.Count) : pos[p.Key].CompareTo(pos[q.Key]));
        return list.Count > k ? list.GetRange(0, k) : list;
    }
}

/// <summary>A point in the V-E-T cube.</summary>
public readonly record struct Vec3(double V, double E, double T)
{
    public double this[int i] => i == 0 ? V : i == 1 ? E : T;
}
