namespace Moodwave.Tools;

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Data.Sqlite;
using Moodwave.Scoring;

/// <summary>
/// Loads the Discogs catalog from research's filtered subsets (Output/sources/discogs/):
/// masters_subset.sqlite (genres, styles, credited artists), artists_subset.sqlite (names,
/// variations, aliases; artists with masters) and album_matches.csv (library album → master).
/// Built by research/scripts/discogs/discogs_filter.py and discogs_match.py. In the app the same
/// data will come from the registry snapshot instead (docs/cloud-middle-layer.md §6.1).
/// </summary>
public static class DiscogsStore
{
    public const string MastersFile = "masters_subset.sqlite";
    public const string ArtistsFile = "artists_subset.sqlite";
    public const string MatchesFile = "album_matches.csv";

    public static bool Exists(string directory) =>
        File.Exists(Path.Combine(directory, MastersFile)) &&
        File.Exists(Path.Combine(directory, ArtistsFile)) &&
        File.Exists(Path.Combine(directory, MatchesFile));

    public static DiscogsCatalog Load(string directory)
    {
        var genres = new Dictionary<long, List<string>>();
        var styles = new Dictionary<long, List<string>>();
        var mainArtists = new List<(long, long)>();

        using (var m = Open(Path.Combine(directory, MastersFile)))
        {
            foreach (var (id, value) in Pairs(m, "SELECT id, genre FROM master_genres ORDER BY rowid;"))
                Add(genres, id, value);
            foreach (var (id, value) in Pairs(m, "SELECT id, style FROM master_styles ORDER BY id, position;"))
                Add(styles, id, value);
            using var cmd = m.CreateCommand();
            cmd.CommandText = "SELECT id, artist_id FROM master_artists WHERE position = 0 ORDER BY rowid;";
            using var r = cmd.ExecuteReader();
            while (r.Read())
                mainArtists.Add((r.GetInt64(0), r.GetInt64(1)));
        }

        var names = new List<(long, string, string)>();
        var withMasters = new List<long>();
        using (var a = Open(Path.Combine(directory, ArtistsFile)))
        {
            using (var cmd = a.CreateCommand())
            {
                cmd.CommandText = "SELECT artist_id, kind, name_key FROM names;";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                    names.Add((r.GetInt64(0), r.GetString(1), r.GetString(2)));
            }
            using (var cmd = a.CreateCommand())
            {
                cmd.CommandText = "SELECT artist_id FROM artist_master_count;";
                using var r = cmd.ExecuteReader();
                while (r.Read())
                    withMasters.Add(r.GetInt64(0));
            }
        }

        var matches = CsvTable.ReadFile(Path.Combine(directory, MatchesFile))
            .Where(r => !string.IsNullOrWhiteSpace(r["master_id"]))
            .Select(r => (TagScoringRun.AlbumKey(r["artist"], r["album"]), long.Parse(r["master_id"])))
            .ToList();

        return new DiscogsCatalog(
            genres.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<string>)kv.Value),
            styles.ToDictionary(kv => kv.Key, kv => (IReadOnlyList<string>)kv.Value),
            mainArtists, matches, names, withMasters);
    }

    private static SqliteConnection Open(string path)
    {
        var c = new SqliteConnection($"Data Source={path};Mode=ReadOnly");
        c.Open();
        return c;
    }

    private static IEnumerable<(long, string)> Pairs(SqliteConnection c, string sql)
    {
        using var cmd = c.CreateCommand();
        cmd.CommandText = sql;
        using var r = cmd.ExecuteReader();
        while (r.Read())
        {
            if (!r.IsDBNull(1))
                yield return (r.GetInt64(0), r.GetString(1));
        }
    }

    private static void Add(Dictionary<long, List<string>> d, long id, string value)
    {
        if (!d.TryGetValue(id, out var list))
            d[id] = list = new List<string>();
        list.Add(value);
    }
}
