# Migration: scrobbles from ListenBrainz, tags from the archive and Discogs

Since 1 Dec 2026 the old tag/scrobble API answers only for paying accounts (error 33). Moodwave no longer
depends on it. Decisions (Jens, 1 Dec 2026): scrobbles come from ListenBrainz; the community tags fetched
29–30 Nov 2026 become a frozen **tag archive** for **research only** (never shipped, not even as
derived scores); product scores come from **Discogs** (CC0)
and, from v1, crowd ratings. MusicBrainz tags
stay research-only (non-commercial licence). The old service is not named in new code, data or docs.

## Done

- **History moved:** 104,298 listens (2005-02 .. 2026-12-01) on ListenBrainz (user ex0bit),
  `research/scripts/listenbrainz/export_listens.py`. Manual additions: `personal/manual_scrobbles.csv` in the private data repo.
- **Tag archive frozen:** `Output/sources/tag_archive/` (`tag_archive_2026-11.db`, CSVs, `manifest.json`
  with counts and SHA-256). 4,699 artists / 2,417 albums / 140 tracks with tags. Read-only, never refetched.
- **C# sync:** `Tools/ListenBrainzClient.cs`, `ListenBrainzParser.cs`, `ListenBrainzSync.cs` replace the old
  scrobble sync in `Program.cs` (same `scrobbles.db`, plus `listen_mbids` with ListenBrainz's MusicBrainz
  mapping). Config: `ListenBrainzUser`, optional `ListenBrainzToken`. `--full-sync` forces a full pass.
  The old tag fetch only runs with `--lastfm-tags` (needs a paid key; kept for reference, not used).

## Feeds (decided 2 Dec 2026)

- **ListenBrainz** gets new plays only through its own **Spotify connection** (automatic). The manual route
  (`research/scripts/spotify/fetch_last_50_plays.py` + `export_listens.py --input ... --only-new --submit`) is a
  fallback for gaps only; never run both for the same plays, or ListenBrainz holds them twice.
- **Last.fm** keeps scrobbling through its own Spotify connection, as a second record. Its API needs Pro for
  reading and writing (also for existing keys), so `push_scrobbles.py` only works with Pro.
