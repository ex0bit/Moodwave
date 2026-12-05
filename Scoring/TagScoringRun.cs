namespace Moodwave.Scoring;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Moodwave.Models;
using Moodwave.Tools;

/// <summary>
/// Scores a whole scrobble history from the tag archive (community tags): plays per track, dominant album per track
/// (§2.2), one score per entity (cached), per-axis fallback and offset per track.
/// Pure: data comes in as scrobbles and a tag lookup, so it runs the same on the device, in the
/// builder and in tests. Mirrors main() of research/scripts/lexicon/reality_check_v2.py.
/// </summary>
public sealed class TagScoringRun
{
    private readonly TagScorer _scorer;
    private readonly VetResolver _resolver;

    public TagScoringRun(Lexicon lexicon, ScoringParameters? parameters = null)
    {
        _scorer = new TagScorer(lexicon, parameters);
        _resolver = new VetResolver(parameters);
    }

    public static string ArtistKey(string artist) => Normalizer.Normalize(artist);
    public static string AlbumKey(string artist, string album) => $"{Normalizer.Normalize(artist)}:::{Normalizer.Normalize(album)}";
    public static string TrackKey(string artist, string track) => $"{Normalizer.Normalize(artist)}:::{Normalizer.Normalize(track)}";

    /// <summary>
    /// Dominant album per track key: the album the track was scrobbled from most often; ties go
    /// to the album with the earliest scrobble of that track. Scrobbles must be in time order.
    /// Tracks never scrobbled with an album have no entry.
    /// </summary>
    public static Dictionary<string, string> DominantAlbums(IEnumerable<ScrobbleRow> chronological)
    {
        var counts = new Dictionary<string, Dictionary<string, (long Count, long FirstUts)>>(StringComparer.Ordinal);
        foreach (var s in chronological)
        {
            if (string.IsNullOrWhiteSpace(s.Album))
                continue;
            string tk = TrackKey(s.Artist, s.Track);
            string ak = AlbumKey(s.Artist, s.Album);
            if (!counts.TryGetValue(tk, out var perAlbum))
                counts[tk] = perAlbum = new Dictionary<string, (long, long)>(StringComparer.Ordinal);
            perAlbum[ak] = perAlbum.TryGetValue(ak, out var c) ? (c.Count + 1, c.FirstUts) : (1, s.Uts);
        }

        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (tk, perAlbum) in counts)
        {
            result[tk] = perAlbum
                .OrderByDescending(kv => kv.Value.Count)
                .ThenBy(kv => kv.Value.FirstUts)
                .First().Key;
        }
        return result;
    }

    /// <param name="chronological">All scrobbles, oldest first.</param>
    /// <param name="tagsFor">Stored tags of an entity (level, Norm v1 key), or null/empty if none.</param>
    /// <returns>One result per track key, most played first.</returns>
    public IReadOnlyList<ScoredTrack> Run(
        IReadOnlyList<ScrobbleRow> chronological,
        Func<TagLevel, string, IReadOnlyList<EntityTag>?> tagsFor)
    {
        var plays = new Dictionary<string, long>(StringComparer.Ordinal);
        var names = new Dictionary<string, (string Artist, string Track)>(StringComparer.Ordinal);
        foreach (var s in chronological)
        {
            string tk = TrackKey(s.Artist, s.Track);
            plays[tk] = plays.TryGetValue(tk, out var n) ? n + 1 : 1;
            names.TryAdd(tk, (s.Artist, s.Track));
        }

        var dominant = DominantAlbums(chronological);
        var cache = new Dictionary<(TagLevel, string), EntityScore?>();
        EntityScore? Entity(TagLevel level, string key)
        {
            if (!cache.TryGetValue((level, key), out var score))
                cache[(level, key)] = score = _scorer.Score(tagsFor(level, key));
            return score;
        }

        var results = new List<ScoredTrack>(plays.Count);
        foreach (var (tk, n) in plays.OrderByDescending(kv => kv.Value).ThenBy(kv => kv.Key, StringComparer.Ordinal))
        {
            var (artist, track) = names[tk];
            dominant.TryGetValue(tk, out var albumKey);
            var vector = _resolver.Resolve(
                Entity(TagLevel.Track, tk),
                albumKey is null ? null : Entity(TagLevel.Album, albumKey),
                Entity(TagLevel.Artist, ArtistKey(artist)));
            results.Add(new ScoredTrack(tk, artist, track, n, albumKey, vector));
        }
        return results;
    }

    /// <summary>
    /// Writes the results in the column layout of research's track_vectors_v2.csv, so
    /// research/scripts/pipeline/compare_csharp.py can diff both implementations.
    /// </summary>
    public static void WriteCsv(string path, IEnumerable<ScoredTrack> tracks)
    {
        static string Src(ScoreSource s) => s switch
        {
            ScoreSource.Track => "track",
            ScoreSource.AlbumBlend => "album_blend",
            ScoreSource.Album => "album",
            ScoreSource.Artist => "artist",
            _ => "none"
        };
        static string Num(double d) => d.ToString("0.0000", CultureInfo.InvariantCulture);
        static string Field(string s) => s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? $"\"{s.Replace("\"", "\"\"")}\"" : s;

        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        using var w = new StreamWriter(path, false, new UTF8Encoding(false));
        w.NewLine = "\n";
        w.WriteLine("track_key,artist,track,plays,v,e,t,src_v,src_e,src_t,dominant_album,e_raw");
        foreach (var t in tracks)
        {
            var v = t.Vector;
            w.WriteLine(string.Join(",",
                Field(t.TrackKey), Field(t.Artist), Field(t.Track), t.Plays.ToString(CultureInfo.InvariantCulture),
                Num(v.Value.V), Num(v.Value.E), Num(v.Value.T),
                Src(v.Source.V), Src(v.Source.E), Src(v.Source.T),
                Field(t.DominantAlbumKey ?? ""), Num(v.RawEnergy)));
        }
    }
}
