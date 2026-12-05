namespace Moodwave.Tools;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Moodwave.Models;

/// <summary>Tuning for which entities get fetched and when they are refreshed.</summary>
public record TagSyncOptions
{
    /// <summary>Albums are fetched in play order until this share of all album-attributed plays is covered.</summary>
    public double AlbumPlayCoverage { get; init; } = 0.95;

    /// <summary>Track tags are rare on Last.fm (~5% of tracks); only fetch them for tracks played at least this often.</summary>
    public long TrackMinPlays { get; init; } = 10;

    /// <summary>Entities with tags are re-checked after this long.</summary>
    public TimeSpan RefreshOk { get; init; } = TimeSpan.FromDays(365);

    /// <summary>Entities without tags (empty / not found) are re-checked after this long.</summary>
    public TimeSpan RefreshEmpty { get; init; } = TimeSpan.FromDays(90);
}

/// <summary>
/// Fetches Last.fm tags for the listener's artists, albums and tracks and stores them in TagStore.
/// Order (docs/TODO.md, research 29 Nov 2026): artists first (fast, covers ~97% of plays), then the
/// albums carrying most plays (the real middle layer), then only frequently played tracks
/// (track tags exist for ~5% of tracks). Every result is saved immediately, so a cancelled or
/// interrupted run resumes where it stopped.
/// </summary>
public class TagSync
{
    private readonly LastFmClient _client;
    private readonly TagStore _store;
    private readonly TagParser _parser;
    private readonly TagSyncOptions _options;
    private readonly Func<DateTimeOffset> _clock;

    public TagSync(LastFmClient client, TagStore store, TagParser parser, TagSyncOptions? options = null, Func<DateTimeOffset>? clock = null)
    {
        _client = client;
        _store = store;
        _parser = parser;
        _options = options ?? new TagSyncOptions();
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
    }

    public static readonly TagLevel[] DefaultOrder = { TagLevel.Artist, TagLevel.Album, TagLevel.Track };

    public async Task<IReadOnlyList<TagSyncLevelResult>> RunAsync(
        IEnumerable<TagLevel> levels,
        IProgress<TagSyncProgress>? progress,
        CancellationToken ct)
    {
        var rows = _store.GetPlayRows();
        var results = new List<TagSyncLevelResult>();

        foreach (var level in levels)
        {
            var candidates = BuildCandidates(rows, level, _options);
            var states = _store.GetFetchStates(level);
            long now = _clock().ToUnixTimeSeconds();
            var due = candidates
                .Where(c => IsDue(states.TryGetValue(c.Key, out var s) ? s : null, now, _options))
                .ToList();

            int ok = 0, empty = 0, notFound = 0, errors = 0;
            progress?.Report(new TagSyncProgress(level, 0, due.Count, 0, 0, 0, 0));

            for (int i = 0; i < due.Count; i++)
            {
                ct.ThrowIfCancellationRequested();
                var candidate = due[i];

                var result = await FetchAsync(candidate, ct);
                _store.Save(level, candidate.Key, result, _clock().ToUnixTimeSeconds());

                switch (result.Status)
                {
                    case TagFetchStatus.Ok: ok++; break;
                    case TagFetchStatus.Empty: empty++; break;
                    case TagFetchStatus.NotFound: notFound++; break;
                    default: errors++; break;
                }
                progress?.Report(new TagSyncProgress(level, i + 1, due.Count, ok, empty, notFound, errors));
            }

            results.Add(new TagSyncLevelResult(level, candidates.Count, due.Count, ok, empty, notFound, errors));
        }

        return results;
    }

    /// <summary>
    /// Fetches tags for one entity. If Last.fm has nothing under the scrobbled spelling, retries once
    /// with the alias spelling (featured artists and packaging noise stripped, Norm v1 alias rules),
    /// e.g. "Parov Stelar feat. Anduze" -> "parov stelar". Results are stored under the primary key.
    /// </summary>
    private async Task<TagFetchResult> FetchAsync(TagCandidate c, CancellationToken ct)
    {
        var result = await FetchOnceAsync(c.Level, c.Artist, c.Name, ct);
        if (result.Status is not (TagFetchStatus.Empty or TagFetchStatus.NotFound))
            return result;

        string aliasArtist = Normalizer.NormalizeAlias(c.Artist, isArtist: true);
        string? aliasName = c.Name is null ? null : Normalizer.NormalizeAlias(c.Name, isArtist: false);
        bool artistChanged = aliasArtist.Length > 0 && aliasArtist != Normalizer.Normalize(c.Artist);
        bool nameChanged = aliasName is { Length: > 0 } && aliasName != Normalizer.Normalize(c.Name);
        if (!artistChanged && !nameChanged)
            return result;

        var aliasResult = await FetchOnceAsync(c.Level, artistChanged ? aliasArtist : c.Artist, nameChanged ? aliasName : c.Name, ct);
        return aliasResult.Status == TagFetchStatus.Ok ? aliasResult : result;
    }

