namespace Moodwave.Tools;

using System;
using System.Collections.Generic;
using Microsoft.Data.Sqlite;
using Moodwave.Models;

public class ScrobbleStore : IListenStore
{
    private readonly string _connectionString;

    public ScrobbleStore(string dbPath)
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
            CREATE TABLE IF NOT EXISTS scrobbles (
                uts     INTEGER NOT NULL,
                artist  TEXT    NOT NULL,
                track   TEXT    NOT NULL,
                album   TEXT,
                PRIMARY KEY (uts, artist, track)
            );

            CREATE TABLE IF NOT EXISTS sync_state (
                key   TEXT PRIMARY KEY,
                value INTEGER NOT NULL
            );

            -- MusicBrainz IDs ListenBrainz mapped to a listen (filled by the ListenBrainz sync; may arrive later)
            CREATE TABLE IF NOT EXISTS listen_mbids (
                uts            INTEGER NOT NULL,
                artist         TEXT    NOT NULL,
                track          TEXT    NOT NULL,
                recording_msid TEXT,
                recording_mbid TEXT,
                release_mbid   TEXT,
                artist_mbids   TEXT,             -- ';'-separated
                PRIMARY KEY (uts, artist, track)
            );
        ";
        command.ExecuteNonQuery();
    }

    public (int InsertedCount, long? MinInsertedUts) UpsertBatchWithDetails(IEnumerable<Scrobble> scrobbles)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();

        int insertedCount = 0;
        long? minInsertedUts = null;

        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
            INSERT INTO scrobbles (uts, artist, track, album)
            VALUES (@uts, @artist, @track, @album)
            ON CONFLICT(uts, artist, track) DO NOTHING;
        ";

        var pUts = command.Parameters.Add("@uts", SqliteType.Integer);
        var pArtist = command.Parameters.Add("@artist", SqliteType.Text);
        var pTrack = command.Parameters.Add("@track", SqliteType.Text);
        var pAlbum = command.Parameters.Add("@album", SqliteType.Text);

        // SQLite changes() function allows checking if a row was actually inserted or modified/ignored
        using var changesCommand = connection.CreateCommand();
        changesCommand.Transaction = transaction;
        changesCommand.CommandText = "SELECT changes();";

        foreach (var scrobble in scrobbles)
        {
            pUts.Value = scrobble.Uts;
            pArtist.Value = scrobble.Artist;
            pTrack.Value = scrobble.Track;
            pAlbum.Value = scrobble.Album ?? (object)DBNull.Value;

            command.ExecuteNonQuery();

            long changes = Convert.ToInt64(changesCommand.ExecuteScalar() ?? 0);
            if (changes > 0)
            {
                insertedCount++;
                if (!minInsertedUts.HasValue || scrobble.Uts < minInsertedUts.Value)
                {
                    minInsertedUts = scrobble.Uts;
                }
            }
        }

        transaction.Commit();
        return (insertedCount, minInsertedUts);
    }

    public int CountInRange(long from, long end)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        // Mirrors Last.fm's window: from is inclusive, to is exclusive (verified 29 Nov 2026).
        command.CommandText = "SELECT COUNT(*) FROM scrobbles WHERE uts >= @from AND uts < @end";
        command.Parameters.AddWithValue("@from", from);
        command.Parameters.AddWithValue("@end", end);
        return Convert.ToInt32(command.ExecuteScalar() ?? 0);
    }

    /// <summary>All scrobbles, oldest first (input of the scorer: plays and dominant albums).</summary>
    public IReadOnlyList<Moodwave.Scoring.ScrobbleRow> GetAllChronological()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT uts, artist, album, track FROM scrobbles ORDER BY uts, artist, track;";

        var rows = new List<Moodwave.Scoring.ScrobbleRow>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
        {
            rows.Add(new Moodwave.Scoring.ScrobbleRow(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.IsDBNull(2) ? null : reader.GetString(2),
                reader.GetString(3)));
        }
        return rows;
    }

    /// <summary>Inputs of MainArtist.Map: plays per artist string, and the MusicBrainz artist credits per artist string.</summary>
    public (List<(string Artist, long Plays)> Plays, List<(string Artist, string Mbids, long Listens)> Mbids) GetMainArtistInputs()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        var plays = new List<(string, long)>();
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT artist, COUNT(*) FROM scrobbles GROUP BY artist;";
            using var r = cmd.ExecuteReader();
            while (r.Read())
                plays.Add((r.GetString(0), r.GetInt64(1)));
        }
        var mbids = new List<(string, string, long)>();
        using (var cmd = connection.CreateCommand())
        {
            cmd.CommandText = "SELECT artist, artist_mbids, COUNT(*) FROM listen_mbids WHERE artist_mbids IS NOT NULL GROUP BY artist, artist_mbids;";
            using var r = cmd.ExecuteReader();
            while (r.Read())
                mbids.Add((r.GetString(0), r.GetString(1), r.GetInt64(2)));
        }
        return (plays, mbids);
    }

    public long TotalCount()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT COUNT(*) FROM scrobbles;";
        return Convert.ToInt64(command.ExecuteScalar() ?? 0);
    }

    public (int Deleted, long? MinUts) DeleteMissingStrictlyInRange(long from, long to, ISet<(long Uts, string Artist, string Track)> keepKeys)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();

        // 1. Fetch candidate rows strictly inside boundaries: from < uts < to
        var candidates = new List<(long Uts, string Artist, string Track)>();
        using var selectCmd = connection.CreateCommand();
        selectCmd.Transaction = transaction;
        selectCmd.CommandText = "SELECT uts, artist, track FROM scrobbles WHERE uts > @from AND uts < @to;";
        selectCmd.Parameters.AddWithValue("@from", from);
        selectCmd.Parameters.AddWithValue("@to", to);

        using (var reader = selectCmd.ExecuteReader())
        {
            while (reader.Read())
            {
                candidates.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2)));
            }
        }

        // 2. Identify keys to delete (candidates not present in keepKeys)
        var toDelete = new List<(long Uts, string Artist, string Track)>();
        foreach (var candidate in candidates)
        {
            if (!keepKeys.Contains(candidate))
            {
                toDelete.Add(candidate);
            }
        }

        int deletedCount = 0;
        long? minDeletedUts = null;

        if (toDelete.Count > 0)
        {
            using var deleteCmd = connection.CreateCommand();
            deleteCmd.Transaction = transaction;
            deleteCmd.CommandText = "DELETE FROM scrobbles WHERE uts = @uts AND artist = @artist AND track = @track;";
            var pUts = deleteCmd.Parameters.Add("@uts", SqliteType.Integer);
            var pArtist = deleteCmd.Parameters.Add("@artist", SqliteType.Text);
            var pTrack = deleteCmd.Parameters.Add("@track", SqliteType.Text);

            foreach (var item in toDelete)
            {
                pUts.Value = item.Uts;
                pArtist.Value = item.Artist;
                pTrack.Value = item.Track;

                int affected = deleteCmd.ExecuteNonQuery();
                if (affected > 0)
                {
                    deletedCount++;
                    if (!minDeletedUts.HasValue || item.Uts < minDeletedUts.Value)
                    {
                        minDeletedUts = item.Uts;
                    }
                }
            }
        }

        transaction.Commit();
        return (deletedCount, minDeletedUts);
    }

    public long? MaxUts()
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT MAX(uts) FROM scrobbles;";
        var result = command.ExecuteScalar();
        return result is null || result == DBNull.Value ? null : Convert.ToInt64(result);
    }

    public void UpsertMappings(IEnumerable<ListenMapping> mappings)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = @"
            INSERT INTO listen_mbids (uts, artist, track, recording_msid, recording_mbid, release_mbid, artist_mbids)
            VALUES (@uts, @artist, @track, @msid, @rec, @rel, @art)
            ON CONFLICT(uts, artist, track) DO UPDATE SET
                recording_msid = COALESCE(excluded.recording_msid, recording_msid),
                recording_mbid = COALESCE(excluded.recording_mbid, recording_mbid),
                release_mbid   = COALESCE(excluded.release_mbid, release_mbid),
                artist_mbids   = COALESCE(excluded.artist_mbids, artist_mbids);
        ";
        var pUts = command.Parameters.Add("@uts", SqliteType.Integer);
        var pArtist = command.Parameters.Add("@artist", SqliteType.Text);
        var pTrack = command.Parameters.Add("@track", SqliteType.Text);
        var pMsid = command.Parameters.Add("@msid", SqliteType.Text);
        var pRec = command.Parameters.Add("@rec", SqliteType.Text);
        var pRel = command.Parameters.Add("@rel", SqliteType.Text);
        var pArt = command.Parameters.Add("@art", SqliteType.Text);
        foreach (var m in mappings)
        {
            pUts.Value = m.Uts;
            pArtist.Value = m.Artist;
            pTrack.Value = m.Track;
            pMsid.Value = m.RecordingMsid ?? (object)DBNull.Value;
            pRec.Value = m.RecordingMbid ?? (object)DBNull.Value;
            pRel.Value = m.ReleaseMbid ?? (object)DBNull.Value;
            pArt.Value = m.ArtistMbids ?? (object)DBNull.Value;
            command.ExecuteNonQuery();
        }
        transaction.Commit();
    }

    /// <summary>Keys of all scrobbles with from &lt; uts &lt; to.</summary>
    public IReadOnlyList<(long Uts, string Artist, string Track)> KeysStrictlyInRange(long from, long to)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT uts, artist, track FROM scrobbles WHERE uts > @from AND uts < @to;";
        command.Parameters.AddWithValue("@from", from);
        command.Parameters.AddWithValue("@to", to);
        var keys = new List<(long, string, string)>();
        using var reader = command.ExecuteReader();
        while (reader.Read())
            keys.Add((reader.GetInt64(0), reader.GetString(1), reader.GetString(2)));
        return keys;
    }

    public int DeleteKeys(IReadOnlyCollection<(long Uts, string Artist, string Track)> keys)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var transaction = connection.BeginTransaction();
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = "DELETE FROM scrobbles WHERE uts = @uts AND artist = @artist AND track = @track;";
        var pUts = command.Parameters.Add("@uts", SqliteType.Integer);
        var pArtist = command.Parameters.Add("@artist", SqliteType.Text);
        var pTrack = command.Parameters.Add("@track", SqliteType.Text);
        int deleted = 0;
        foreach (var (uts, artist, track) in keys)
        {
            pUts.Value = uts;
            pArtist.Value = artist;
            pTrack.Value = track;
            deleted += command.ExecuteNonQuery();
        }
        transaction.Commit();
        return deleted;
    }

    public long? GetState(string key)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT value FROM sync_state WHERE key = @key;";
        command.Parameters.AddWithValue("@key", key);

        var result = command.ExecuteScalar();
        if (result != null && result != DBNull.Value)
        {
            return Convert.ToInt64(result);
        }
        return null;
    }

    public void SetState(string key, long value)
    {
        using var connection = new SqliteConnection(_connectionString);
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = @"
            INSERT INTO sync_state (key, value) VALUES (@key, @value)
            ON CONFLICT(key) DO UPDATE SET value = excluded.value;
        ";
        command.Parameters.AddWithValue("@key", key);
        command.Parameters.AddWithValue("@value", value);
        command.ExecuteNonQuery();
    }
}