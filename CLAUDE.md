# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Moodwave reads a listening history, places albums and artists on three mood axes (valence, energy, texture: "V-E-T", each −1…+1) and draws the history as a timeline (the River) and radial art (the Splash, spec only so far). C# console app on .NET 10, plus Python scripts.

## Two repos

- `Moodwave` (this one) is **public**. `Output/` and `config.json` are git-ignored: they hold personal listening data and credentials.
- `Moodwave-data`, a sibling folder, is **private, always**: the scorer, its data, research, ratings and plans. It has its own `CLAUDE.md`; read that before scoring work.

Never copy scorer code, values, plans or personal data from there into this repo, and don't describe here how the scoring works (sources and their order, corrections, constants, match rules). Only live code and the specs it implements belong here.

The app builds and tests without `Moodwave-data`. Folder overrides: `MOODWAVE_CODE` (scorer and research pipeline finding this repo), `MOODWAVE_DATA` (`scripts/` finding the private one).

## Commands

Run from the repo root.

```bash
dotnet build
dotnet test
dotnet test --filter "FullyQualifiedName~RiverTests"                        # one class
dotnet test --filter "FullyQualifiedName~RiverTests.Round_MatchesPython"    # one test
python3 scripts/common/norm_v1.py                                           # Norm v1 vectors, Python side
```

App modes (`Program.cs`):

```bash
dotnet run                                       # sync from ListenBrainz (network) into Output/scrobbles.db; --full-sync forces a full pass
dotnet run -- --river [--baseline NAME]          # River JSON and page from a scored baseline, offline
```

The Sphere prototype (rendering-spec §4): `python3 scripts/sphere/build_sphere.py [--days N]` writes `Output/sphere/sphere.html`. Like `Output/river/river.html`, it embeds listening history and scores: never publish a built page itself.

`--user NAME` works with every mode, with `build_epochs.py`, `build_sphere.py` and `publish_site.py`, and uses another listener's library under `Output/users/NAME/`.

Rating pages: built by the private repo (see its `CLAUDE.md`) from the public template `scripts/rating/rating_page.html`; collected answers go through `import_answers.py`.

### Publishing

`python3 scripts/site/publish_site.py [--user NAME]` puts everything built for one listener online at `<owner>.github.io/Moodwave/<name>/`: a landing page that asks for the passphrase once, and `river/`, `sphere/`, `rating/` behind it. It **force-pushes the public `gh-pages` branch by default**, which is always a single commit; `--no-push` commits only, `--out DIR` writes files for a look on localhost.

- Templates go online in clear and must never hold data. Everything about a listener goes into the encrypted `*.json` files.
- `unlock.js` is put into every page in place of the `UNLOCK` marker. In a local build the marker stays a comment and the data is embedded.
- Controls that change the drawing carry the class `adjust`. Only the owner (`master`, the ListenBrainz user in `config.json`) sees them online; give new controls that class.

## Architecture

Data flow: ListenBrainz → `Tools/ListenBrainzSync` → `scrobbles.db` → private scorer → `track_vectors_*.csv` in `Output/work/` → frozen baseline in `Output/baselines/<name>/` → `River/` → JSON inserted into the `scripts/river/river.html` template.

Three C# projects: `Core/` (Norm v1, scrobble store, CSV, exact sums; public), the app (root project) and the scorer (private). App and scorer both reference Core and **never each other**; the scores file is their only connection. Nothing about how music is scored goes into Core or the app.

The River reads `track_vectors_merged.csv` from a frozen baseline. Baselines are never overwritten; make a new name.

**River** follows `docs/rendering-spec.md` §2: overlapping windows, density hills, streams, splits. It is deterministic.

### C# must match Python exactly

The Python code is the reference, and the C# is a port. A change to the math goes into both, followed by the parity check:

| C# | Python reference | Check |
|---|---|---|
| `River/` | `scripts/river/build_epochs.py` | `python3 scripts/river/build_epochs.py && dotnet run -- --river && python3 scripts/river/compare_csharp.py` |
| `Core/Tools/Normalizer.cs` | `scripts/common/norm_v1.py` | both run `data/normalization/norm_v1_vectors.json` |

This is why `PreciseSum` (Python's compensated `sum()`), `PyCompat` (Python's rounding, bisect and `most_common` ordering) and the explicit sort and tie-break orders exist. Don't replace them with plain `Sum()`, `Math.Round` or LINQ equivalents. Golden values in the tests come from the Python side.

### Norm v1 keys

Every artist, album and track key goes through Norm v1 (`docs/normalization.md`). In Python use `norm_v1.py`, never `lower()` or `casefold()`. The vectors file is the authority; any rule change bumps `norm_version` and means rebuilding every score table.

## Constraints

- Community tags (`Output/sources/tag_archive/`) are a frozen, read-only archive for **research only**. They must never reach the product chain or anything shipped, not even as derived scores.
- Last.fm's API has needed a paid account since 1 Dec 2026. `LastFmClient` and `TagSync` run only with `--lastfm-tags`; don't build on them, and don't name the old service in new code, data or docs.
- Moodwave describes the music, never the person: no wording in the UI or docs that reads as a mood, clinical or mental-health verdict.
- `Directory.Build.props` turns SourceLink off because this repo uses SHA-256 git object ids, which break it. Leave it off.
