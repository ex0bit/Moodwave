namespace Moodwave.Tools;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Moodwave.Models;

public class ScrobbleSync
{
    private readonly LastFmClient _client;
    private readonly ScrobbleStore _store;
    private readonly ScrobblesParser _parser;

    public ScrobbleSync(LastFmClient client, ScrobbleStore store, ScrobblesParser parser)
    {
        _client = client;
        _store = store;
        _parser = parser;
    }

    public async Task<SyncResult> QuickSyncAsync(IProgress<SyncProgress>? progress, CancellationToken ct)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long? lastSyncAt = _store.GetState("lastSyncAt");

        if (!lastSyncAt.HasValue)
        {
            return await FullSyncAsync(progress, ct);
        }

        long windowStart = lastSyncAt.Value - (14 * 24 * 60 * 60);
        long syncUpper = now;

        // Quick check: remote total count vs local CountInRange
        var firstPageJson = await _client.GetRecentTracksAsync(1, 1, windowStart, syncUpper, ct);
        var firstPage = _parser.ParseRecentTracks(firstPageJson);
        int remoteTotal = firstPage.Total;
        int localCount = _store.CountInRange(windowStart, syncUpper);

        int inserted = 0;
        int deleted = 0;
        long? earliestChangedUts = null;

        if (remoteTotal != localCount)
        {
            var reconcileResult = await ReconcileRangeAsync(windowStart, syncUpper, SyncLevel.Quick, progress, ct);
            inserted += reconcileResult.Inserted;
            deleted += reconcileResult.Deleted;
            earliestChangedUts = MinNullable(earliestChangedUts, reconcileResult.EarliestChangedUts);
        }

        // Escalation check: user.getInfo playcount vs local TotalCount() + signed accepted offset
        var userInfoJson = await _client.GetUserInfoAsync(ct);
        long remotePlaycount = _parser.ParsePlaycount(userInfoJson);
        long localTotal = _store.TotalCount();
        long acceptedOffset = _store.GetState("acceptedPlaycountOffset") ?? 0;

        SyncLevel highestLevelRun = SyncLevel.Quick;
        long? remainingMismatch = null;

        if (remotePlaycount != (localTotal + acceptedOffset))
        {
            var deepResult = await DeepSyncAsync(progress, ct);
            inserted += deepResult.Inserted;
            deleted += deepResult.Deleted;
            earliestChangedUts = MinNullable(earliestChangedUts, deepResult.EarliestChangedUts);
            highestLevelRun = deepResult.HighestLevelRun;
            remainingMismatch = deepResult.RemainingCountMismatch;
        }
        else
        {
            _store.SetState("lastSyncAt", syncUpper);
        }

