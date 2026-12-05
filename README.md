# Moodwave

> **STOP: don't switch this repo to public as it is.** Since 5 Dec 2026 its *files* are public-safe: the scoring data (lexicon, lanes, anchors, research scripts, the parametrics spec) moved to the private repo **Moodwave-data**, which sits next to this one. But its *git history* still contains all of that, plus a leaked secret (`spot/.env`, commit 3d52ff3). GitHub keeps old commits reachable by their hash, so rewriting history isn't enough: publish a **new repo with a fresh history** from the current files and keep this one private as the archive (`docs/TODO.md`, "Protecting the scoring").

An open-source, local-first listening-history analyzer and visualizer. Moodwave reads your whole listening history, places every album and artist on three mood axes (**valence**, **energy**, **texture**) and draws your decades of listening as a timeline (**The River**) and as radial art (**The Splash**).

> **Scope & Safety Boundary:** Moodwave analyzes patterns in tagged music metadata. It does not diagnose, treat, or measure mental health or clinical states.

## From Last.fm to open data (December 2026)

Moodwave began as a Last.fm project: scrobbles for the history, Last.fm's community tags for the mood scores. On **1 December 2026** Last.fm put its API behind its Pro subscription: reading scrobbles or tags, and even using API keys created earlier, now needs a paid Pro account on the key's side. A free, open-source tool can't stand on that, so (an unexpected early Christmas present, really) Moodwave no longer depends on Last.fm:

* **Listening history:** [ListenBrainz](https://listenbrainz.org) (open, free API; it can import plays from Spotify), or the user's own data exports (Spotify's extended streaming history, a Last.fm GDPR export). Last.fm can come back later as one optional connector, through a central key.
* **Mood scores:** **Discogs** genres and styles (CC0 dumps), linked through **MusicBrainz** IDs (CC0); from v1, **crowd ratings** (`docs/crowd-rating.md`) as the measure the engine is calibrated against. A frozen set of community tags is used **for research only** (developing and checking the engine), never shipped and never part of the product's scores.

The whole history (104,000+ plays since 2005) moved to ListenBrainz without loss. Details: `docs/listenbrainz-migration.md`.

## Core Design Principles

* **Local-first & private:** The engine runs on the user's device against a private SQLite store. Listening history and location periods stay on the device; AI review payloads are ephemeral (`~3–10 KB`) and not stored server-side.
* **Open data, no single platform:** Sources are open (ListenBrainz, Discogs and MusicBrainz core data under CC0) or the user's own exports. No core feature depends on a paid or closed API.
* **Album- and artist-level resolution:** Community tags exist at track level for only ~5% of tracks, and Discogs labels albums, so mood scores describe albums and artists; a song inherits its album's (or artist's) direction unless song-level data exists. Eras and listening patterns are captured well; individual outlier songs on otherwise calm records are not (see `docs/continuous-vet-parametrics.md` §2.1).
* **Decoupled layers:** Metadata interpretation (V-E-T scoring and fallback), temporal analysis (rolling centroids, SEV, state classification, and immutable calendar snapshots), and presentation (River and Splash) are versioned separately so visual tweaks never alter historical analysis.
* **Static reads, light writes:** Shared artist/album mood scores (plus sparse track scores) ship as static, versioned `WITHOUT ROWID` SQLite snapshots, diffs, and deltas via gated object storage rather than a live query database.
* **Opt-in contributions:** Anonymous score contributions and crowd ratings require an explicit opt-in; contributors license their ratings to the project so they can flow back into the registry (dataset licence: see `docs/TODO.md`, Data licensing).

## Specification & Doc Map

| File | Owns |
|---|---|
| `product-spec.md` | Product tiers (free macro/2x Splash, $4.99 lifetime unlock, prepaid AI ledger), "Eras in Reverse" export, and high-level data flow. |
| `continuous-vet-parametrics.md` | Mathematical engine (v5.6). **Private: in Moodwave-data** (`docs/`), with the lexicon (`lexicon/`) and the research pipeline (`research/`). |
| `rendering-spec.md` | Renderer 1.0: eight V-E-T octant archetypes, **The River** (analytical timeline), and **The Splash** ($2\times$/$4\times$/$8\times$ radial clock art). |
| `cloud-middle-layer.md` | Middle layer (draft 3.7): a lookup table of finished scores (Discogs recipe + crowd ratings + pinned exceptions; the recipe never ships), inputs after the Last.fm change, SHA-256 `track_key` hashing and normalization rules, 12-byte snapshot/delta format, contribution trust/quarantine, privacy, and licensing. |
| `moodwave-ai-personas.md` | AI personas (v3.1): character sheets (`persona-A` Jens, `persona-B` The Countertop Trio, `persona-C` The Chimera; `D` & `E` planned), shared safety/tone rules, and `digest` / `highlights` schemas. |
| `crowd-rating.md` | Crowd-sourced V-E-T rating (v1): albums placed by comparison ("A, B or C?") in three rounds of granularity; consistent results become benchmarks for anchors, lexicon tuning and evaluation. |
| `listenbrainz-migration.md` | Move from Last.fm to ListenBrainz (scrobbles), the research-only tag set and Discogs; feeds and input strategy. |
| `moodwave-in-plain-words.md` | What Moodwave is and why, in plain language (two pages, no jargon). Start here. |
| `ROADMAP.md` | What's planned, in order: the current milestone in small steps, later ones coarse; an inbox for pressing small tasks. |
| `TODO.md` | Unordered backlog: engine, code, app, persona, crowd-rating, middle-layer and licensing items, one or two lines each. |
| `location-periods.md` | Local time after the fact: where the listener was, so "late night" means local late night. |
| `moodwave-combined.md` | Single-file compilation of the specifications above in top-down reading order. |
| `moodwave.MD` | Short narrative summary/overview of the project. |

## Repository layout

Two repos, side by side in the same parent folder:

| Repo | Visibility | Holds |
|---|---|---|
| `Moodwave` (this one) | public-safe files (see the STOP note above for the history) | C# app and scorer, tests, `data/normalization`, `scripts/` (rating page, Norm v1 in Python), product and architecture docs. `Output/` (git-ignored) holds personal data: scrobbles, baselines, the built rating page. |
| `Moodwave-data` | private, always | `lexicon/` (lexicon, Discogs values, energy lanes, album exceptions), `research/` (the Python builder pipeline and proposals), `ratings/` (your placements and answers), `docs/` (the parametrics spec). |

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
| **v0.6** | The product chain stands on its own: Discogs only, measured against your anchors; album exceptions (V, E, T); energy lanes v3; MusicBrainz-ID matching tested; C# identical to Python; registry design ships results, not the recipe |
| v1 | First release: app (River, Splash), registry and middle layer, **crowd rating** (`crowd-rating.md`) |
| v2 | Streaming-service push, direct crowd scores, paid tier |

The specs reflect the **2 Dec 2026** state (move to open data; earlier: the 29 Nov post-stress-test revisions, `eeek/` triage):

* **In active shaping / validation:** Discogs scoring for the whole library (matching via MusicBrainz IDs), energy calibration, the crowd-rating prototype, highlight-payload extraction and whiplash tuning, persona voice/model benchmarking, and snapshot/delta pipeline assembly.
* **Gated on agreements / checks before hosted launch:** MetaBrainz terms, ListenBrainz usage at scale, an optional central Last.fm key (needs Pro; only if Last.fm comes back as a connector), and a one-time GDPR / TDDDG review of opt-in contributions and crowd ratings.

**Where we are and the next task:** `docs/ROADMAP.md`. Unscheduled items wait in `TODO.md`.