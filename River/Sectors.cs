namespace Moodwave.River;

using System;
using System.Collections.Generic;

/// <summary>
/// The 512 sectors and their names (rendering-spec §1): 8 bins of 0.25 per axis, sector = 64·iV + 8·iE + iT.
/// Inside its octant a sector has a step per axis from 1 (next to zero) to 4 (at the edge); the sum of the three
/// steps sets the tier: 3-4 inner, 11-12 outer, else core.
/// </summary>
public static class Sectors
{
    /// <summary>Octant bits V,E,T (1 = positive) → (inner, core, outer).</summary>
    public static readonly IReadOnlyList<(string Bits, string[] Names)> Names = new List<(string, string[])>
    {
        ("000", new[] { "Hazy Nostalgia", "Melancholic Nostalgia", "Sorrowful Nostalgia" }),
        ("001", new[] { "Enter The Void", "The Deep Void", "Beyond The Void" }),
        ("010", new[] { "Calm Catharsis", "Defiant Catharsis", "Relentless Catharsis" }),
        ("011", new[] { "Mellow Friction", "Anxious Friction", "Frantic Friction" }),
        ("100", new[] { "Vivid Serenity", "Cozy Serenity", "Velvet Serenity" }),
        ("101", new[] { "Bittersweet Euphoria", "Dreamy Euphoria", "Hypnotic Euphoria" }),
        ("110", new[] { "Cautious Adrenaline", "Candid Adrenaline", "Pure Adrenaline" }),
        ("111", new[] { "Reluctant Triumph", "Resonant Triumph", "Anthemic Triumph" }),
    };

    private static int Bin(double x) => Math.Min(7, Math.Max(0, (int)((x + 1.0) / 0.25)));

    public static int Sector(Vec3 s) => Bin(s.V) * 64 + Bin(s.E) * 8 + Bin(s.T);

    public static string SectorName(int q)
    {
        int[] idx = { q / 64, q / 8 % 8, q % 8 };
        string bits = "";
        int steps = 0;
        foreach (var i in idx)
        {
            bits += i >= 4 ? "1" : "0";
            steps += i >= 4 ? i - 3 : 4 - i;
        }
        foreach (var (b, names) in Names)
            if (b == bits)
                return names[steps <= 4 ? 0 : steps >= 11 ? 2 : 1];
        throw new InvalidOperationException(bits);
    }
}
