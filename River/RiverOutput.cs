namespace Moodwave.River;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using Moodwave.Tools;

/// <summary>
/// Writes the River's data in the same JSON shape as the Python build (steps, ranks, steps_m, ranks_m, albums,
/// meta), so scripts/river/river.html draws it unchanged, and builds the page from that template.
/// </summary>
public static class RiverOutput
{
    public sealed record Series(List<StepOut> Steps, List<(int Hill, double Rank)> HillRanks, List<(string Stream, double Rank)> StreamRanks,
                                Dictionary<int, List<PondRun>> Ponds, Dictionary<int, List<PondRun>> Loops);

    public static string Json(RiverInput input, Series fine, Series monthly, string baseline, SortedDictionary<int, string> currents)
    {
        using var ms = new MemoryStream();
        using (var w = new Utf8JsonWriter(ms, new JsonWriterOptions { Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }))
        {
            w.WriteStartObject();
            w.WriteStartObject("meta");
            w.WriteStartObject("names");
            foreach (var (bits, names) in Sectors.Names)
            {
                w.WriteStartArray(bits);
                foreach (var n in names) w.WriteStringValue(n);
                w.WriteEndArray();
            }
            w.WriteEndObject();
            w.WriteString("baseline", baseline);
            w.WriteString("built", DateTime.UtcNow.ToString("yyyy-MM-dd'T'HH:mm'+00:00'"));
            w.WriteNumber("plays", input.Plays);
            w.WriteNumber("unmatched_plays", input.Unmatched);
            w.WriteString("engine", "River v2, C# (rendering-spec §2)");
            w.WriteEndObject();

            var used = new SortedSet<int>();
            foreach (var s in fine.Steps.Concat(monthly.Steps))
                foreach (var (_, hills) in s.Hills)
                    foreach (var h in hills)
                        foreach (var (strand, _) in h.Albums) used.Add(strand);
            w.WriteStartObject("albums");
            foreach (var i in used)
            {
                w.WriteStartArray(i.ToString());
                w.WriteStringValue(input.Strands[i]);
                w.WriteEndArray();
            }
            w.WriteEndObject();

            WriteSeries(w, "steps", "ranks", fine);
            WriteSeries(w, "steps_m", "ranks_m", monthly);
            WriteStepDown(w, input, fine, monthly, currents.Values.Select(h => FirstSong(input, h)).OfType<int>());
            w.WriteStartObject("currents");
            foreach (var (id, hash) in currents)
            {
                w.WriteStartArray(id.ToString());
                w.WriteStringValue(hash);
                if (FirstSong(input, hash) is { } song) w.WriteNumberValue(song); else w.WriteNullValue();
                w.WriteNumberValue(CurrentHashes.FirstPlay(hash));
                w.WriteEndArray();
            }
            w.WriteEndObject();
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(ms.ToArray());
    }

    /// <summary>The song a current began with: its hash holds the second of its first play.</summary>
    private static int? FirstSong(RiverInput input, string hash)
    {
        long uts = CurrentHashes.FirstPlay(hash);
        int at = input.Events.FindIndex(e => e.Uts == uts);
        return at < 0 ? null : input.Events[at].Song;
    }

    private const int PondSongs = 10;                      // songs named per pond

    /// <summary>The step down (rendering-spec §2.11): current → its songs → their ponds → a pond's songs and where it flows.</summary>
    private static void WriteStepDown(Utf8JsonWriter w, RiverInput input, Series fine, Series monthly, IEnumerable<int> firstSongs)
    {
        var shown = new SortedSet<int>(fine.Steps.Concat(monthly.Steps).SelectMany(s => s.Hills).SelectMany(g => g.Hills).SelectMany(h => h.Songs)
            .Concat(input.Loops.SelectMany(l => l.Songs.Take(PondSongs))));
        var top = input.Ponds.ConvertAll(p => p.Songs.OrderByDescending(x => input.SongPlays[x]).ThenBy(x => x).Take(PondSongs).ToList());
        w.WriteStartObject("songs");
        foreach (var x in new SortedSet<int>(shown.Concat(top.SelectMany(t => t)).Concat(firstSongs)))
        {
            w.WriteStartArray(x.ToString());
            w.WriteStringValue(input.Songs[x].Artist); w.WriteStringValue(input.Songs[x].Track);
            w.WriteEndArray();
        }
        w.WriteEndObject();
        w.WriteStartObject("song_ponds");
        foreach (var x in shown)
        {
            if (!input.SongPonds.TryGetValue(x, out var ponds)) continue;
            w.WriteStartArray(x.ToString());
            foreach (var p in ponds) w.WriteNumberValue(p);
            w.WriteEndArray();
        }
        w.WriteEndObject();
        w.WriteStartArray("ponds");
        for (int i = 0; i < input.Ponds.Count; i++)
        {
            w.WriteStartArray();
            w.WriteStringValue(input.Ponds[i].Name); w.WriteNumberValue(input.Ponds[i].Songs.Count);
            w.WriteNumberValue(input.Ponds[i].Songs.Count(input.Scored.Contains));
            w.WriteStartArray();
            foreach (var x in top[i]) w.WriteNumberValue(x);
            w.WriteEndArray();
            WriteRuns(w, fine.Ponds.GetValueOrDefault(i));
            WriteRuns(w, monthly.Ponds.GetValueOrDefault(i));
            w.WriteEndArray();
        }
        w.WriteEndArray();

        var pondIx = new Dictionary<string, int>(StringComparer.Ordinal);
        for (int i = 0; i < input.Ponds.Count; i++) pondIx[input.Ponds[i].Name] = i;
        w.WriteStartArray("loops");
        for (int i = 0; i < input.Loops.Count; i++)
        {
            var x = input.Loops[i];
            w.WriteStartArray();
            w.WriteStringValue(x.Started); w.WriteStringValue(x.Ended); w.WriteStringValue(x.Label);
            w.WriteNumberValue(x.Songs.Count); w.WriteNumberValue(x.Share);
            w.WriteStartArray();
            foreach (var p in x.Ponds) w.WriteNumberValue(pondIx[p]);
            w.WriteEndArray();
            w.WriteStartArray();
            foreach (var k in x.Songs.Take(PondSongs)) w.WriteNumberValue(k);
            w.WriteEndArray();
            WriteRuns(w, fine.Loops.GetValueOrDefault(i));
            WriteRuns(w, monthly.Loops.GetValueOrDefault(i));
            w.WriteEndArray();
        }
        w.WriteEndArray();
    }

    private static void WriteRuns(Utf8JsonWriter w, List<PondRun>? runs)
    {
        w.WriteStartArray();
        foreach (var run in runs ?? new())
        {
            w.WriteStartArray();
            w.WriteNumberValue(run.Hill); w.WriteNumberValue(run.First);
            w.WriteStartArray();
            foreach (var n in run.Plays) w.WriteNumberValue(n);
            w.WriteEndArray();
            w.WriteEndArray();
        }
        w.WriteEndArray();
    }

    private static void WriteVec(Utf8JsonWriter w, Vec3 v)
    {
        w.WriteStartArray(); w.WriteNumberValue(v.V); w.WriteNumberValue(v.E); w.WriteNumberValue(v.T); w.WriteEndArray();
    }

    private static void WriteSeries(Utf8JsonWriter w, string stepsName, string ranksName, Series s)
    {
        w.WriteStartArray(stepsName);
        foreach (var st in s.Steps)
        {
            w.WriteStartObject();
            w.WriteString("start", st.Start.ToString("yyyy-MM-dd"));
            w.WriteNumber("days", st.Days);
            if (st.Pause)
            {
                w.WriteBoolean("pause", true);
                w.WriteEndObject();
                continue;
            }
            w.WriteNumber("plays", st.Plays);
            if (st.Settle is { } settle) w.WriteNumber("settle", settle); else w.WriteNull("settle");
            w.WriteStartObject("streams");
            foreach (var (id, share, summit, name) in st.Streams)
            {
                w.WriteStartArray(id);
                w.WriteNumberValue(share); WriteVec(w, summit); w.WriteStringValue(name);
                w.WriteEndArray();
            }
            w.WriteEndObject();
            w.WriteStartObject("hills");
            foreach (var (id, hills) in st.Hills)
            {
                w.WriteStartArray(id);
                foreach (var (hill, plays, summit, albums, songs) in hills)
                {
                    w.WriteStartArray();
                    w.WriteNumberValue(hill); w.WriteNumberValue(plays); WriteVec(w, summit);
                    w.WriteStartArray();
                    foreach (var (strand, count) in albums) { w.WriteStartArray(); w.WriteNumberValue(strand); w.WriteNumberValue(count); w.WriteEndArray(); }
                    w.WriteEndArray();
                    w.WriteStartArray();
                    foreach (var x in songs) w.WriteNumberValue(x);
                    w.WriteEndArray();
                    w.WriteEndArray();
                }
                w.WriteEndArray();
            }
            w.WriteEndObject();
            if (st.Splits.Count > 0)
            {
                w.WriteStartObject("splits");
                foreach (var (key, strength, valley, mud) in st.Splits)
                {
                    w.WriteStartArray(key);
                    w.WriteNumberValue(strength); w.WriteNumberValue(valley); w.WriteNumberValue(mud);
                    w.WriteEndArray();
                }
                w.WriteEndObject();
            }
            w.WriteEndObject();
        }
        w.WriteEndArray();
        w.WriteStartObject(ranksName);
        w.WriteStartObject("h");
        foreach (var (hill, rank) in s.HillRanks) w.WriteNumber(hill.ToString(), rank);
        w.WriteEndObject();
        w.WriteStartObject("s");
        foreach (var (stream, rank) in s.StreamRanks) w.WriteNumber(stream, rank);
        w.WriteEndObject();
        w.WriteEndObject();
    }

    /// <summary>The River page: the template with the data in place of its placeholder.</summary>
    public static string Page(string template, string json)
    {
        const string placeholder = "/*__DATA__*/null";
        int at = template.IndexOf(placeholder, StringComparison.Ordinal);
        if (at < 0) throw new InvalidDataException("River template without the data placeholder.");
        return string.Concat(template.AsSpan(0, at), json, template.AsSpan(at + placeholder.Length));
    }

    /// <summary>Everything in one go: input → both series → JSON and page.</summary>
    public static (string Json, Series Fine, Series Monthly) Build(RiverInput input, string baseline, string currentsPath)
    {
        (Series, SortedDictionary<int, Current>, Homes) Run(SeriesConfig cfg, Homes? homes)
        {
            var (steps, h, s, ponds, loops, currents, learned) = RiverSeries.Build(input.Events, input.MonthScore, cfg, input.SongPonds, input.SongLoops, homes, input.TooClose);
            return (new Series(steps, h, s, ponds, loops), currents, learned);
        }
        var (fine, all, homes) = Run(SeriesConfig.Fine, null);
        var (monthly, more, _) = Run(SeriesConfig.Monthly, homes);     // the same currents, seen through a wider window
        foreach (var (id, c) in more) all.TryAdd(id, c);
        var (hashes, store) = CurrentHashes.Name(all, x => Normalizer.BuildTrackKey(input.Songs[x].Artist, input.Songs[x].Track),
                                                 CurrentHashes.Load(currentsPath));
        CurrentHashes.Save(currentsPath, store);
        return (Json(input, fine, monthly, baseline, hashes), fine, monthly);
    }
}
