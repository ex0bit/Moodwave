# Crowd-sourced V-E-T Rating System

**Status:** design, 3 Dec 2026 (questions on the device, recipe loop, suggestions). **Target: Moodwave v1.**
**Touches:** registry (`cloud-middle-layer.md` §7–§8), engine calibration (`continuous-vet-parametrics.md`), energy lanes (`data/lexicon/energy_lanes_v2.csv`), app UX.

---

## 1. Idea

People place albums on the three mood axes by **comparison**, not by number: *"Which of these three is the most energetic?"*, repeated in rounds that get finer each time. Albums that collect enough consistent answers become **benchmarks**: albums whose position on an axis is measured by listeners instead of inferred from tags, styles or audio features.

Why this is stronger than any signal we compute:

- **Perception is the ground truth.** Moodwave describes how music *feels*. BPM, loudness and AcousticBrainz arousal are stand-ins for "how energetic does this feel"; the crowd measures it directly.
- **One method for all three axes.** The same task works for valence and texture, where audio features help little.
- **Comparisons are reliable; absolute ratings are not.** "A, B or C?" gets consistent answers. "Rate from −1 to 1" does not: every person uses the scale differently (comparative judgment, Thurstone / Bradley–Terry).
- **It plugs into what exists.** Benchmarks are exactly what the energy-lane anchors are (`x1…x5 (=value)` in `research/proposals/energy_lanes_v3.csv`), measured instead of set.

The engine stays: the crowd will never rate the long tail. **The crowd calibrates the engine; the engine scores everything else.**

## 2. Scope

| | v1 | later |
|---|---|---|
| Unit | albums (Discogs master / registry album key) | artists, single tracks |
| Axes | E, V, T, asked one axis at a time | combined tasks |
| Raters | opted-in app users, anonymous | trusted-rater tiers |
| Use of results | anchors, lexicon calibration, evaluation set | direct score overrides at scale |

Raters only rate albums they **know** (from their own history, or confirmed "I know this one"). A short preview may help recall but is not required in v1 (preview rights per platform are an open question).

## 3. The task

### 3.1 Placement (main task)

The target album is shown with **three reference albums** whose position on the axis is already known (benchmarks or seed anchors):

> *Energy: which of these is **Album X** closest to?*  ( A ) ( B ) ( C ) · *can't say*

The references are ordered on the axis (low, middle, high). The answer narrows where X sits.

### 3.2 Three rounds of granularity

| Round | References | Answer means |
|---|---|---|
| 1 coarse | spread over the whole axis (e.g. −0.7 / 0 / +0.7) | which third of the axis |
| 2 medium | around the round-1 answer (±0.35) | which part of that third |
| 3 fine | close neighbours in the same lane/genre (±0.12) | the exact spot among similar music |

Three answers place an album to about ±0.1, the resolution of the energy-lane bands. A rater can stop after any round; later rounds can come from other raters.

**Albums the snapshot already scores** skip the coarse round. The window centres on the current score `x` plus a random shift, and each answer becomes the next centre:

| Question | Spacing A–B–C | Random shift | Slot window for references |
|---|---|---|---|
| 1 | 0.2 | up to ±0.2 | ±0.1 |
| 2 | 0.1 | up to ±0.1 | ±0.05 |
| 3 | 0.05 | none | ±0.025 |

Example: *The Marshall Mathers LP* scores E 0.4, shift 0: A 0.2, B 0.4, C 0.6; the reference for A comes from 0.1–0.3, B from 0.3–0.5, C from 0.5–0.7. The shift means raters reach the same spot from different starting windows, so their agreement means something, and the middle option doesn't just confirm our own guess.

**Picking the reference albums** (on the device, values clipped to −1…1, the rated album itself excluded):
1. **A and C first:** from the rater's own history, albums whose score on that axis lies in the slot window; the most-played one wins.
2. **B second:** the album in B's window that sits closest to the midpoint of the chosen A and C; play count only breaks ties. This keeps the distances A–B and B–C even, even when A or C landed off-centre.
3. **Fallback:** a slot the history can't fill takes an album from the snapshot's reference set (benchmarks first, then widely played albums).
4. In question 3, prefer references from the same lane or genre (close neighbours).

**Option D in question 1: "none of these".** When none of A, B, C fits, the rater says where the album belongs instead:
- **Pick an album from your own history** that fits better: a search over the rater's own library (small, local, music they know); never a list of the whole catalogue. The picked album's snapshot score becomes the answer, and the next question centres there.
- **Or just a direction:** "much lower" / "much higher", if no album comes to mind. The next question restarts with question 1's spacing on that side.

