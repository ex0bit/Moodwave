namespace Moodwave.River;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;

/// <summary>
/// Writes the River's data in the same JSON shape as the Python build (steps, ranks, steps_m, ranks_m, albums,
/// meta), so scripts/river/river.html draws it unchanged, and builds the page from that template.
/// </summary>
public static class RiverOutput
{
    public sealed record Series(List<StepOut> Steps, List<(int Hill, double Rank)> HillRanks, List<(string Stream, double Rank)> StreamRanks);

    public static string Json(RiverInput input, Series fine, Series monthly, string baseline)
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
            w.WriteEndObject();
        }
        return Encoding.UTF8.GetString(ms.ToArray());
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
                foreach (var (hill, plays, summit, albums) in hills)
                {
                    w.WriteStartArray();
                    w.WriteNumberValue(hill); w.WriteNumberValue(plays); WriteVec(w, summit);
                    w.WriteStartArray();
                    foreach (var (strand, count) in albums) { w.WriteStartArray(); w.WriteNumberValue(strand); w.WriteNumberValue(count); w.WriteEndArray(); }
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
    public static (string Json, Series Fine, Series Monthly) Build(RiverInput input, string baseline)
    {
        Series Run(SeriesConfig cfg)
        {
            var (steps, h, s) = RiverSeries.Build(input.Events, input.MonthScore, cfg);
            return new Series(steps, h, s);
        }
        var fine = Run(SeriesConfig.Fine);
        var monthly = Run(SeriesConfig.Monthly);
        return (Json(input, fine, monthly, baseline), fine, monthly);
    }
}
