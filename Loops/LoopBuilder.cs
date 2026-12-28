namespace Moodwave.Loops;

using System.Diagnostics;
using System.Text.Encodings.Web;
using System.Text.Json;
using Moodwave.Models;

/// <summary>Loops, song ponds and pond names of a listening history (docs/loops-and-ponds.md), written in the same shape as
/// scripts/loops/loops.py, the reference. Check: scripts/loops/compare_csharp.py.</summary>
public static class LoopBuilder
{
    private static readonly JsonSerializerOptions Options = new() { WriteIndented = true, IndentSize = 1, Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>Finds everything, writes it to <paramref name="output"/> and the names given to <paramref name="names"/>.
    /// The list of names can't be worked out again: never delete a library's pond_names.json.</summary>
    public static string Build(IEnumerable<ScrobbleRow> rows, Music music, string names, string output)
    {
        var history = new History(rows);
        if (history.Song.Count == 0) return "Loops: the history is empty.";
        var watch = Stopwatch.StartNew();
        var loops = LoopFinder.Find(history);
        var ponds = PondLearner.Learn(history);
        var store = PondNames.Load(names);
        var given = PondNames.Give(history, ponds, store, music);
        PondNames.Save(names, store);
        var named = ponds.Select((p, i) => (Name: given[i], p.Songs)).ToList();

        object Song(int k) => new { artist = history.Names[k].Artist, track = history.Names[k].Track };
        var result = new
        {
            loops = loops.Select(x =>
            {
                var plays = new Dictionary<int, int>();
                for (int i = x.First; i < x.End; i++)
                    if (x.Songs.Contains(history.Song[i])) plays[history.Song[i]] = plays.GetValueOrDefault(history.Song[i]) + 1;
                var songs = plays.ToList();
                songs.Sort((a, b) => a.Value != b.Value ? b.Value.CompareTo(a.Value) : history.CompareNames(a.Key, b.Key));
                int total = plays.Values.Sum();
                return new
                {
                    started = History.Iso(history.Day[x.First]), ended = x.Open ? null : History.Iso(history.Day[x.End - 1]),
                    noticed = History.Iso(history.Day[x.Noticed - 1]), label = LoopFinder.Label(history, x),
                    ponds = PondNames.Of(named, plays), plays = total,
                    share = (int)Math.Round(100.0 * total / (x.End - x.First), MidpointRounding.ToEven),
                    songs = songs.Select(s => new { artist = history.Names[s.Key].Artist, track = history.Names[s.Key].Track, plays = s.Value }),
                };
            }),
            ponds = named.Select(p => new { name = p.Name, songs = p.Songs.Order(Comparer<int>.Create(history.CompareNames)).Select(Song) }),
        };
        Directory.CreateDirectory(Path.GetDirectoryName(output)!);
        File.WriteAllText(output, JsonSerializer.Serialize(result, Options));
        return $"Loops: {loops.Count} loops, {ponds.Count} ponds in {history.Song.Count:N0} plays; {watch.Elapsed.TotalSeconds:F1} s -> {Path.GetFullPath(output)}";
    }
}