D answers mean the engine is far off for that album. They are **not** used to fit the lanes (one far miss would pull a whole lane off balance); once several raters agree, the album goes onto the override list (§5) as a square exception, and the lane stays as it is.

**Near the edges** (`|x| ≥ 0.85`) question 1 already uses question 2's spacing, shift and windows, and question 2 uses question 3's; there's no room for wide steps there.

### 3.3 Ordering (secondary task)

Three albums without known positions: *"Order these from calmest to most intense."* This yields pairwise comparisons between unplaced albums and connects regions where no benchmarks exist yet (new genres, the long tail).

### 3.4 Axis wording (shown with examples, never as numbers)

| Axis | Low end | High end | Onboarding examples |
|---|---|---|---|
| Energy | calm, still, slow | intense, driving, loud | Nick Drake *Pink Moon* ↔ Slayer *Reign in Blood* |
| Valence | dark, sad, tense | bright, happy, warm | (to be chosen by ear) |
| Texture | organic, grounded, acoustic, raw | synthetic, polished, electronic sheen | Bob Dylan *Freewheelin'* ↔ Depeche Mode *Violator* |

Texture needs the most explanation; the onboarding shows one pair per axis and a "what does this mean?" link. Wording is tested with testers before v1.

## 4. From answers to positions

1. **Each answer becomes comparisons.** "X is closest to B (middle)" means X is above A and below C; "can't say" adds nothing.
2. **Model.** A Bradley–Terry / Thurstone model (or TrueSkill for incremental updates) per axis estimates every album's position and its uncertainty from all comparisons. Benchmarks and seed anchors pin the scale to −1…+1, so results are on the same scale as the engine.
3. **Rater weight.** Every session contains a few **gold questions** (placements of firm benchmarks). Raters who agree with them get more weight; raters who answer at random fade out. Repeated triads check consistency.
4. **Status of an album per axis:**

| Status | Rule (starting values, to be tuned) |
|---|---|
| candidate | any answers |
| provisional | ≥ 8 answers from ≥ 5 raters, 90 % interval ≤ ±0.25 |
| **benchmark** | ≥ 20 answers from ≥ 10 raters, 90 % interval ≤ ±0.12, gold agreement ≥ 80 % |

Benchmarks can lose their status if new answers widen the interval (e.g. a reissue confuses raters).

## 5. What benchmarks are used for

1. **Anchors for calibration.** `fit_energy_lanes.py` fits each lane's map on anchors today; with benchmarks it gets dozens per lane instead of five set by hand, and the same method extends to valence and texture. Lanes whose order is wrong (folk, classic rock) can then be fitted, not just shifted.
2. **Lexicon and Discogs-value tuning.** Benchmarks tell which tags and styles sit too high or low (the way the Discogs energy review used anchors), so the coefficients improve for every album, including those nobody rated.
3. **Evaluation set.** Benchmarks replace the 49 personal ear labels as the measure for every engine change (baselines report agreement with the benchmark set).
4. **Direct scores (v2).** A benchmark album's measured position can replace or blend with its engine score in the registry: `score = w · crowd + (1 − w) · engine`, `w = n / (n + k)`. Provenance `crowd`.

**The recipe loop.** Ratings never write into the public snapshot directly. They teach the recipe, the recipe scores everything:

1. The middle layer stores the answers (a mailbox, private).
2. The builder aggregates them into benchmarks (§4).
3. Benchmarks are the fit targets for the energy lanes, valence corrections and lexicon values (points 1–2).
4. The refitted recipe rescores the whole catalogue; the new snapshot ships results only.

Ratings for 50 rap albums correct the rap lane, so every rap album moves, rated or not. **Blind spots:** where the recipe still misses a benchmark by a wide margin after the refit (it can't express that album, e.g. a dark album whose styles read as bright pop), the snapshot carries the crowd value for that album as an override (point 4, capped list). Each override is also a to-do for the recipe. Recipe, benchmarks and raw answers stay private; the overrides make the public scores hard to fit back to the recipe.

## 6. Choosing what to ask

**Questions are generated on the device** from the snapshot: the album's current score, reference albums with known positions (from the rater's **own history** wherever possible, else the reference set in the snapshot), and gold questions shipped with the snapshot. The middle layer only receives answers.

