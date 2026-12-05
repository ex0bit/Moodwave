namespace Moodwave.Tools;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Moodwave.Models;

/// <summary>
/// Parses artist.getTopTags / album.getTopTags / track.getTopTags responses.
/// Handles the Last.fm quirks documented in docs/reference/lastfm-api.md §2:
/// "tag" can be an array, a single object (one tag), empty, or missing; "count" can be a number,
/// a string, or missing; error 6 means "not found". Tag names are normalized with Norm v1 and
/// stored raw otherwise: interpreting them is the lexicon's job, so no filtering happens here.
/// </summary>
public class TagParser
{
    public TagFetchResult Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        if (root.TryGetProperty("error", out var errorProp))
        {
            int code = ReadInt(errorProp) ?? 0;
            return code == 6 ? TagFetchResult.NotFound : TagFetchResult.Failed(code);
        }

        if (!root.TryGetProperty("toptags", out var topTags) ||
            topTags.ValueKind != JsonValueKind.Object ||
            !topTags.TryGetProperty("tag", out var tagElement))
        {
            return TagFetchResult.Empty;
        }

        var items = new List<JsonElement>();
        if (tagElement.ValueKind == JsonValueKind.Array)
        {
            items.AddRange(tagElement.EnumerateArray());
        }
        else if (tagElement.ValueKind == JsonValueKind.Object)
        {
            items.Add(tagElement); // exactly one tag: Last.fm sends an object, not an array
        }

        // Normalize names; merge tags that become identical after normalization (keep the higher weight).
        var merged = new Dictionary<string, int>(StringComparer.Ordinal);
        var order = new List<string>();
        for (int rank = 0; rank < items.Count; rank++)
        {
            var item = items[rank];
            if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("name", out var nameProp))
                continue;

            string tag = Normalizer.Normalize(nameProp.ValueKind == JsonValueKind.String ? nameProp.GetString() : nameProp.ToString());
            if (tag.Length == 0)
                continue;

            int? count = item.TryGetProperty("count", out var countProp) ? ReadInt(countProp) : null;
            // Missing count (seen on artist tags): rank-based fallback, top tag = 100.
            int weight = Math.Clamp(count ?? Math.Max(1, 100 - 10 * rank), 0, 100);

            if (merged.TryGetValue(tag, out int existing))
            {
                merged[tag] = Math.Max(existing, weight);
            }
            else
            {
                merged[tag] = weight;
                order.Add(tag);
            }
        }

        if (merged.Count == 0)
            return TagFetchResult.Empty;

        var tags = order
            .Select(t => new EntityTag(t, merged[t]))
            .OrderByDescending(t => t.Weight) // stable: ties keep Last.fm's order
            .ToList();

        return new TagFetchResult(TagFetchStatus.Ok, tags);
    }

    private static int? ReadInt(JsonElement element)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Number:
                return element.TryGetInt32(out int i) ? i : (int)Math.Round(element.GetDouble());
            case JsonValueKind.String:
                string? s = element.GetString();
                if (int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out int si)) return si;
                if (double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out double sd)) return (int)Math.Round(sd);
                return null;
            default:
                return null;
        }
    }
}
