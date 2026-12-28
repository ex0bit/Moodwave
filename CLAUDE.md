# CLAUDE.md

This file provides guidance to Claude Code (claude.ai/code) when working with code in this repository.

Moodwave reads a listening history, places the music on three mood axes (valence, energy, texture: "V-E-T", each −1…+1) and draws the history as a timeline (the River) and radial art (the Splash, spec only so far). C# console app on .NET 10, plus Python scripts.

## Two repos

- `Moodwave` (this one) is **public**. `Output/` and `config.json` are git-ignored: they hold personal listening data and credentials.
- `Moodwave-data`, a sibling folder, is **private, always**: everything about the scores. It has its own `CLAUDE.md`; read that before working on them.

### What may go online

Everything in this repo is public: code, comments, docs, tests, commit messages and the `gh-pages` branch. So is this file.

The secret is how the V-E-T scores are worked out, **and any idea that would lead someone to it**.

| Allowed | Not allowed |
|---|---|
| That V-E-T exists, what the three axes mean, the archetypes and their colours | Anything about how a score comes about, is checked or will change |
| Reading finished scores from a baseline file and drawing them | Anything copied from `Moodwave-data` |
| River, Sphere and Splash: the full drawing rules | Plans, research, strategy |
| Loops and song ponds: the full rules, they only count plays | |
| The name Discogs, for credit or for the style in a pond's name | Naming anything the scores are based on |
| Listening data and exact scores on `gh-pages`, encrypted | The same unencrypted, anywhere; also passphrases, keys and `config.json` |

This table is public too: don't add examples of what is secret.

- No personal data in examples, tests or docs either: no real plays, counts, dates or memories of a listener. Make test data up.
- No paths, file names or scripts of `Moodwave-data`, beyond what the code here needs to run.
- **Before every commit, read every changed file in full, and the commit message, against this table.** Searching for words is not enough: hints hide in comments, version tables, tests and half-sentences. In doubt, leave it out, write it in `Moodwave-data` and ask.
- Pushed means public for good: rewriting the history doesn't remove old commits from GitHub.
- Only live code and the specs it implements belong here.

The app and the scripts here build, run and test without `Moodwave-data`.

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
dotnet run                                       # sync from ListenBrainz (network) into Output/scrobbles.db, then update loops, ponds and the River if plays changed; --full-sync forces a full pass
dotnet run -- --loops                            # loops, song ponds and pond names only, offline
dotnet run -- --river [--baseline NAME]          # River JSON and page from a scored baseline, offline
```

The Sphere prototype (rendering-spec §4): `python3 scripts/sphere/build_sphere.py [--days N]` writes `Output/sphere/sphere.html`. Like `Output/river/river.html`, it embeds listening history and scores: never publish a built page itself.

The Splash prototypes (rendering-spec §3): `.venv/bin/python scripts/splash/splash.py [--style … --period …]` (numpy), then `build_compare.py [--user NAME …]` for `Output/splash/compare.html`. The pictures are personal data too.

`--user NAME` works with every mode, with `build_epochs.py`, `build_sphere.py`, `splash.py` and `publish_site.py`, and uses another listener's library under `Output/users/NAME/`.

### Publishing

`python3 scripts/site/publish_site.py [--user NAME]` puts everything built for one listener online at `<owner>.github.io/Moodwave/<name>/`: a landing page that asks for the passphrase once, and `river/`, `sphere/` behind it. It **force-pushes the public `gh-pages` branch by default**, which is always a single commit; `--no-push` commits only, `--out DIR` writes files for a look on localhost.

- A folder of the library with a `page.json` goes online encrypted as a whole, HTML included (`locked.html`). Use that for every page that isn't about the River, Sphere or Splash.
- The other templates go online in clear and must never hold data. Everything about a listener goes into the encrypted `*.json` files.
- `unlock.js` is put into every page in place of the `UNLOCK` marker. In a local build the marker stays a comment and the data is embedded.
- Controls that change the drawing carry the class `adjust`. Only the owner (`master`, the ListenBrainz user in `config.json`) sees them online; give new controls that class.

## Architecture

Data flow: ListenBrainz → `Tools/ListenBrainzSync` → `scrobbles.db` → scores (private) → frozen baseline in `Output/baselines/<name>/` → `River/` → JSON inserted into the `scripts/river/river.html` template.

Two C# projects here: `Core/` (Norm v1, scrobble store, CSV, exact sums) and the app (root project). Nothing about how music is scored goes into either; the scores file is the only connection.

The River reads `track_vectors_merged.csv` from a frozen baseline. Baselines are never overwritten; `Output/baselines/current.txt` names the one to draw (without it: the newest).

**River** follows `docs/rendering-spec.md` §2: overlapping windows, density hills, streams, splits. It is deterministic.

**Loops and song ponds** follow `docs/loops-and-ponds.md`: plays only; V-E-T and styles just name the ponds. They write `Output/work/loops.json`, which the River reads, so they run first. `pond_names.json` (one per library) holds the names given and can't be rebuilt: never delete it. The same goes for `currents.json`, the hashes of the River's currents (rendering-spec §2.3).

### C# must match Python exactly

The Python code is the reference, and the C# is a port. A change to the math goes into both, followed by the parity check:

| C# | Python reference | Check |
|---|---|---|
| `River/` | `scripts/river/build_epochs.py` | `python3 scripts/river/build_epochs.py && dotnet run -- --river && python3 scripts/river/compare_csharp.py` |
| `Loops/` | `scripts/loops/loops.py`, `pond_names.py` | `python3 scripts/loops/compare_csharp.py [--user NAME]` |
| `Core/Tools/Normalizer.cs` | `scripts/common/norm_v1.py` | both run `data/normalization/norm_v1_vectors.json` |

This is why `PreciseSum` (Python's compensated `sum()`), `PyCompat` (Python's rounding, bisect and `most_common` ordering) and the explicit sort and tie-break orders exist. Don't replace them with plain `Sum()`, `Math.Round` or LINQ equivalents. Golden values in the tests come from the Python side.

### Norm v1 keys

Every artist, album and track key goes through Norm v1 (`docs/normalization.md`). In Python use `norm_v1.py`, never `lower()` or `casefold()`. The vectors file is the authority; any rule change bumps `norm_version` and means rebuilding everything stored under the old keys.

## Constraints

- The listening history comes from ListenBrainz only. Name no other scrobble service in code, data or docs.
- Moodwave describes the music, never the person: no wording in the UI or docs that reads as a mood, clinical or mental-health verdict.
- `Directory.Build.props` turns SourceLink off because this repo uses SHA-256 git object ids, which break it. Leave it off.