The engine knows where it is unsure; questions go there first:

- **Source disagreement:** tags and Discogs place an album on different sides (e.g. Discogs valence vs tag valence; texture disagreements).
- **Thin lanes:** lanes with few anchors (metal, punk, ambient, reggae, R&B as of Dec 2026).
- **Reach:** albums many users have played (a benchmark there helps many timelines).
- **Not** albums that are already clear, and never the same rater on the same album twice per axis.

### 6.1 Albums the registry doesn't know

The rater suggests them: picked from their own history (never typed), sent with the MusicBrainz / Discogs ID the device already has, and placed on the way in with the same A-B-C against known albums. Once enough raters suggest the same album, the builder adds it to the next snapshot with its first crowd position.

## 7. Quality and abuse

- Contributions go through the registry's trust rules (`cloud-middle-layer.md` §8): quarantine, promotion only on consensus, hard caps.
- Gold questions and rater weights (§4) make random or malicious answering cheap to detect.
- Rate limits per install; no reward that makes speed pay (no points for volume).
- **Bias tracking:** answers are stored with the rater's coarse familiarity ("know this album well / a bit"); benchmarks whose answers split by rater group are flagged for review rather than averaged.

## 8. Privacy and licensing

- A rating needs no listening history on the server: only album key, axis, task, answer, and an anonymous rater id per install.
- Explicit opt-in; the device may use the local history to *choose* albums the user knows, but the history never leaves the device.
- **The opt-in text says plainly:** what is sent (only the rating: album, axis, answer; no listening history, no account), that it is anonymous, and that ratings help improve Moodwave, including its **paid features and commercial licensing**. Privacy is a cornerstone, so the text is short and honest rather than legal boilerplate.
- Check in the GDPR review: a persistent per-install id makes ratings pseudonymous rather than anonymous. If needed, rotate the id or drop it after aggregation.
- Contributors grant the project a licence to use, combine and relicense their ratings (stated at opt-in), so benchmarks can ship in the registry snapshot. The dataset itself is **not** CC0: its outbound licence is open (`TODO.md`, Data licensing): free for FOSS use with attribution, commercial use under a paid licence.
- GDPR / TDDDG: covered by the same one-time review as anonymous score contributions (README, "Gated on agreements").

## 9. Data model

```sql
-- middle layer (append-only)
rating_events (
  id          integer primary key,
  rater       text not null,        -- anonymous per-install id
  axis        text not null,        -- v | e | t
  task        text not null,        -- place | order | suggest
  target      text,                 -- album key (place)
  refs        text not null,        -- album keys shown, low -> high (place) or as shown (order)
  answer      text not null,        -- chosen ref / ordering / 'skip' / 'none:<album key>' / 'none:lower|higher'
  round       integer,              -- 1..3 (place)
  shift       real,                 -- random window shift applied (place)
  familiarity text,                 -- well | some
  created     integer not null
);

-- registry snapshot (rebuilt by the builder)
crowd_scores (
  album_key   text not null,
  axis        text not null,
  value       real not null,        -- -1..+1, engine scale
  ci90        real not null,        -- half-width of the 90 % interval
  answers     integer not null,
  raters      integer not null,
  status      text not null,        -- candidate | provisional | benchmark
  primary key (album_key, axis)
) without rowid;
```

## 10. Roadmap

| Version | Step |
|---|---|
| **v0.x** (now) | Prototype with one rater (Jens), built 4 Dec 2026: `scripts/rating/` (page built locally, references from the anchors, exceptions and earlier placements; published on GitHub Pages): a rating page in the placement format, seeded with the energy-lane anchors (their `=values` become provisional benchmarks), first used for the open texture question (tags vs Discogs). Tests the wording and the three rounds. |
| **v1** | In-app rating for E, V, T; middle-layer collection and aggregation; benchmarks in the registry snapshot; used as anchors, for lexicon tuning and as the evaluation set. |
| v2 | Direct crowd scores in the registry (§5.4); artist and track level; trusted-rater tiers. |

## 11. Open questions

- Previews: which platform's 30-second previews may be shown, and is it needed at all for albums the rater knows?
- Minimum numbers for *benchmark* (§4): tune on the prototype and the first testers.
- Album vs edition: rate the master (all editions) or let raters flag a live/remix edition as different?
- Does a rater's own taste skew placements systematically (a metal fan's "intense" vs a pop fan's)? Measure once data exists (§7).
