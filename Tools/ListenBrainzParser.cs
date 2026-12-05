namespace Moodwave.Tools;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Moodwave.Models;

/// <summary>Parses ListenBrainz API responses (listens, listen-count).</summary>
public class ListenBrainzParser
{
    /// <summary>
    /// GET /1/user/{user}/listens:
    /// {"payload":{"count":n,"user_id":"…","latest_listen_ts":…,"oldest_listen_ts":…,
    ///   "listens":[{"listened_at":…,"recording_msid":"…","track_metadata":{"artist_name":"…","track_name":"…",
    ///     "release_name":"…","additional_info":{…},"mbid_mapping":{"recording_mbid":"…","release_mbid":"…","artist_mbids":[…]}}}]}}
    /// Listens without artist or track name are skipped (ListenBrainz requires both, so this is defensive only).
    /// </summary>
    public ListensPage ParseListens(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var payload = Payload(doc.RootElement);

        var listens = new List<Scrobble>();
        var mappings = new List<ListenMapping>();
        if (payload.TryGetProperty("listens", out var arr) && arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var l in arr.EnumerateArray())
            {
                if (!l.TryGetProperty("listened_at", out var tsProp) || !TryGetLong(tsProp, out long uts))
                    continue;
                if (!l.TryGetProperty("track_metadata", out var md) || md.ValueKind != JsonValueKind.Object)
                    continue;
                string? artist = Str(md, "artist_name");
                string? track = Str(md, "track_name");
                if (string.IsNullOrWhiteSpace(artist) || string.IsNullOrWhiteSpace(track))
                    continue;
                string? album = Str(md, "release_name");
                listens.Add(new Scrobble(uts, artist, track, string.IsNullOrWhiteSpace(album) ? null : album));

                string? msid = Str(l, "recording_msid");
                string? recording = null, release = null, artists = null;
                if (md.TryGetProperty("mbid_mapping", out var map) && map.ValueKind == JsonValueKind.Object)
                {
                    recording = Str(map, "recording_mbid");
                    release = Str(map, "release_mbid");
                    if (map.TryGetProperty("artist_mbids", out var am) && am.ValueKind == JsonValueKind.Array)
                    {
                        var ids = am.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!).ToList();
                        artists = ids.Count > 0 ? string.Join(";", ids) : null;
                    }
                }
                if (msid is not null || recording is not null || release is not null || artists is not null)
                    mappings.Add(new ListenMapping(uts, artist, track, msid, recording, release, artists));
            }
        }

        long? oldest = payload.TryGetProperty("oldest_listen_ts", out var o) && TryGetLong(o, out long ov) ? ov : null;
        return new ListensPage(listens, mappings, oldest);
    }

    /// <summary>GET /1/user/{user}/listen-count: {"payload":{"count":104298}}.</summary>
    public long ParseListenCount(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var payload = Payload(doc.RootElement);
        if (payload.TryGetProperty("count", out var c) && TryGetLong(c, out long n))
            return n;
        throw new ListenBrainzApiException(0, "listen-count response without payload.count");
    }

    private static JsonElement Payload(JsonElement root)
    {
        if (root.TryGetProperty("error", out var err))
        {
            int code = root.TryGetProperty("code", out var c) && c.ValueKind == JsonValueKind.Number ? c.GetInt32() : 0;
            throw new ListenBrainzApiException(code, err.ValueKind == JsonValueKind.String ? err.GetString() ?? "" : err.ToString());
        }
        if (!root.TryGetProperty("payload", out var payload) || payload.ValueKind != JsonValueKind.Object)
            throw new ListenBrainzApiException(0, "response without payload");
        return payload;
    }

    private static string? Str(JsonElement obj, string name) =>
        obj.TryGetProperty(name, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() : null;

    private static bool TryGetLong(JsonElement e, out long value)
    {
        value = 0;
        return e.ValueKind switch
        {
            JsonValueKind.Number => e.TryGetInt64(out value),
            JsonValueKind.String => long.TryParse(e.GetString(), out value),
            _ => false
        };
    }
}

public class ListenBrainzApiException : Exception
{
    public int StatusCode { get; }

    public ListenBrainzApiException(int statusCode, string message) : base($"ListenBrainz {statusCode}: {message}")
    {
        StatusCode = statusCode;
    }
}
