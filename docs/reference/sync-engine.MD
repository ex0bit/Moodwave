# Sync Engine Specification

Keeps the local scrobble database identical to the user's Last.fm history: new scrobbles, late scrobbles, and deletions.
API details are in `lastfm-api.md`. This document is the source of truth for **what the sync must do**.

> **Status:** the current files in `Tools/` are drafts and do not follow this spec. Known critical bugs to remove:
> `PurgeOldData` / `PerformPurgeAsync` (deletes all history older than 60 days), page caps (`currentPage > 50/100`), and a cancelled sync returning a normal result.

---

## 1. Components

| Class | Responsibility | Must NOT |
|---|---|---|
| `LastFmClient` | HTTP calls, rate limiting, retry/backoff, detecting error JSON. Returns raw JSON strings. | touch the database, make sync decisions, write to the console |
| `ScrobblesParser` | JSON → typed objects. Pure functions, no I/O. | make network or database calls |
| `ScrobbleStore` | SQLite: schema, batch upsert, counts, reconciliation, sync state. | call the API |
| `ScrobbleSync` | The policy: which range to fetch, when to widen, reconciliation. Returns `SyncResult`. | write to the console, update the mood engine |
| Caller (`Program.cs` / app) | Decides *when* to run which sync, shows progress, triggers the engine replay. | contain API or SQL details |

Library classes report progress through `IProgress<SyncProgress>` and accept a `CancellationToken` on every async method.

---

## 2. Data model

```sql
CREATE TABLE IF NOT EXISTS scrobbles (
    uts     INTEGER NOT NULL,      -- date.uts, seconds UTC
    artist  TEXT    NOT NULL,      -- as returned by Last.fm
    track   TEXT    NOT NULL,
    album   TEXT,                  -- NULL when empty
    PRIMARY KEY (uts, artist, track)
);

CREATE TABLE IF NOT EXISTS sync_state (
    key   TEXT PRIMARY KEY,        -- 'lastSyncAt', 'lastDeepSyncAt', 'lastFullSyncAt'
    value INTEGER NOT NULL         -- unix seconds
);
```

- No raw JSON is stored (Last.fm ToS: 100 MB storage cap).
- Ordering is always by `uts`. Never order by insertion.

---

## 3. Sync operations

All three operations use one shared routine, **`ReconcileRangeAsync(from, to)`** (section 4). They differ only in the range.

| Operation | Range | When (decided by the caller) |
|---|---|---|
| `QuickSyncAsync` | `from = lastSyncAt − 14 days` | every app open / foreground |
| `DeepSyncAsync` | `from = now − 60 days` | when `lastDeepSyncAt` is older than 30 days |
| `FullSyncAsync` | entire history (no `from`) | first run (no `lastSyncAt`), or escalation |

`to` (= `syncUpper`) is always the wall-clock time at the start of the operation, fixed for the whole run.

### 3.1 Quick sync flow

1. If `lastSyncAt` is missing → run `FullSyncAsync` instead.
2. `windowStart = lastSyncAt − 14 days`.
   This anchor is the time of the last successful sync, **not** the newest local scrobble. Last.fm rejects scrobbles older than about 14 days, so every scrobble submitted after the last sync has `uts ≥ lastSyncAt − 14 days`. The window therefore covers new and late scrobbles, however long the app was closed.
3. **Quick check:** remote count (`from=windowStart&to=syncUpper&limit=1` → `@attr.total`) vs local `CountInRange(windowStart, syncUpper)`.
   - Equal → skip fetching the window.
   - Different → `ReconcileRangeAsync(windowStart, syncUpper)`.
4. **Escalation check:** `user.getInfo` → `playcount` vs local `TotalCount()`.
   - Equal → done.
   - Different → the change lies outside the window. Run `DeepSyncAsync`, then check again. If it still differs, run `FullSyncAsync`.
5. On success: set `lastSyncAt = syncUpper`. Also set `lastDeepSyncAt` / `lastFullSyncAt` if those levels ran.

**Widening is triggered only by the total count (step 4), never by the window count.** After reconciliation the window matches by definition, so using it as a trigger would widen forever.

