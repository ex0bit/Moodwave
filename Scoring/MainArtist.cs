namespace Moodwave.Scoring;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Moodwave.Tools;

/// <summary>
/// One main artist per play (mirrors research/scripts/common/library.py, main_artist_map).
/// Plays from ListenBrainz's Spotify import carry full credits ("HUGEL, SOLTO (FR)"); the tag archive knows
/// artists as they were scrobbled ("Hugel"). Per distinct artist string:
///   1. its key has artist tags                                   -> unchanged ("Earth, Wind &amp; Fire" stays whole)
///   2. the string names several artists (separator) and the MusicBrainz mapping does not list exactly one
///      artist MBID:
///        a. first name has artist tags                           -> that artist
///        b. first artist MBID belongs to a tagged single artist  -> that artist
///        c. first name is an artist already in the library       -> that artist (plays stay together)
///   3. otherwise                                                 -> unchanged
/// Strings without a separator are never remapped (the MBID mapping is sometimes wrong).
/// The target is the library's most-played spelling of that artist.
/// </summary>
public static class MainArtist
{
    public static readonly Regex Separators = new(
        @",\s+|\s+&\s+|\s+x\s+|\s+(?:feat\.?|ft\.?|featuring|with|vs\.?)\s+",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <param name="plays">Plays per artist string, in SQLite's GROUP BY order (ordinal).</param>
    /// <param name="mbids">Per artist string: artist_mbids value (';'-separated) → listens, in GROUP BY order.</param>
    /// <param name="tagged">Artist keys that have artist tags in the tag archive.</param>
    /// <returns>Only the artist strings that change, mapped to their main artist.</returns>
    public static Dictionary<string, string> Map(
        IReadOnlyList<(string Artist, long Plays)> plays,
        IReadOnlyList<(string Artist, string Mbids, long Listens)> mbids,
        IReadOnlySet<string> tagged)
    {
        static string Key(string a) => Normalizer.Normalize(a);

        // artist key -> most-played spelling (ties: first seen, like Counter.most_common)
        var display = new Dictionary<string, (string Spelling, long Plays)>(StringComparer.Ordinal);
        foreach (var (a, n) in plays)
        {
            string k = Key(a);
            if (!display.TryGetValue(k, out var best) || n > best.Plays)
                display[k] = (a, n);
        }

        // artist string -> its most frequent artist_mbids value
        var topMbids = new Dictionary<string, (string Mbids, long N)>(StringComparer.Ordinal);
        // single-artist MBID -> tagged artist key with most listens
        var byMbid = new Dictionary<string, Dictionary<string, long>>(StringComparer.Ordinal);
        var byMbidOrder = new Dictionary<string, List<string>>(StringComparer.Ordinal);
        foreach (var (a, m, n) in mbids)
        {
            if (!topMbids.TryGetValue(a, out var t) || n > t.N)
                topMbids[a] = (m, n);
            string k = Key(a);
            if (tagged.Contains(k) && !m.Contains(';'))
            {
                if (!byMbid.TryGetValue(m, out var counts))
                {
                    byMbid[m] = counts = new Dictionary<string, long>(StringComparer.Ordinal);
                    byMbidOrder[m] = new List<string>();
                }
                if (!counts.ContainsKey(k))
                {
                    counts[k] = 0;
                    byMbidOrder[m].Add(k);
                }
                counts[k] += n;
            }
        }

        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (a, _) in plays)
        {
            if (tagged.Contains(Key(a)))
                continue;
            string[] ids = topMbids.TryGetValue(a, out var tm) ? tm.Mbids.Split(';') : Array.Empty<string>();
            var parts = Separators.Split(a).Where(p => p.Trim().Length > 0).ToList();
            if (parts.Count < 2 || ids.Length == 1)
                continue;

            string? target = null;
            string first = Key(parts[0]);
            if (tagged.Contains(first))
                target = first;
            else if (ids.Length > 0 && byMbid.TryGetValue(ids[0], out var counts))
                target = byMbidOrder[ids[0]].OrderByDescending(k => counts[k]).First();   // stable: ties keep first seen
            else if (display.ContainsKey(first))
                target = first;

            if (target is not null)
                result[a] = display.TryGetValue(target, out var d) ? d.Spelling : parts[0];
        }
        return result;
    }
}
