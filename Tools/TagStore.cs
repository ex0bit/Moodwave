namespace Moodwave.Tools;

using System;
using System.IO;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using Moodwave.Models;

/// <summary>
/// Stores raw (normalized) Last.fm tags per entity in scrobbles.db, next to the scrobbles.
/// tag_fetch    : one row per entity and level: last fetch status and time
/// entity_tags  : the tags with their Last.fm weights
/// Tags are stored without interpretation.
/// </summary>
public class TagStore
{
    private readonly string _connectionString;

    public TagStore(string dbPath)
    {
        _connectionString = $"Data Source={dbPath}";
        InitializeDatabase();
    }

    private void InitializeDatabase()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = @"
            CREATE TABLE IF NOT EXISTS tag_fetch (
                level        TEXT    NOT NULL,   -- artist | album | track
                key          TEXT    NOT NULL,   -- Norm v1 key
                status       TEXT    NOT NULL,   -- ok | empty | notfound | error
                error_code   INTEGER,
                fetched_at   INTEGER NOT NULL,   -- unix seconds
                norm_version INTEGER NOT NULL,
                PRIMARY KEY (level, key)
            );

            CREATE TABLE IF NOT EXISTS entity_tags (
                level  TEXT    NOT NULL,
                key    TEXT    NOT NULL,
                tag    TEXT    NOT NULL,         -- Norm v1 normalized tag name
                weight INTEGER NOT NULL,         -- Last.fm relative weight, 0..100
                PRIMARY KEY (level, key, tag)
            );
        ";
        command.ExecuteNonQuery();
    }

    public static string LevelName(TagLevel level) => level.ToString().ToLowerInvariant();

    private static string StatusName(TagFetchStatus status) => status.ToString().ToLowerInvariant();

    private static TagFetchStatus ParseStatus(string s) =>
        Enum.TryParse<TagFetchStatus>(s, ignoreCase: true, out var status) ? status : TagFetchStatus.Error;

    /// <summary>Play counts per (artist, album, track) from the scrobbles table.</summary>
    public IReadOnlyList<PlayRow> GetPlayRows()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT artist, album, track, COUNT(*) FROM scrobbles GROUP BY artist, album, track;";

        var rows = new List<PlayRow>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new PlayRow(
                reader.GetString(0),
                reader.IsDBNull(1) ? null : reader.GetString(1),
                reader.GetString(2),
                reader.GetInt64(3)));
        }
        return rows;
    }

    /// <summary>Last fetch state for every stored entity of a level, keyed by Norm v1 key.</summary>
    public Dictionary<string, TagFetchState> GetFetchStates(TagLevel level)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT key, status, fetched_at FROM tag_fetch WHERE level = @level;";
        command.Parameters.AddWithValue("@level", LevelName(level));

        var states = new Dictionary<string, TagFetchState>(StringComparer.Ordinal);
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            states[reader.GetString(0)] = new TagFetchState(ParseStatus(reader.GetString(1)), reader.GetInt64(2));
        }
        return states;
    }

    /// <summary>
    /// Saves one fetch result. Ok/Empty/NotFound replace the stored tags; an Error only updates the
    /// status, so tags from an earlier successful fetch are never wiped by a temporary failure.
    /// </summary>
    public void Save(TagLevel level, string key, TagFetchResult result, long fetchedAt)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();
        string levelName = LevelName(level);

        using (var upsert = connection.CreateCommand())
        {
            upsert.Transaction = transaction;
            upsert.CommandText = @"
                INSERT INTO tag_fetch (level, key, status, error_code, fetched_at, norm_version)
                VALUES (@level, @key, @status, @code, @at, @norm)
                ON CONFLICT(level, key) DO UPDATE SET
                    status = excluded.status, error_code = excluded.error_code,
                    fetched_at = excluded.fetched_at, norm_version = excluded.norm_version;";
            upsert.Parameters.AddWithValue("@level", levelName);
            upsert.Parameters.AddWithValue("@key", key);
            upsert.Parameters.AddWithValue("@status", StatusName(result.Status));
            upsert.Parameters.AddWithValue("@code", (object?)result.ErrorCode ?? DBNull.Value);
            upsert.Parameters.AddWithValue("@at", fetchedAt);
            upsert.Parameters.AddWithValue("@norm", Normalizer.NormVersion);
            upsert.ExecuteNonQuery();
        }

        if (result.Status != TagFetchStatus.Error)
        {
            using (var delete = connection.CreateCommand())
            {
                delete.Transaction = transaction;
                delete.CommandText = "DELETE FROM entity_tags WHERE level = @level AND key = @key;";
                delete.Parameters.AddWithValue("@level", levelName);
                delete.Parameters.AddWithValue("@key", key);
                delete.ExecuteNonQuery();
            }

            using var insert = connection.CreateCommand();
            insert.Transaction = transaction;
            insert.CommandText = "INSERT INTO entity_tags (level, key, tag, weight) VALUES (@level, @key, @tag, @weight);";
            insert.Parameters.AddWithValue("@level", levelName);
            insert.Parameters.AddWithValue("@key", key);
            var pTag = insert.Parameters.Add("@tag", SqliteType.Text);
            var pWeight = insert.Parameters.Add("@weight", SqliteType.Integer);
            foreach (var tag in result.Tags)
            {
                pTag.Value = tag.Tag;
                pWeight.Value = tag.Weight;
                insert.ExecuteNonQuery();
            }
        }

        transaction.Commit();
    }

    /// <summary>Stored tags of one entity, strongest first (for the scorer).</summary>
    public IReadOnlyList<EntityTag> GetTags(TagLevel level, string key)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT tag, weight FROM entity_tags WHERE level = @level AND key = @key ORDER BY weight DESC, tag;";
        command.Parameters.AddWithValue("@level", LevelName(level));
        command.Parameters.AddWithValue("@key", key);

        var tags = new List<EntityTag>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            tags.Add(new EntityTag(reader.GetString(0), reader.GetInt32(1)));
        }
        return tags;
    }
}
