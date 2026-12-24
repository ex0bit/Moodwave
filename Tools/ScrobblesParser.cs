namespace Moodwave.Tools;

using System;
using System.Collections.Generic;
using System.Text.Json;
using Moodwave.Models;

public class ScrobblesParser
{
    public RecentTracksPage ParseRecentTracks(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        // Check for error response even on HTTP 200
        if (root.TryGetProperty("error", out var errorProp))
        {
            int errorCode = errorProp.GetInt32();
            string message = root.TryGetProperty("message", out var msgProp) ? msgProp.GetString() ?? "Unknown error" : "Unknown error";
            throw new LastFmApiException(errorCode, message);
        }

        var recentTracks = root.GetProperty("recenttracks");
        var attr = recentTracks.GetProperty("@attr");

        int page = ParseInt(attr, "page");
        int totalPages = ParseInt(attr, "totalPages");
        int total = ParseInt(attr, "total");

        var scrobbles = new List<Scrobble>();
        int skippedNowPlaying = 0;

        if (recentTracks.TryGetProperty("track", out var trackElement))
        {
            if (trackElement.ValueKind == JsonValueKind.Array)
            {
                foreach (var trackObj in trackElement.EnumerateArray())
                {
                    TryAddScrobble(trackObj, scrobbles, ref skippedNowPlaying);
                }
            }
            else if (trackElement.ValueKind == JsonValueKind.Object)
            {
                // Single object result edge case
                TryAddScrobble(trackElement, scrobbles, ref skippedNowPlaying);
            }
        }

        return new RecentTracksPage(page, totalPages, total, scrobbles, skippedNowPlaying);
    }

    public long ParsePlaycount(string userInfoJson)
    {
        using var doc = JsonDocument.Parse(userInfoJson);
        var root = doc.RootElement;

        if (root.TryGetProperty("error", out var errorProp))
        {
            int errorCode = errorProp.GetInt32();
            string message = root.TryGetProperty("message", out var msgProp) ? msgProp.GetString() ?? "Unknown error" : "Unknown error";
            throw new LastFmApiException(errorCode, message);
        }

        var user = root.GetProperty("user");
        var playcountProp = user.GetProperty("playcount");

        return playcountProp.ValueKind == JsonValueKind.Number 
            ? playcountProp.GetInt64() 
            : long.Parse(playcountProp.GetString() ?? "0");
    }

    private static void TryAddScrobble(JsonElement trackObj, List<Scrobble> scrobbles, ref int skippedNowPlaying)
    {
        // Skip entry if nowplaying is true
        if (trackObj.TryGetProperty("@attr", out var attrProp) && 
            attrProp.TryGetProperty("nowplaying", out var nowPlayingProp))
        {
            if (nowPlayingProp.ValueKind == JsonValueKind.True || 
                (nowPlayingProp.ValueKind == JsonValueKind.String && string.Equals(nowPlayingProp.GetString(), "true", StringComparison.OrdinalIgnoreCase)))
            {
                skippedNowPlaying++;
                return;
            }
        }

        // Skip entry without date
        if (!trackObj.TryGetProperty("date", out var dateProp) || !dateProp.TryGetProperty("uts", out var utsProp))
        {
            return;
        }

        long uts = utsProp.ValueKind == JsonValueKind.Number 
            ? utsProp.GetInt64() 
            : long.Parse(utsProp.GetString() ?? "0");

        string artist = string.Empty;
        if (trackObj.TryGetProperty("artist", out var artistProp))
        {
            if (artistProp.TryGetProperty("#text", out var artistText))
            {
                artist = artistText.GetString() ?? string.Empty;
            }
            else if (artistProp.ValueKind == JsonValueKind.String)
            {
                artist = artistProp.GetString() ?? string.Empty;
            }
        }

        string track = trackObj.TryGetProperty("name", out var nameProp) ? nameProp.GetString() ?? string.Empty : string.Empty;

        string? album = null;
        if (trackObj.TryGetProperty("album", out var albumProp))
        {
            if (albumProp.TryGetProperty("#text", out var albumText))
            {
                album = albumText.GetString();
            }
            else if (albumProp.ValueKind == JsonValueKind.String)
            {
                album = albumProp.GetString();
            }
        }

        if (string.IsNullOrWhiteSpace(album))
        {
            album = null;
        }

        scrobbles.Add(new Scrobble(uts, artist, track, album));
    }

    private static int ParseInt(JsonElement parent, string propertyName)
    {
        if (!parent.TryGetProperty(propertyName, out var prop))
        {
            return 0;
        }

        return prop.ValueKind == JsonValueKind.Number 
            ? prop.GetInt32() 
            : int.Parse(prop.GetString() ?? "0");
    }
}

public class LastFmApiException : Exception
{
    public int ErrorCode { get; }

    public LastFmApiException(int errorCode, string message) : base($"Last.fm Error {errorCode}: {message}")
    {
        ErrorCode = errorCode;
    }
}