    private async Task<TagFetchResult> FetchOnceAsync(TagLevel level, string artist, string? name, CancellationToken ct)
    {
        try
        {
            string json = await _client.GetTopTagsAsync(level, artist, name, ct);
            return _parser.Parse(json);
        }
        catch (LastFmApiException ex) when (ex.ErrorCode == 6)
        {
            return TagFetchResult.NotFound;
        }
        catch (LastFmApiException ex) when (ex.ErrorCode is 10 or 26)
        {
            throw; // invalid or suspended API key: stop the whole run
        }
        catch (LastFmApiException ex)
        {
            return TagFetchResult.Failed(ex.ErrorCode);
        }
        catch (HttpRequestException)
        {
            return TagFetchResult.Failed(null);
        }
        catch (System.Text.Json.JsonException)
        {
            return TagFetchResult.Failed(null);
        }
    }

    /// <summary>Should this entity be fetched now? (refresh policy)</summary>
    public static bool IsDue(TagFetchState? state, long nowUnix, TagSyncOptions options)
    {
        if (state is null)
            return true;

        long age = nowUnix - state.FetchedAt;
        return state.Status switch
        {
            TagFetchStatus.Ok => age >= (long)options.RefreshOk.TotalSeconds,
            TagFetchStatus.Empty or TagFetchStatus.NotFound => age >= (long)options.RefreshEmpty.TotalSeconds,
            _ => true // errors are always retried
        };
    }

    /// <summary>
    /// Turns raw play rows into the entities to fetch for one level, most-played first.
    /// Spelling variants that normalize to the same key are merged; the most-played raw spelling is
    /// used for the API query.
    /// </summary>
    public static IReadOnlyList<TagCandidate> BuildCandidates(IEnumerable<PlayRow> rows, TagLevel level, TagSyncOptions options)
    {
        var groups = new Dictionary<string, (long Plays, Dictionary<(string Artist, string? Name), long> Spellings)>(StringComparer.Ordinal);

        foreach (var row in rows)
        {
            string? name;
            string key;
            switch (level)
            {
                case TagLevel.Artist:
                    name = null;
                    key = Normalizer.BuildArtistKey(row.Artist);
                    break;
                case TagLevel.Album:
                    if (string.IsNullOrWhiteSpace(row.Album)) continue;
                    name = row.Album;
                    key = Normalizer.BuildAlbumKey(row.Artist, row.Album);
                    break;
                default:
                    name = row.Track;
                    key = Normalizer.BuildTrackKey(row.Artist, row.Track);
                    break;
            }

            if (string.IsNullOrEmpty(Normalizer.Normalize(row.Artist)) ||
                (level != TagLevel.Artist && string.IsNullOrEmpty(Normalizer.Normalize(name))))
                continue;

            if (!groups.TryGetValue(key, out var g))
            {
                g = (0, new Dictionary<(string, string?), long>());
            }
            var spelling = (row.Artist, name);
            g.Spellings[spelling] = g.Spellings.TryGetValue(spelling, out long p) ? p + row.Plays : row.Plays;
            groups[key] = (g.Plays + row.Plays, g.Spellings);
        }

        var candidates = groups
            .Select(kv =>
            {
                var best = kv.Value.Spellings
                    .OrderByDescending(s => s.Value)
                    .ThenBy(s => s.Key.Artist, StringComparer.Ordinal)
                    .ThenBy(s => s.Key.Name, StringComparer.Ordinal)
                    .First().Key;
                return new TagCandidate(level, kv.Key, best.Artist, best.Name, kv.Value.Plays);
            })
            .OrderByDescending(c => c.Plays)
            .ThenBy(c => c.Key, StringComparer.Ordinal)
            .ToList();

        if (level == TagLevel.Album)
        {
            long total = candidates.Sum(c => c.Plays);
            long target = (long)Math.Ceiling(total * options.AlbumPlayCoverage);
            long covered = 0;
            var selected = new List<TagCandidate>();
            foreach (var c in candidates)
            {
                if (covered >= target) break;
                selected.Add(c);
                covered += c.Plays;
            }
            return selected;
        }

        if (level == TagLevel.Track)
        {
            return candidates.Where(c => c.Plays >= options.TrackMinPlays).ToList();
        }

        return candidates;
    }
}
