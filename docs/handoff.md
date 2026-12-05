"# Sync Engine Rewrite - Handoff Notes

> **Historical (Dec 2026):** these notes describe the Last.fm sync engine. Since Last.fm's API needs Pro (1 Dec 2026), the same design runs against ListenBrainz (`Tools/ListenBrainzSync.cs`, `docs/listenbrainz-migration.md`); the Last.fm classes remain only for tag fetching with a Pro key.

## Project Overview
The goal of this rewrite is to move from a script-based "Data Grabber" to a robust, production-grade "Sync Engine" for Last.fm scrobbles.

## Architectural Changes
- **Separation of Concerns:** Split logic into `LastFmClient` (Network), `ScrobbleStore` (SQLite), `ScrobblesParser` (JSON/Parsing), and `ScrobbleSync` (Business Logic).
- **Sync Strategy:** Implemented a **14-day sliding window** (`lastSyncAt - 14 days`).
- **Idempotency:** Implemented **Upsert** logic using a composite unique key: `(timestamp, artist, title)`.
- **Performance:** Added a "Quick Check" (Remote Count vs Local Count) to avoid redundant network calls.

## Component Breakdown
### 1. Models
- `Scrobble.cs`: Represents a single track entry.
- `SyncResult`: Represents the outcome of a sync (Inserted, Deleted, EarliestChangedUts).

### 2. Tools/ScrobblesParser.cs
- Handles Last.fm's inconsistent JSON (Track as an Array vs. a Single Object).
- Filters out "now playing" tracks.
- Converts string-based timestamps to `long`.

### 3. Tools/ScrobbleStore.cs
- **Database:** SQLite.
- **Operations:**
    - `UpsertScrobble`: Uses `ON CONFLICT(timestamp, artist, title) DO UPDATE`.
    - `GetCountInWindow`: Used for the "Quick Check" comparison.
    - `PurgeOldData`: Used for the monthly re-index.

### 4. Tools/LastFmClient.cs
- Wraps `HttpClient`.
- Handles standard Last.fm parameters (`page`, `limit`, `from`).

### 5. Tools/ScrobbleSync.cs (The Engine)
- Coordinates the flow between the Client, Store, and Parser.
- Implements the 14-day window logic.
- Provides `IProgress<double>` support for UI feedback.

## Remaining Tasks
- [ ] **Quick Check Integration:** Refine `ScrobblesParser` to return `TotalCount` from the `@attr` property.
- [ ] **Deletion Logic:** Implement the code to identify and delete local rows in the window that are missing from the remote response.
- [ ] **Config Update:** Ensure `lastSyncAt` in the user configuration is updated only after a successful `PerformSyncAsync`.
"