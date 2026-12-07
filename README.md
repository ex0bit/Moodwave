# Moodwave

A local-first listening-history analyzer and visualizer. Moodwave reads your whole listening history, places every album and artist on three mood axes (**valence**, **energy**, **texture**) and draws your decades of listening as a timeline (**The River**) and as radial art (**The Splash**).

> **Scope & Safety Boundary:** Moodwave analyzes patterns in tagged music metadata. It does not diagnose, treat, or measure mental health or clinical states.

## From Last.fm to open data (December 2026)

Moodwave began as a Last.fm project: scrobbles for the history, Last.fm's community tags for the mood scores. On **1 December 2026** Last.fm put its API behind its Pro subscription: reading scrobbles or tags, and even using API keys created earlier, now needs a paid Pro account on the key's side. A free, open-source tool can't stand on that, so (an unexpected early Christmas present, really) Moodwave no longer depends on Last.fm:

* **Listening history:** [ListenBrainz](https://listenbrainz.org) (open, free API; it can import plays from Spotify), or the user's own data exports (Spotify's extended streaming history, a Last.fm GDPR export). Last.fm can come back later as one optional connector, through a central key.
* **Mood scores:** **Discogs** genres and styles (CC0 dumps), linked through **MusicBrainz** IDs (CC0); from v1, **crowd ratings** (people placing albums on the axes by comparison) as the measure the engine is calibrated against. A frozen set of community tags is used **for research only** (developing and checking the engine), never shipped and never part of the product's scores.

The whole history (104,000+ plays since 2005) moved to ListenBrainz without loss. Details: [`docs/listenbrainz-migration.md`](docs/listenbrainz-migration.md).

## Core Design Principles

* **Local-first & private:** The engine runs on the user's device against a private SQLite store. Listening history and location periods stay on the device; AI review payloads are ephemeral (`~3–10 KB`) and not stored server-side.
* **Open data, no single platform:** Sources are open (ListenBrainz, Discogs and MusicBrainz core data under CC0) or the user's own exports. No core feature depends on a paid or closed API.
* **Album- and artist-level resolution:** Community tags exist at track level for only ~5% of tracks, and Discogs labels albums, so mood scores describe albums and artists; a song inherits its album's (or artist's) direction unless song-level data exists. Eras and listening patterns are captured well; individual outlier songs on otherwise calm records are not .
* **Decoupled layers:** Metadata interpretation (V-E-T scoring and fallback), temporal analysis (rolling centroids, SEV, state classification, and immutable calendar snapshots), and presentation (River and Splash) are versioned separately so visual tweaks never alter historical analysis.
* **Static reads, light writes:** Shared artist/album mood scores (plus sparse track scores) ship as static, versioned SQLite snapshots with diffs and deltas rather than a live query database.
* **Opt-in contributions:** Anonymous score contributions and crowd ratings require an explicit opt-in.

## Docs

| File | Owns |
|---|---|
| [`docs/rendering-spec.md`](docs/rendering-spec.md) | The eight V-E-T archetypes and their colours, **The River** (analytical timeline) and **The Splash** (radial art). |
| [`docs/normalization.md`](docs/normalization.md) | Norm v1 and the Discogs match keys: how names become keys, identically on every platform. |
| [`docs/listenbrainz-migration.md`](docs/listenbrainz-migration.md) | The move from Last.fm to ListenBrainz for the listening history. |

Plans, product and scoring specs live in the private Moodwave-data repo.

## Repository layout

Two repos, side by side in the same parent folder:

| Repo | Visibility | Holds |
|---|---|---|
| `Moodwave` (this one) | public | C# app, scorer and River builder (`River/`), tests, `data/normalization`, `scripts/` (rating page, River, Norm v1 in Python), the docs above. `Output/` (git-ignored) holds personal data: scrobbles, baselines, the built rating page. |
| `Moodwave-data` | private, always | `lexicon/` (lexicon, Discogs values, energy lanes, album exceptions), `research/` (the Python builder pipeline and proposals), `ratings/` (your placements and answers), `docs/` (specs, roadmap, backlog). |

The C# build copies the lexicon from `../Moodwave-data/lexicon` (override: `dotnet build -p:MoodwaveData=...`); the Python pipeline finds the code repo as the sibling `Moodwave` (override: `MOODWAVE_CODE`), and `scripts/` finds Moodwave-data the same way (override: `MOODWAVE_DATA`). Without Moodwave-data the app builds, but the scorer and its golden tests have no lexicon.

## Current Status & Where to Look Next

**Version: v0.6** (4 Dec 2026). Pre-release; everything below v1 is research and engine work.

| Version | Milestone |
|---|---|
| v0.1 | Grabber: scrobble sync and tag fetch into `scrobbles.db` (Nov 2026) |
| v0.2 | Tag scoring engine and lexicon, Python reference (`reality_check_v2.py`) |
| v0.3 | Discogs as second source, per-axis fallback chain |
| v0.4 | Energy lanes; C# scorer identical to the Python reference |
| v0.5 | ListenBrainz instead of Last.fm, community tags research-only, main artist per play, energy lanes v2, Discogs energy review |
| **v0.6** | The product chain stands on its own: Discogs only, measured against your anchors; album exceptions (V, E, T); energy lanes v3; MusicBrainz-ID matching tested; C# identical to Python; registry design |
| v1 | First release: app (River, Splash), registry and middle layer, crowd rating |
| v2 | Streaming-service push, direct crowd scores |

## Copyright

Copyright © 2026 Jens Kerger. All rights reserved: the code is published for viewing only, see `LICENSE`. An open-source licence is planned.
