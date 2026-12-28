# Moodwave

A local-first listening-history analyzer and visualizer. Moodwave reads your whole listening history, places your music on three mood axes (**valence**, **energy**, **texture**) and draws your decades of listening as a timeline (**The River**) and as radial art (**The Splash**).

> **Scope & Safety Boundary:** Moodwave describes patterns in music, never the listener. It does not diagnose, treat, or measure mental health or clinical states.

## Where the data comes from

* **Listening history:** [ListenBrainz](https://listenbrainz.org), an open service with a free API that can also import plays from Spotify. Details: [`docs/listenbrainz-migration.md`](docs/listenbrainz-migration.md).
* **Mood scores:** worked out separately. How is not part of this repository; the app reads finished scores.

## Core Design Principles

* **Local-first & private:** The app runs on the user's device against a private SQLite store.
* **Open data, no single platform:** The listening history comes from an open service. No core feature depends on a paid or closed API.
* **Decoupled layers:** Scores, analysis over time, and presentation (River and Splash) are versioned separately so visual tweaks never alter historical analysis.

## Docs

| File | Owns |
|---|---|
| [`docs/rendering-spec.md`](docs/rendering-spec.md) | The eight V-E-T archetypes and their colours, **The River** (analytical timeline) and **The Splash** (radial art). |
| [`docs/loops-and-ponds.md`](docs/loops-and-ponds.md) | What a loop is, which songs form a pond, and how ponds get their names. |
| [`docs/normalization.md`](docs/normalization.md) | Norm v1: how names become keys, identically on every platform. |
| [`docs/listenbrainz-migration.md`](docs/listenbrainz-migration.md) | How the listening history gets in. |

## Repository layout

Two repos, side by side in the same parent folder:

| Repo | Visibility | Holds |
|---|---|---|
| `Moodwave` (this one) | public | C# app (sync, River builder in `River/`, loops and song ponds in `Loops/`), shared helpers (`Core/`), tests, `data/normalization`, `scripts/` (River, Sphere, Splash, loops, publishing, Norm v1 in Python), the docs above. `Output/` (git-ignored) holds personal data: scrobbles, scores, built pages. |
| `Moodwave-data` | private, always | Everything about the scores. |

The app reads finished scores (`track_vectors_merged.csv` of a baseline) and builds and tests without Moodwave-data.

## Current Status & Where to Look Next

**Version: v0.6** (4 Dec 2026). Pre-release; everything below v1 is groundwork.

| Version | Milestone |
|---|---|
| v0.1 | Grabber: scrobble sync into `scrobbles.db` (Nov 2026) |
| v0.5 | Listening history from ListenBrainz |
| **v0.6** | River v2; the scorer and the app are separate programs |
| v1 | First release: app (River, Splash) |

## Copyright

Copyright © 2026 Jens Kerger. All rights reserved: the code is published for viewing only, see `LICENSE`. An open-source licence is planned.
