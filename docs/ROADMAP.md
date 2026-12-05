# Moodwave Roadmap

What's planned, in order: granular for the current milestone, coarse further out. Work from the top.
Tick steps as they're done; when a milestone is complete, move it to **Recently done** and break the
next one down. Unscheduled ideas wait in `TODO.md`; items move from there into this doc when their
milestone comes up (one place at a time).

**Last updated:** 4 Dec 2026 · **Version:** v0.6 · **Working on:** v0.7 (your valence placements)

---

## Where we are

The engine scores a whole library (104k plays) on V, E, T, identically in Python and C#. Listening
history runs on ListenBrainz. Community tags are research-only (v0.5), so the **product chain is
Discogs-only** until crowd ratings exist. Discogs is strong on texture, so-so on energy, weak on
valence (ear labels 1/9). How big that gap is has not been measured yet: every baseline so far had
the tags in it.

## v0.6: the product chain stands on its own (done 4 Dec 2026)

Goal: a Discogs-only chain, matched via MusicBrainz IDs, with lanes fitted on it, identical in
Python and C#, and measured, so we know exactly what crowd ratings have to fix.

### A. Measure the Discogs-only chain ← now
- [x] `merge_sources.py --no-tags`: chain Discogs album → Discogs artist (+ lanes), no tag steps.
- [x] Freeze it as baseline `product_v0.6a` (`freeze_baseline.py`).
- [x] Diff against `merged_v2.4` (`baseline_diff.py`): per axis, per genre family, biggest movers.
- [x] Ear labels per axis (V, E, T) and coverage per level (% of plays at album / artist / unscored).
- [x] Write the findings into parametrics §1.6 (gap per axis, genres that suffer most).
- [x] **Valence anchors** (4 Dec 2026): `research/proposals/valence_anchors_v1.1.csv`, 75 albums reviewed (blank `v_jens` = agrees with `v_claude`; values are vetoes). Scored against tags, Discogs and the merged engine: parametrics §1.6.
- [x] Album overrides (4 Dec 2026): the anchors as an override layer in `merge_sources.py --overrides`; baseline `merged_v2.6`.
- [x] **Decided (4 Dec 2026): crowd ratings first** (v0.7), exceptions in between; no valence pass on Discogs styles. No open database carries usable mood data for commercial use (parametrics §1.6). *Data (anchors, leave-one-out): no global, per-genre or linear correction of Discogs valence beats Discogs as is; crowd ratings + overrides.*

### B. Discogs matching via MusicBrainz IDs
- [x] Release group → Discogs master from the MusicBrainz JSON dump (`research/brainz/release-group.tar.xz`, git-ignored): `research/scripts/musicbrainz/rg_discogs_extract.py` → `Output/sources/musicbrainz/rg_discogs.csv` (354,302 of 4.68 M release groups link to Discogs).
- [x] Release → release group for the library's 8,445 releases (MusicBrainz API, run on the Mac): `research/scripts/musicbrainz/mb_release_groups.py`; 8,439 found. 89.6 % of album plays carry a release MBID.
- [x] Join: release MBID → release group → Discogs master (`research/scripts/musicbrainz/mb_discogs_map.py`): 58 % of album plays reach a master.
- [x] Coverage and comparison with name matching: same master 45 %, name only 18 %, MBID only 10 %, different master 8 % (name matching right in almost all: ListenBrainz maps recordings to a canonical studio release, not the live album or compilation played).
- [x] Combine: name matching first, MBID as fallback (only albums whose plays agree on one release group, share ≥ 0.8): `merge_sources.py --mbid`.
- [x] Re-run step A with the combined matching (`product_v0.6b`): album-level energy 71 → 77 % of plays, anchors and ear labels unchanged, and the newly matched albums agree *less* with the tags than the artist fallback did. **Not adopted for scoring** (`--mbid` stays off); the MBID map is kept for registry keys and new music.

### C. Energy lanes on the product chain
- [x] Parov Stelar *The Princess* (Discogs: *Future Jazz / Jazzdance*, jazz lane, E −0.10): an album override (E +0.54), not a lane fix. Misfiled albums are exceptions; baseline `product_v0.6a_ov`.
- [x] Fit the lanes on the Discogs-only chain (`fit_energy_lanes.py`); anchors within ±0.15: 22 → 33 of 77; small gain on anchors, ear labels unchanged (parametrics §1.7a).
- [x] `data/lexicon/energy_lanes_v3.csv` for the product chain; v2 stays for research runs. Baselines `product_v0.6c`, `product_v0.6c_ov`.

