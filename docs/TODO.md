# Moodwave TODO

The **unordered backlog**: ideas, open questions and work items that aren't scheduled yet. One or two
lines each, with a pointer to where the detail lives. When a milestone comes up, items move from here
into `ROADMAP.md` and get broken down there; an item lives in one place at a time.
Findings and research notes go into the specs, not here. The full list before 2 Dec 2026, with the
research notes it carried, is in `archive/TODO-2026-12-02.md`.

---

## Engine and scoring

- [ ] **Valence without community tags.** Discogs carries little mood (ear labels 1/9). Options: crowd ratings (main path), a valence lexicon for Discogs styles, user corrections. Parametrics §1.6.
- [ ] **Challenge the energy offsets** (δ_E 0.30 tags / 0.40 Discogs) with crowd ratings and first users' labels. Parametrics §1.4a.
- [ ] **Parent-album fallback:** live, remaster, deluxe editions borrow from the original album before the artist (Jan Delay *Mercedes-Dance-Live* → *Mercedes Dance*). Parametrics §2.
- [ ] Discogs album outranks the artist fallback; watch cases like Clueso *Tanzen*. Parametrics §2. The MBID test (v0.6 B) points the same way: a single Discogs album's few labels are noisier than the artist's aggregate.
- [ ] Idea: compilations and live albums scored per track from each song's original album (ListenBrainz's canonical release → its Discogs master), instead of the compilation's generic labels.
- [ ] Registry keys: Discogs master / MusicBrainz release group IDs as album identity (snapshot, exceptions table), names only as fallback.
- [ ] Within-album energy residual (Deezer gain, ISRC mastering year) as an energy refinement; `research/scripts/deezer/deezer_gain_detrend.py`.
- [ ] AcousticBrainz: at most a one-way "aggressive raises energy" signal; needs more labels. Findings: `archive/TODO-2026-12-02.md`.
- [ ] Single-song accuracy (heavy-repeat songs, highlight reel): album data, corrections. Parametrics §2.1.
- [ ] Lexicon review list (`data/lexicon/README-Lexicon.md`); decide what `confidence` means or drop it.
- [ ] Test the cross-artist angle variant and the recalibration state (parametrics §4, §9.2).
- [ ] Engine itself in C#: scoring signature + angle weights (§4), centroids, SEV, states.

## Code and tooling

- [ ] `Program.cs`: find the repo root via `Moodwave.csproj` (or paths in `config.json`), print the DB path at startup; today a run from another build folder silently creates a new DB.
- [ ] Remaining sync items in `handoff.md`.
- [ ] Test vectors for the Discogs loose/part match keys; measure the Discogs table size for a full snapshot.
- [ ] Highlight extractor for persona payloads incl. whiplash score and `known` flags (`moodwave-ai-personas.md` §5.3); measure payload sizes.

## App and rendering

- [ ] **Personal track corrections** ("much harder / calmer / darker / brighter"), local override, later contribution. Parametrics §2.3; case: PJ Harvey *50ft Queenie*.
- [ ] **Location periods:** manual "Where were you?" editor, strict hints. Spec: `location-periods.md`.
- [ ] River and Splash on real data (`rendering-spec.md`).
- [ ] **"Shake things up a little" mix (paid, next to Eras in Reverse):** from where you are now (direction on the unit sphere, parametrics §1) to a chosen point elsewhere: the opposite, or the user flips only some axes (e.g. valence and energy, keep texture). A path, not a jump: start near the current state and walk along the great circle, so the first songs still meet you where you are. Candidates by angle, computed on the device (no AI needed): from your own history, and later from the registry's album scores for music you've never played (needs a representative track per album). Optional AI pass only on a short candidate list (sequencing, a name, one line per pick). No mood-fix framing: offered, never pushed (`product-spec.md` §3).
- [ ] **Top-five lists** (High Fidelity style): per era, per axis, per persona ("top five songs you played at 3 a.m. in 2016"); as share cards and as persona material.

## Framing

- [ ] **Reframe the docs from mood to movement** (`moodwave-in-plain-words.md`, "What it can show"): Moodwave doesn't read how you feel; it shows whether you're moving or stuck, inward or outward, steady or restless. Rephrase product spec, rendering spec (River, archetypes), personas and README around that, once the first real River shows how far it holds.

## Personas

- [ ] Write up persona-D and persona-E.
- [ ] Calibration samples for persona-A and persona-C, plus a kind-mode sample per persona.
- [ ] Tone choice before each review ("Full roast" / "Be kind about this one"); `kind` suggested on the hard-times signal.
- [ ] **The "be nice" guard is too strong again:** a chosen roast is a real ROAST. Loosen the shared rules (`moodwave-ai-personas.md`, Shared Rules 7 and 12) so they protect the subject (real hard times), not the intensity.
- [ ] Idea: **"Toast me"** mode, the opposite of a roast: the personas celebrating your taste, just as specific and just as over the top.
- [ ] Benchmark voice quality on cheap vs. frontier models (sets 2¢ vs ~5¢ per review, `product-spec.md` §4).
- [ ] `signals.hard_times` on the device; tune on a reference listener's history (private).