        return new SyncResult(inserted, deleted, earliestChangedUts, highestLevelRun, remainingMismatch);
    }

    public async Task<SyncResult> DeepSyncAsync(IProgress<SyncProgress>? progress, CancellationToken ct)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long windowStart = now - (60L * 24 * 60 * 60);
        long syncUpper = now;

        var reconcileResult = await ReconcileRangeAsync(windowStart, syncUpper, SyncLevel.Deep, progress, ct);
        int inserted = reconcileResult.Inserted;
        int deleted = reconcileResult.Deleted;
        long? earliestChangedUts = reconcileResult.EarliestChangedUts;

        // Escalation check
        var userInfoJson = await _client.GetUserInfoAsync(ct);
        long remotePlaycount = _parser.ParsePlaycount(userInfoJson);
        long localTotal = _store.TotalCount();
        long acceptedOffset = _store.GetState("acceptedPlaycountOffset") ?? 0;

        SyncLevel highestLevelRun = SyncLevel.Deep;
        long? remainingMismatch = null;

        if (remotePlaycount != (localTotal + acceptedOffset))
        {
            var fullResult = await FullSyncAsync(progress, ct);
            inserted += fullResult.Inserted;
            deleted += fullResult.Deleted;
            earliestChangedUts = MinNullable(earliestChangedUts, fullResult.EarliestChangedUts);
            highestLevelRun = fullResult.HighestLevelRun;
            remainingMismatch = fullResult.RemainingCountMismatch;
        }
        else
        {
            _store.SetState("lastDeepSyncAt", syncUpper);
            _store.SetState("lastSyncAt", syncUpper);
        }

        return new SyncResult(inserted, deleted, earliestChangedUts, highestLevelRun, remainingMismatch);
    }

    public async Task<SyncResult> FullSyncAsync(IProgress<SyncProgress>? progress, CancellationToken ct)
    {
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        long syncUpper = now;

        var reconcileResult = await ReconcileRangeAsync(null, syncUpper, SyncLevel.Full, progress, ct);
        int inserted = reconcileResult.Inserted;
        int deleted = reconcileResult.Deleted;
        long? earliestChangedUts = reconcileResult.EarliestChangedUts;

        // Check final count vs remote playcount and record signed offset if mismatch persists
        var userInfoJson = await _client.GetUserInfoAsync(ct);
        long remotePlaycount = _parser.ParsePlaycount(userInfoJson);
        long localTotal = _store.TotalCount();

        long offset = remotePlaycount - localTotal;
        _store.SetState("acceptedPlaycountOffset", offset);
        long? remainingMismatch = offset != 0 ? offset : null;

        _store.SetState("lastFullSyncAt", syncUpper);
        _store.SetState("lastDeepSyncAt", syncUpper);
        _store.SetState("lastSyncAt", syncUpper);

        return new SyncResult(inserted, deleted, earliestChangedUts, SyncLevel.Full, remainingMismatch);
    }

    private async Task<(int Inserted, int Deleted, long? EarliestChangedUts, bool DeletionSkipped)> ReconcileRangeAsync(
        long? from,
        long syncUpper,
        SyncLevel level,
        IProgress<SyncProgress>? progress,
        CancellationToken ct)
    {
        string phaseName = level.ToString();
        progress?.Report(new SyncProgress(phaseName, 1, 1));

        // 1. Fetch page 1
        string firstPageJson = await _client.GetRecentTracksAsync(1, 200, from, syncUpper, ct);
        var firstPage = _parser.ParseRecentTracks(firstPageJson);
        int totalPages = firstPage.TotalPages;

        var keepKeys = new HashSet<(long, string, string)>();
        int totalInserted = 0;
        long? earliestInsertedUts = null;
        int fetchedCount = 0;
        int skippedNowPlaying = firstPage.SkippedNowPlaying; // diagnostics only, see count check

        // Helper action to process page tracks immediately
        void ProcessPageTracks(IReadOnlyList<Scrobble> scrobbles)
        {

            fetchedCount += scrobbles.Count;

            if (scrobbles.Count == 0) return;

            foreach (var s in scrobbles)
            {
                keepKeys.Add((s.Uts, s.Artist, s.Track));
            }

            var batchResult = _store.UpsertBatchWithDetails(scrobbles);
            totalInserted += batchResult.InsertedCount;
            earliestInsertedUts = MinNullable(earliestInsertedUts, batchResult.MinInsertedUts);
        }

        ProcessPageTracks(firstPage.Scrobbles);
        progress?.Report(new SyncProgress(phaseName, 1, Math.Max(1, totalPages)));

        // 2. Fetch and immediately upsert pages 2..totalPages (no page cap)
        for (int page = 2; page <= totalPages; page++)
        {
            ct.ThrowIfCancellationRequested();
            string pageJson = await _client.GetRecentTracksAsync(page, 200, from, syncUpper, ct);
            var pageResult = _parser.ParseRecentTracks(pageJson);

            ProcessPageTracks(pageResult.Scrobbles);
            skippedNowPlaying += pageResult.SkippedNowPlaying;
            progress?.Report(new SyncProgress(phaseName, page, totalPages));
        }

        // @attr.total counts dated scrobbles only; a "now playing" entry is returned on top of
        // the page (also inside a from/to window) but is NOT part of total (verified 29 Nov 2026
        // with research/scripts/archive/lastfm_api_probe.py). The parser skips it, so dated entries must equal
        // total exactly. Don't add skippedNowPlaying here: that would let one missing scrobble
        // pass as "now playing" and the delete step would then remove its local copy.
        // On a mismatch, keep the inserts (already stored), skip the delete step, and let the
        // next sync retry. Never throw here: a throw aborts the run and loses the progress.
        bool countMatches = fetchedCount == firstPage.Total;

        if (!countMatches)
        {
            return (totalInserted, 0, earliestInsertedUts, true);
        }

        // 3. Delete missing local rows strictly inside range
        long deleteFrom = from ?? long.MinValue;
        long deleteTo = syncUpper;
        var (deleted, minDeleteUts) = _store.DeleteMissingStrictlyInRange(deleteFrom, deleteTo, keepKeys);

        long? earliestChangedUts = MinNullable(earliestInsertedUts, minDeleteUts);
        if (totalInserted == 0 && deleted == 0)
        {
            earliestChangedUts = null;
        }

        return (totalInserted, deleted, earliestChangedUts, false);
    }

    private static long? MinNullable(long? a, long? b)
    {
        if (!a.HasValue) return b;
        if (!b.HasValue) return a;
        return Math.Min(a.Value, b.Value);
    }
}