namespace Moodwave.Tools;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Moodwave.Models;

/// <summary>What the ListenBrainz sync needs from the scrobble store (ScrobbleStore implements it).</summary>
public interface IListenStore
{
    long? MaxUts();
    long TotalCount();
    (int InsertedCount, long? MinInsertedUts) UpsertBatchWithDetails(IEnumerable<Scrobble> scrobbles);
    void UpsertMappings(IEnumerable<ListenMapping> mappings);
    IReadOnlyList<(long Uts, string Artist, string Track)> KeysStrictlyInRange(long from, long to);
    int DeleteKeys(IReadOnlyCollection<(long Uts, string Artist, string Track)> keys);
    long? GetState(string key);
    void SetState(string key, long value);
}

/// <summary>
/// Syncs scrobbles.db from ListenBrainz (replaces the Last.fm sync since Last.fm's API needs Pro, 1 Dec 2026).
///
/// Every run:   window = [newest local listen − 14 days, now]: page backwards through ListenBrainz
///              (max_ts, 1,000 per request), insert what is new, delete local rows inside the window that
///              ListenBrainz no longer has (listens deleted there).
/// Count check: ListenBrainz listen-count vs local total + accepted offset. On a mismatch, a full sync
///              (all history, ~105 requests for 104k listens), at most once per 7 days: ListenBrainz
///              updates listen-count with a delay, and recent changes are covered by the window anyway. After a full sync the remaining
///              difference is stored as accepted offset (like the Last.fm playcount offset).
/// Deletes are skipped when the fetch returned nothing or would remove more than
/// max(10, 10 %) of the local rows in range: a hiccup must never wipe history.
/// Listens that exist only locally (not uploaded) are deleted by the window reconciliation;
/// add manual plays to ListenBrainz, not only to scrobbles.db.
/// </summary>
public class ListenBrainzSync
{
    public const long WindowSeconds = 14L * 24 * 60 * 60;
    public const long FullSyncMinIntervalSeconds = 7L * 24 * 60 * 60;
    private const long GapStepSeconds = 30L * 24 * 60 * 60;

    private readonly IListenBrainzApi _api;
    private readonly IListenStore _store;
    private readonly ListenBrainzParser _parser;
    private readonly Func<long> _now;

    public ListenBrainzSync(IListenBrainzApi api, IListenStore store, ListenBrainzParser parser, Func<long>? now = null)
    {
        _api = api;
        _store = store;
        _parser = parser;
        _now = now ?? (() => DateTimeOffset.UtcNow.ToUnixTimeSeconds());
    }

    public async Task<SyncResult> SyncAsync(IProgress<SyncProgress>? progress, CancellationToken ct, bool forceFull = false)
    {
        long now = _now();
        long? newest = _store.MaxUts();
        bool full = forceFull || newest is null;

        var result = full
            ? await ReconcileAsync(null, now, SyncLevel.Full, progress, ct)
            : await ReconcileAsync(newest!.Value - WindowSeconds, now, SyncLevel.Quick, progress, ct);
        _store.SetState("lb_lastSyncAt", now);

        long remote = _parser.ParseListenCount(await _api.GetListenCountAsync(ct));
        long offset = _store.GetState("lb_acceptedCountOffset") ?? 0;
        long local = _store.TotalCount();

        if (!full && remote != local + offset
            && now - (_store.GetState("lb_lastFullSyncAt") ?? 0) >= FullSyncMinIntervalSeconds)
        {
            var f = await ReconcileAsync(null, now, SyncLevel.Full, progress, ct);
            result = new SyncResult(result.Inserted + f.Inserted, result.Deleted + f.Deleted,
                Min(result.EarliestChangedUts, f.EarliestChangedUts), SyncLevel.Full, null);
            full = true;
            local = _store.TotalCount();
        }

        if (full)
        {
            _store.SetState("lb_lastFullSyncAt", now);
            _store.SetState("lb_acceptedCountOffset", remote - local);
            offset = remote - local;
        }
        long mismatch = full ? offset : remote - (local + offset);
        return result with { RemainingCountMismatch = mismatch != 0 ? mismatch : null };
    }

    /// <summary>Fetches every listen with from ≤ listened_at &lt; to (from = null: all history), newest first.</summary>
    private async Task<SyncResult> ReconcileAsync(long? from, long to, SyncLevel level, IProgress<SyncProgress>? progress, CancellationToken ct)
    {
        long lower = from ?? long.MinValue;
        var seen = new HashSet<(long, string, string)>();
        int inserted = 0, requests = 0;
        long? minInserted = null;
        long maxTs = to;
        long? oldestUser = null;

        while (true)
        {
            ct.ThrowIfCancellationRequested();
            var page = _parser.ParseListens(await _api.GetListensAsync(maxTs, ListenBrainzClient.MaxListensPerRequest, ct));
            requests++;
            oldestUser ??= page.OldestUserListenTs;
            progress?.Report(new SyncProgress(level.ToString(), requests, 0));

            if (page.Listens.Count == 0)
            {
                // ListenBrainz may answer empty across a long gap (no listens for months); step past it
                // until we are below the user's oldest listen or below the window.
                long floor = Math.Max(lower, oldestUser ?? long.MaxValue);
                if (oldestUser is null || maxTs <= floor) break;
                maxTs = Math.Max(floor, maxTs - GapStepSeconds);
                continue;
            }

            var fresh = page.Listens.Where(s => s.Uts >= lower && seen.Add((s.Uts, s.Artist, s.Track))).ToList();
            if (fresh.Count > 0)
            {
                var (n, minUts) = _store.UpsertBatchWithDetails(fresh);
                inserted += n;
                minInserted = Min(minInserted, minUts);
                var keys = fresh.Select(s => (s.Uts, s.Artist, s.Track)).ToHashSet();
                _store.UpsertMappings(page.Mappings.Where(m => keys.Contains((m.Uts, m.Artist, m.Track))));
            }

            long oldest = page.Listens.Min(s => s.Uts);
            if (oldest < lower) break;
            // max_ts is exclusive: ask again from oldest + 1 so listens sharing the boundary second are not lost
            // (duplicates are dropped through `seen`); if the page brought nothing new, move strictly past it.
            long next = fresh.Count > 0 ? oldest + 1 : oldest;
            maxTs = next < maxTs ? next : oldest;
            if (maxTs <= lower) break;
        }

        // deletes: local rows strictly inside (from, to) that ListenBrainz did not return
        var local = _store.KeysStrictlyInRange(from ?? long.MinValue, to);
        var missing = local.Where(k => !seen.Contains(k)).ToList();
        int deleted = 0;
        long? minDeleted = null;
        int limit = Math.Max(10, local.Count / 10);
        bool apply = missing.Count > 0 && seen.Count > 0 && missing.Count <= limit;
        if (apply)
        {
            deleted = _store.DeleteKeys(missing);
            minDeleted = missing.Min(k => k.Uts);
        }
        _store.SetState("lb_skippedDeletes", apply ? 0 : missing.Count);   // > 0: deletes held back, see the class summary

        long? changed = inserted == 0 && deleted == 0 ? null : Min(minInserted, minDeleted);
        return new SyncResult(inserted, deleted, changed, level, null);
    }

    private static long? Min(long? a, long? b) => a is null ? b : b is null ? a : Math.Min(a.Value, b.Value);
}