## Crowd rating (v1)

Spec: `crowd-rating.md`. The one-rater prototype is scheduled in `ROADMAP.md`.

- [ ] Axis wording and onboarding examples per axis (texture needs the most care); test with testers.
- [ ] Aggregation: Bradley–Terry / Thurstone per axis, gold questions, rater weights, benchmark thresholds.
- [ ] Generalize `fit_energy_lanes.py` to fit on benchmarks, and to valence and texture: benchmarks are weighted anchors (weight from `ci90`); fit target = album position, input = the product chain's pre-lane album score; albums with mixed lanes enter every lane with their share (one joint fit); keep the knee fixed or fit it non-linearly; shrink toward the current lane parameters when a lane has few benchmarks; large residuals become the override list.
- [ ] Open: previews (which platform, needed at all?), master vs edition, rater-taste bias.

## Middle layer

- [ ] **Draft 3.7:** registry = Discogs + crowd ratings + corrections; tag layer out of §6–§8; Catalogue Worker and tag contributions removed.
- [ ] **Snapshot = lookup table, built from two private sources:** the recipe's scores for the covered albums (top N by plays, or all Discogs masters if the size allows: ~2 M albums × a few bytes ≈ 20–30 MB) **plus the exceptions table, always pinned** (an exception never drops out because its album falls below the cut). The exceptions table (`album_overrides`, later fed by crowd overrides) stays the private source of truth with provenance; in the public snapshot exceptions are ordinary rows, not flagged.
- [ ] Snapshot pipeline (§6): 12-byte `WITHOUT ROWID` snapshot, weekly diffs, daily delta, private bucket with signed URLs.
- [ ] Normalization spec v1 with cross-platform test vectors (§5.5); `norm_version` in every snapshot.
- [ ] Collision rejection at promotion via master keys (§5.4); artist table and per-axis angle mask (§6.1–§6.2).
- [ ] `rating_events` collection and `crowd_scores` in the snapshot.
- [ ] Attestation tiers for contributions (store app vs. open-source builds), §7.
- [ ] Onboarding: explicit opt-in for contributions and crowd ratings (§9.2).
- [ ] Decide: gated registry (signed URLs) vs. open data (§13.3).

## Data licensing and outreach (before any paid release)

- [ ] Every shipped score from a source with commercial-use rights (Discogs CC0, MusicBrainz core CC0, crowd ratings licensed to the project at opt-in, users' own data). Research-only: the community tag archive, MusicBrainz tags (NC). AcousticBrainz: check its licence before any product use.
- [ ] Legal view on lexicon values and parameters (offsets, lanes) fitted on research-only data.
- [ ] **Licensing model (direction, 3 Dec 2026):** code under **AGPL-3.0**, plus a **commercial licence** for anyone who wants to use it without AGPL's obligations (dual licensing). Needs: copyright on all code with the project, so a **contributor licence agreement** (CLA) for outside contributions; a `LICENSE` file (the repo has none yet, which legally means "all rights reserved"). Free for FOSS with attribution, commercial use pays: that is dual licensing, not a non-commercial clause (a non-commercial licence wouldn't count as open source).
- [ ] **Protecting the scoring (direction, 3 Dec 2026):** split the repo at v1: engine, sync and rendering public; lexicon, lanes, anchors and fitted parameters in a private data repo (fresh public history, not this repo flipped). The registry snapshot ships **results** (album / artist V-E-T), never the correction models; the device stays transparent ("Damien Rice is why your River dips"). Snapshot = the most-played head of music, so onboarding is fast and offline; gaps go to the server as anonymous lookups (privacy note in the middle-layer doc) and tell the builder what to add next. Rating tasks ship with the snapshot, answers go back. A copied snapshot goes stale as crowd ratings improve it; per-user watermarks and the EU database right cover the rest.
- [ ] **Licence of the crowd-rating dataset and the registry:** not CC0. Options: ODbL (share-alike for databases), CC BY-NC plus a commercial licence, or gated (`cloud-middle-layer.md` §13.3).
- [ ] Opt-in text: contributors license their ratings to the project (use, combine, relicense); one GDPR / TDDDG review of contributions and crowd ratings.
- [ ] MetaBrainz / ListenBrainz: terms for usage at scale; whether they want to support a one-person project.
- [ ] Last.fm only if it returns as an optional connector: central Pro key through the gateway, terms for many users (`cloud-middle-layer.md` §4.1, §13.1).
