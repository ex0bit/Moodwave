# Migration: scrobbles from ListenBrainz, tags from the archive and Discogs

Since 1 Dec 2026 the old tag/scrobble API answers only for paying accounts (error 33). Moodwave no longer
depends on it. Decisions (Jens, 1 Dec 2026): scrobbles come from ListenBrainz; the community tags fetched
29–30 Nov 2026 become a frozen **tag archive** for **research only** (fitting and checking the engine; never
shipped, never seeding the registry, not even as derived scores); product scores come from **Discogs** (CC0)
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
- Consequence for scoring: new plays arrive with Spotify's artist credits ("HUGEL, SOLTO (FR)"), so the scorer
  needs main-artist matching (MusicBrainz mapping first, else the first name before ", ").

## Next

**Status 2 Dec 2026:** 1–3 and 6 done; 4–5 continued in v0.6.

1. **Run the grabber once** (`dotnet test`, then `dotnet run`): first run is a full sync (~105 requests);
   check `Local listens` = ListenBrainz count, and that `listen_mbids` fills.
2. **Scorer reads the archive**, not the live `entity_tags` table (same schema; point TagStore at the archive).
3. **Rename the source** in code and outputs: `lastfm_track/album/artist` → `tags_track/album/artist`,
   `LastFmScoringRun` → `TagScoringRun`, `research/scripts/lastfm/` → `research/scripts/tags/`.
   Frozen baselines keep their old labels (records); new baselines use the new names. Parity check stays.
4. **Discogs for new music:** match new albums to the Discogs dump. Route A: MusicBrainz release MBID
   (from `listen_mbids`) → MusicBrainz URL relationship → Discogs master (MusicBrainz core data is CC0).
   Route B (fallback): current name matching (`album_matches.csv`). Port to C# = scorer step 3.
5. **Chain without new community tags:** new tracks fall through to Discogs album → Discogs artist.
   Archive-tagged music keeps its scores in research runs only. Watch the share of plays scored from the archive shrink.
6. **Docs:** product spec, cloud middle layer (registry inputs: Discogs + MBIDs + crowd ratings; archive research-only),
   parametrics §2 chain names, README, the Last.fm API notes → archive.