**Termination:** the full sync is the last level. If counts still differ after a successful full sync (e.g. Last.fm's `playcount` lags or counts differently), record the difference in the result and stop. Never loop.

---

## 4. `ReconcileRangeAsync(from, to)`: the core routine

1. Fetch page 1 (`limit=200`, `from`, `to`). Read `totalPages` from `@attr`.
2. Fetch pages 2..`totalPages`. **No page cap.** Report progress as `page / totalPages`.
3. Per page, in **one transaction**: upsert the scrobbles with `INSERT … ON CONFLICT DO NOTHING`. Count only the rows actually inserted.
4. Collect the keys `(uts, artist, track)` of all fetched scrobbles.
5. **Only after every page has been fetched successfully:** delete local rows with `from < uts < to` whose key is not in the fetched set, in one transaction.
   - The boundaries stay excluded on purpose, as a safety margin for deletions. (Verified 29 Nov 2026: Last.fm's window is `from ≤ uts < to`, so a row at exactly `from` was fetched and could be included; the strict range simply never risks it.) The quick-check count (`CountInRange`) mirrors Last.fm exactly: `uts >= from AND uts < to`.
   - For a full sync, the range is the entire history.
6. Return the number of inserted and deleted rows, plus the smallest `uts` among them.

If any page fails or the run is cancelled, **step 5 must not run.** Inserted rows can stay, because inserting is idempotent.

---

## 5. Failure and cancellation semantics

| Situation | Behaviour |
|---|---|
| Cancellation | Throw `OperationCanceledException`. No deletions. `lastSyncAt` unchanged. |
| Retryable API error (HTTP 5xx, network error, Last.fm codes 8, 11, 16, 29) | `LastFmClient` retries with exponential backoff (1, 2, 4, 8, 16 s; at most 5 attempts), then throws. |
| Non-retryable API error (e.g. 6, 10, 26) | Throw `LastFmApiException(code, message)` immediately. |
| Any exception during a sync | Propagates to the caller. No deletions. `lastSyncAt` unchanged. The next run retries from the old anchor. |

`lastSyncAt` is written **only** after an operation has completed successfully.

---

## 6. Component APIs

```csharp
// Models
public record Scrobble(long Uts, string Artist, string Track, string? Album);
public record RecentTracksPage(int Page, int TotalPages, int Total, IReadOnlyList<Scrobble> Scrobbles);
public record SyncProgress(string Phase, int Page, int TotalPages);
public record SyncResult(
    int Inserted,
    int Deleted,
    long? EarliestChangedUts,      // null = nothing changed → no engine replay
    SyncLevel HighestLevelRun,     // Quick | Deep | Full
    long? RemainingCountMismatch); // non-null only if counts still differ after a full sync

// LastFmClient
Task<string> GetRecentTracksAsync(int page, int limit, long? from, long? to, CancellationToken ct);
Task<string> GetUserInfoAsync(CancellationToken ct);

// ScrobblesParser (static, pure)
RecentTracksPage ParseRecentTracks(string json);
long ParsePlaycount(string userInfoJson);

// ScrobbleStore
int  UpsertBatch(IEnumerable<Scrobble> scrobbles);                      // returns rows inserted
int  CountInRange(long from, long to);
long TotalCount();
(int Deleted, long? MinUts) DeleteMissingInRange(long from, long to, ISet<(long, string, string)> keepKeys);
long? GetState(string key);
void SetState(string key, long value);

// ScrobbleSync
Task<SyncResult> QuickSyncAsync(IProgress<SyncProgress>? progress, CancellationToken ct);
Task<SyncResult> DeepSyncAsync(IProgress<SyncProgress>? progress, CancellationToken ct);
Task<SyncResult> FullSyncAsync(IProgress<SyncProgress>? progress, CancellationToken ct);
```

---

## 7. Client and parser rules

**LastFmClient**
- One shared `HttpClient`. Identifiable User-Agent. Use HTTPS.
- At most 4 requests per second.
- URL-encode every parameter value.
- Check every response for an `error` key. Last.fm can return error JSON with HTTP 200.
- Pass the `CancellationToken` to every HTTP call and every delay.

**ScrobblesParser**
- `recenttracks.track` can be an **array**, a **single object** (exactly one result), or **missing/empty**. Handle all three.
- Skip entries with `@attr.nowplaying == "true"`, and any entry without `date`.
- Numbers arrive as strings (`"uts"`, `"totalPages"`, `"total"`). Parse them to `long`/`int`.
- Artist: `artist["#text"]`. Album: `album["#text"]`, converted to `null` when empty.
- No `Console` output, no file I/O.

---

## 8. Caller responsibilities

```text
on app open:
    result = QuickSyncAsync()                      // escalates internally if needed
    if now - lastDeepSyncAt > 30 days:
        result += DeepSyncAsync()
    if result.EarliestChangedUts != null:
        moodEngine.ReplayFrom(result.EarliestChangedUts)   // from the last checkpoint before it
```

Run syncs in resumable chunks on mobile: honour cancellation and let the next run continue.

---

## 9. Never

- Never delete rows outside the range that was just fetched completely.
- Never delete after an incomplete or cancelled fetch.
- Never cap the number of pages.
- Never advance `lastSyncAt` after a failure or cancellation.
- Never widen the window based on the window count.
- Never write to the console from library classes.

---

## 10. Required tests

1. Parser: `track` as an array, a single object, missing, and an empty array.
2. Parser: a now-playing entry is skipped; string numbers are parsed.
3. Reconcile: a late scrobble inside the window is inserted; `EarliestChangedUts` is its `uts`.
4. Reconcile: a scrobble deleted remotely inside the window is deleted locally.
5. Reconcile: rows outside the range are never touched.
6. Reconcile: a failure on page *n* → no deletions, and the exception propagates.
7. Cancellation → `OperationCanceledException`, and `lastSyncAt` unchanged.
8. Escalation: a playcount mismatch triggers deep, then full; it stops after full (no loop).
9. Full sync with more than 100 pages fetches every page (no cap).
10. Client: error JSON with HTTP 200 is detected; codes 29/8 are retried; code 10 is not.
11. Quick check: equal counts → no window fetch.