### D. C# parity
- [x] Port lanes v2/v3 to `Scoring/EnergyLanes.cs` (map, knee, blended lane shares, umbrella lanes, soft membership); golden tests from Python (4 Dec 2026).
- [x] Album exceptions in C# (`AlbumOverride`, `--overrides`, last step of the chain).
- [x] Product chain in the C# scorer (`dotnet run -- --score --no-tags`, lanes v3).
- [ ] ~~MBID matching in C#~~ dropped: not adopted for scoring (step B).
- [x] Research chain: `compare_csharp.py --merged merged_v2.7` IDENTICAL on all 19,953 tracks (4 Dec 2026). The earlier mismatch was Python's version: before 3.12 `sum()` isn't compensated, so borderline coverage flips (Zaz, Deladap); `research/scripts/common/paths.py` now makes every Python sum like 3.12+ (= C# `PreciseSum`). Baselines from before 4 Dec built on Python 3.10 can differ in such borderline cases; `merged_v2.7` / `product_v0.6d_ov` are the rebuilt references.
- [x] Product chain: `compare_csharp.py --product product_v0.6d_ov` IDENTICAL on all 19,953 tracks.

### E. Docs and release
- [x] Parametrics v5.6: product chain, MBID matching, lanes v3.
- [x] Middle layer draft 3.7: registry = Discogs + crowd ratings + corrections; tag layer out of §6–§8.
- [x] README version table: v0.6 done; v0.7 broken down.

## v0.7: crowd rating, one rater

Goal: Jens places his most-played albums by ear with the A-B-C questions; the placements become references, exceptions and the first benchmarks, and the recipe is refitted on them.

- [x] Rating page (`scripts/rating/`, public: `build_rating_page.py` → `Output/rating/rating_page.html`, `publish_rating.py` → GitHub Pages at an unlisted path, `serve_rating.py` for a tunnel, `import_answers.py` → `Moodwave-data/ratings/`): questions per `crowd-rating.md` §3.2 (shift, spacing, edges, references from your own library, option D), V / E / T tabs, answers in the browser until exported, Import to continue on another device.
- [ ] **Valence:** place the most-played albums without an ear value (816 albums with ≥ 20 plays); every placement becomes a reference for the next question.
- [ ] Review the placements: consistent ones → exceptions table (V) and benchmarks; check the wording and the question flow (`crowd-rating.md` §3.4).
- [ ] Energy and texture: place the albums where the engine and the anchors disagree most.
- [ ] Fit on placements: `fit_energy_lanes.py` on benchmarks instead of anchors; valence exceptions from placements; measure against the step-A numbers (`anchor_eval.py`).
- [ ] Spec update: `crowd-rating.md` v0.x results (time per album, how often option D, agreement on re-asked albums).

## v0.8–v0.9: app on real data

- [x] Epoch layer (Python reference, `scripts/river/build_epochs.py`, 5 Dec 2026): full replay through the engine (parametrics §3–§7: decaying centroids, angles with the same-entity rule, evidence gates, state machine), snapshots per month and ISO week; a month splits into weeks only if every one of its weeks has enough data. First reading: 92 % of usable plays "fluid", rigidity almost never: the state thresholds need tuning (and the movement reframe).
- [x] River prototype (`scripts/river/river.html` → `Output/river/river.html`): monthly / weekly toggle with the fallback above; top 2–3 archetypes per period as lanes in a fixed order (bright above, dark below), the river rising and sinking with valence, braids for scattered periods, faded = too little data; ochre background, reworked palette.

- River and Splash on the product chain, local-first.
- Personal track corrections (parametrics §2.3).
- Snapshot pipeline and registry build from the CC0 dumps.

## Before v1 / any paid release (gates)

- **Remove the interim valence dead zone** in the River / Splash archetype assignment (`build_epochs.py --valence-deadzone`, rendering-spec §1) once valence comes from crowd ratings.

- **STOP: never make this repo public.** The data (lexicon, lanes, anchors, parameters) is in its files and its history. Public release = a **new** repo with the code only, fresh history, after the split (`TODO.md`, "Protecting the scoring").

- Data licensing (`TODO.md`): every shipped score from a source with commercial-use rights; legal
  view on parameters fitted on research-only data.
- GDPR / TDDDG review of opt-in contributions and crowd ratings.
- MetaBrainz / ListenBrainz terms for usage at scale.

---

## Inbox (sneak tasks in here)

Small or urgent things that don't fit the plan. Add a line with a date; at the next roadmap pass each
one is done right away, slotted into a milestone, or filed in `TODO.md`.
Format: `- [ ] (date) what, why it's pressing`

- [ ] (2 Dec 2026) Rotate the Spotify ClientSecret (leaked in commit 3d52ff3) and reset the ListenBrainz token.

## Recently done

- 5 Dec 2026: **repo split.** Public-safe code and docs stay in `Moodwave`; lexicon, research pipeline, proposals and the parametrics spec moved to the private `Moodwave-data`. C# build and Python paths point across. Public release still needs a fresh-history repo (README, STOP note).

- 4 Dec 2026: **v0.6 done.** Product chain measured, album exceptions, lanes v3, MBID matching tested (not adopted), middle layer draft 3.7, parametrics v5.6, C# port identical to Python on both chains; rating page (v0.7) ready.

- 2 Dec 2026: roadmap; `TODO.md` slimmed to an unordered backlog (old version in `archive/`); location periods spec split out.
- 2 Dec 2026: docs moved off Last.fm; community tags research-only (parametrics v5.5, middle layer draft 3.6); crowd-rating spec.
- 1–2 Dec 2026: Discogs energy review (lexicon v1.6), lanes refitted, baseline `merged_v2.4`.
- 1 Dec 2026: history moved to ListenBrainz; C# grabber on ListenBrainz; main artist per play.
