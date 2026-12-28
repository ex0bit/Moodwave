namespace Moodwave.River;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

/// <summary>A current in Output/currents.json: its hash, where it was first seen and its most played songs.</summary>
public sealed record StoredCurrent([property: JsonPropertyName("hash")] string Hash, [property: JsonPropertyName("born")] string Born,
                                   [property: JsonPropertyName("place")] double[] Place, [property: JsonPropertyName("songs")] List<string> Songs);

/// <summary>
/// Hashes for the River's currents (rendering-spec §2.3; Python reference: scripts/river/currents.py): #K7M2QX, given once
/// and kept for life. A hash is the current's first play: its second, counted from 2002 and scrambled. FirstPlay turns it
/// back, so anyone who has a hash can read that date and time. When scores change, a current is recognised by its songs.
/// </summary>
public static class CurrentHashes
{
    private const string Letters = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ";     // 32 characters, without 0/O and 1/I
    private const long Start = 1009843200, Mask = (1L << 30) - 1, Mix = 0x2545F491, Unmix = 0x1B873593;     // 1 Jan 2002
    private const int SongCount = 20;                      // a current is known by its 20 most played songs ...
    private const double Share = 0.5;                      // ... and half must be the same

    private const long Apart = 120;                        // seconds between a birth and the plays around it

    /// <summary>Of all plays in order: the seconds less than 2 minutes from the play before or after. The song had no time
    /// to play (skips, imports, batches), so such a play is never a birth.</summary>
    public static HashSet<long> TooClose(IReadOnlyList<long> seconds)
    {
        var found = new HashSet<long>();
        for (int i = 1; i < seconds.Count; i++)
            if (seconds[i] - seconds[i - 1] < Apart) { found.Add(seconds[i - 1]); found.Add(seconds[i]); }
        return found;
    }

    public static string HashOf(long uts)
    {
        long x = ((uts - Start) & Mask) * (Mix & Mask) & Mask;
        x = (x ^ (x >> 15)) * (Unmix & Mask) & Mask;
        return string.Concat(Enumerable.Range(0, 6).Select(i => Letters[(int)(x >> (25 - 5 * i) & 31)]));
    }

    /// <summary>Back from the hash to the second of the first play.</summary>
    public static long FirstPlay(string hash)
    {
        long x = hash.Aggregate(0L, (n, c) => n * 32 + Letters.IndexOf(c));
        x = x * Inverse(Unmix & Mask) & Mask;
        return ((x ^ (x >> 15)) * Inverse(Mix & Mask) & Mask) + Start;
    }

    private static long Inverse(long odd)
    {
        long y = odd;                                      // right in the lowest 3 bits; every round doubles them
        for (int i = 0; i < 4; i++) y = y * (2 - odd * y & Mask) & Mask;
        return y;
    }

    /// <summary>The first play whose hash is free and doesn't read as a colour (#A3F29C).</summary>
    public static string Make(IEnumerable<long> plays, ISet<string> taken) =>
        plays.Select(HashOf).First(h => !taken.Contains(h) && h.Any(c => c > 'F'));

    public static (SortedDictionary<int, string> Hashes, List<StoredCurrent> Store) Name(
        SortedDictionary<int, Current> currents, Func<int, string> songKey, List<StoredCurrent> stored)
    {
        var found = new SortedDictionary<int, string>();
        var rows = new SortedDictionary<int, StoredCurrent>();
        foreach (var (i, c) in currents)
            rows[i] = new("", c.Born, new[] { c.Place.V, c.Place.E, c.Place.T }.Select(v => PyCompat.Round(v, 3) + 0.0).ToArray(),
                c.Songs.Select(s => (s.Value, Key: songKey(s.Key))).OrderByDescending(s => s.Value).ThenBy(s => s.Key, StringComparer.Ordinal)
                    .Take(SongCount).Select(s => s.Key).ToList());
        var byBirth = new Dictionary<(string, double, double, double), string>();
        foreach (var s in stored) byBirth[(s.Born, s.Place[0], s.Place[1], s.Place[2])] = s.Hash;
        foreach (var (i, r) in rows)
            if (byBirth.TryGetValue((r.Born, r.Place[0], r.Place[1], r.Place[2]), out var h)) found[i] = h;
        var used = found.Values.ToHashSet();
        var pairs = new List<(int Both, int Id, string Hash)>();
        foreach (var (i, r) in rows)
            foreach (var s in stored)
            {
                if (found.ContainsKey(i) || used.Contains(s.Hash)) continue;
                int both = r.Songs.Intersect(s.Songs).Count();
                if (both > 0 && both >= Share * Math.Min(r.Songs.Count, s.Songs.Count)) pairs.Add((both, i, s.Hash));
            }
        foreach (var (_, i, h) in pairs.OrderByDescending(p => p.Both).ThenBy(p => p.Id).ThenBy(p => p.Hash, StringComparer.Ordinal))
            if (!found.ContainsKey(i) && used.Add(h)) found[i] = h;
        var taken = stored.Select(s => s.Hash).ToHashSet();
        foreach (var i in rows.Keys)
            if (!found.ContainsKey(i)) taken.Add(found[i] = Make(currents[i].Plays, taken));
        var now = rows.ToDictionary(r => found[r.Key], r => r.Value with { Hash = found[r.Key] });
        // a hash that isn't in use now is kept too: its current may come back with the next scores
        var old = stored.Select(s => s.Hash).ToHashSet();
        return (found, stored.Select(s => now.GetValueOrDefault(s.Hash, s))
            .Concat(rows.Keys.Select(i => now[found[i]]).Where(r => !old.Contains(r.Hash))).ToList());
    }

    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, IndentSize = 1, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    public static List<StoredCurrent> Load(string path) =>
        File.Exists(path) ? JsonSerializer.Deserialize<List<StoredCurrent>>(File.ReadAllText(path))! : new();

    public static void Save(string path, List<StoredCurrent> store)
    {
        File.WriteAllText(path + ".part", JsonSerializer.Serialize(store, Options));
        File.Move(path + ".part", path, true);
    }
}
