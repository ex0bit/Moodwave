# Moodwave Rendering Specification (Renderer 1.0, draft)

**Status:** draft, 29 Nov 2026; River visual language 6 Dec 2026. **Where the River stands (6 Dec 2026):** the core is built (streams, substreams, sector colours and names, splits with islands, honest gaps); movement and ponds wait for state tuning; turbulence is parked (§2.4); haze, glow and exploration come after v1. The **presentation layer** of the three-layer architecture (`continuous-vet-parametrics.md`, "Architecture"). It turns engine output (scores, states, snapshots) into visuals. Visual changes never change the analysis.
**Source:** the archetype matrix and the River/Splash design from the original design notes, translated from the old 3-bit model to the continuous v5.x engine.

**Ground rules**
- **The River is the analytical view;** it should be readable (time on one axis, honest gaps, labeled states).
- **The Splash is art:** an abstract, shareable thumbprint of a period. It is not meant for reading exact values; radial shapes are notoriously hard to judge quantitatively.
- Visual mappings below are **design hypotheses** to test with users.
- **Moodwave describes the music, never the person.** Your mood shapes what you listen to, but the music can't tell you what your mood is: it only works one way. So nothing here is a reading of how someone feels, and no visual carries a score, a verdict or a clinical word.

---

## 1. The eight archetypes

Each archetype (family) is one octant of the V-E-T cube, identified by the **signs** of the scores (`−` = negative half, `+` = positive half). The table gives each family's core name; the names for the inner and outer parts of each octant follow below.

| Signs [V,E,T] | Family (core name) | Typical sound | Color |
|:---:|---|---|---|
| − − − | Nostalgia (Melancholic Nostalgia) | indie folk, sad acoustic, bittersweet piano, depressive lo-fi, slow doom | royal ink blue `#23409e` |
| − − + | Void (The Deep Void) | dark ambient, drone, slowcore, melancholic post-rock, sad trip-hop | dark charcoal `#4b4f59` |
| − + − | Catharsis (Defiant Catharsis) | punk, metal, hardcore, grunge | screaming red `#ff1820` |
| − + + | Friction (Anxious Friction) | breakcore, industrial techno, dark club, math rock, glitch | neon green `#39e05a` |
| + − − | Serenity (Cozy Serenity) | warm jazz, soft acoustic, bossa nova, mellow soul | gold `#eab63a` |
| + − + | Euphoria (Dreamy Euphoria) | dream pop, shoegaze, ambient house, chillwave, liquid drum & bass | saturated violet `#8a2be2` |
| + + − | Adrenaline (Candid Adrenaline) | pop-punk, ska, rock 'n' roll, garage rock, brass & funk, uplifting indie rock | punchy orange `#f8741f` |
| + + + | Triumph (Resonant Triumph) | festival EDM, eurodance, hyperpop, synthwave, epic orchestral | bright indigo `#8f8cf2` |

**Texture rule for examples (and for the lexicon):** T− = **tactile** (you can hear hands, strings, skins, amps, breath, a room: acoustic, organic, dry, raw, close, and also loud and distorted); T+ = **ethereal** (the sound floats, glides and blurs: electronic, synthetic, spacious, dreamlike or orchestral wash). Electronic production counts as T+ even when it's dense and punchy (EDM, industrial techno); played instruments count as T− whether they're soft (folk, piano) or brutal (distorted guitar, punk). Where the two ideas conflict, production (acoustic vs. electronic) wins for v1; whether "spaciousness" should become its own signal is a question for the lexicon check (parametrics §9.1).

**Fixed 29 Nov 2026.** The legacy table had been written mood-first: names and example genres fit valence and energy but were never checked against the texture definition. Corrections:
- **EDM, eurodance and hyperpop** moved from Pure Adrenaline (T−) to Anthemic Triumph (T+). Pure Adrenaline now holds the tactile high-energy sounds (pop-punk, ska, rock 'n' roll, brass & funk, uplifting indie rock, the latter moved from Anthemic Triumph).
- **Melancholic Nostalgia and The Deep Void swapped octants** (names, examples and colors travel together): sad acoustic, folk and piano are tactile (− − −); a "void" is spacious and atmospheric (− − +). Dark ambient now sits with the Void. Slow doom and lo-fi (heavy, raw) moved to the tactile side.
- **Industrial techno** moved from Aggressive Catharsis (T−) to Anxious Friction (T+); **ambient house** from Cozy Comfort (T−) to Dreamy Euphoria (T+).

**Assignment by octant (6 Dec 2026).** A play's family is its octant, by the signs of V, E, T. The archetypes are defined by their corners (±1 on every axis); an album that lands in the wrong octant is fixed by ear (album exceptions), never by moving borders. Energy means **intensity** (how hard the music pushes: voice, volume, drive), not danceability.

**Names: 512 sectors (6 Dec 2026).** Each axis has 8 bins of 0.25, so each octant holds 4×4×4 sectors with a step per axis from 1 (next to zero) to 4 (at the edge). The sum of the three steps sets the tier: 3–4 **inner** (the middle sector and its three neighbours), 11–12 **outer** (the corner and its three neighbours), everything else **core**.

| Octant | Inner | Core | Outer |
|---|---|---|---|
| − − − | Hazy Nostalgia | Melancholic Nostalgia | Sorrowful Nostalgia |
| − − + | Enter The Void | The Deep Void | Beyond The Void |
| − + − | Calm Catharsis | Defiant Catharsis | Relentless Catharsis |
| − + + | Mellow Friction | Anxious Friction | Frantic Friction |
| + − − | Vivid Serenity | Cozy Serenity | Velvet Serenity |
| + − + | Bittersweet Euphoria | Dreamy Euphoria | Hypnotic Euphoria |
| + + − | Cautious Adrenaline | Candid Adrenaline | Pure Adrenaline |
| + + + | Reluctant Triumph | Resonant Triumph | Anthemic Triumph |

Family nouns (Nostalgia, Void, Catharsis, Friction, Serenity, Euphoria, Adrenaline, Triumph) label the octant; legends show families, hovers show sector names.

**INTERIM, remove before release: valence dead zone.** Plays with |V| < 0.05 count as neutral / ambivalent instead of bright or dark (`scripts/river/build_epochs.py --valence-deadzone`, recorded in the epoch file's meta). Reason: engine valence is unreliable until crowd ratings exist (parametrics §1.6). Once valence comes from the crowd, set it to 0 and delete the option.

**Palette fixed 5 Dec 2026** (Jens, on the River prototype; background warm ochre `#efe2c4`; Triumph and Euphoria revised 6 Dec).

**Colour per sector (6 Dec 2026).** Each family's palette colour is its core colour, exactly at step 3/3/3. Per axis, the colour blends toward the octant across that axis's wall: step 1 by ~13 %, step 2 by ~5 %, steps 3 and 4 not at all (about 35 % in total at 1/1/1, which also takes 15 % of the brown centre `#6b4a2b`). Step 4 pushes outward: +6 % chroma per axis at the edge. Mixed in OKLab; all blend amounts scale with the "blend" slider (default 0.45 = the values above). Because the blend is per axis, wall sectors show which family they border.

Archetype names and colors are presentation choices; the AI reviews use the names too, so renaming one touches them as well.

---

## 2. The River (analytical view)

Your listening history as a river: one glance should tell you where you were in the cube, whether you were moving or settled, exploring or at home, and whether you were living in two moods at once.

**At a glance** (status in brackets):

| What you see | What it means | Comes from |
|---|---|---|
| The river flows top to bottom, now at the bottom | time; scroll up to go back | epochs (months, or weeks where every week has enough data) [built horizontally; stays horizontal until the visuals are final, then vertical] |
| Width | how much you listened | plays per epoch [built]; the river runs straight, valence no longer lifts or lowers it (removed 6 Dec 2026) |
| Streams and their bands | where in the cube your music sat | groups of ≥ 25 % of the plays, 512 sectors (§2.1) [built] |
| Colours | which family, how deep, which neighbour it borders | sector colours (§1) [built] |
| The river divides | two moods at the same time, far apart | split rule (§2.2) [built] |
| Gentle sideways meander | your listening keeps moving | engine movement measure (§2.3) [planned] |
| Straight, calm edges | you settled: a pond | same measure, repetition (§2.3) [planned] |
| Fine grain on the surface | exploring new or long-unheard artists | exploration (§2.5) [planned] |
| Soft haze, or a glow | music drawn inward, or reaching outward | the hourglass (§2.6) [planned] |
| Faded stretches, dotted thread | too little data, or no listening | evidence gates [built] |

Everything is **deterministic**: the same history always gives the same picture. Where a shape needs randomness (ripple phases, eddy and rivulet positions), it comes from a generator seeded with the epoch and the stream, never from chance at draw time. Nothing moves or wiggles without data behind it: zero means still.

### 2.1 Streams and bands [built]

- **Streams** (6 Dec 2026; stacking order fixed 7 Dec): the epoch's plays are grouped by position into 4, 3 or 2 streams, taking the largest number where every stream still holds at least **25 %** of the plays; otherwise one stream. Deterministic: the grouping starts from the most-played 0.25-sectors, so the same plays always give the same streams. Streams are stacked by texture (synthetic on top, like the bands inside a stream), then valence. Stacking by valence alone let streams of similar brightness but different texture (Triumph vs. Adrenaline) swap places month to month, so the colours jumped sides around split islands. First reading: monthly 2 streams in 126 epochs, 3 in 40, 1 in 46; weekly 413 / 131 / 193; never 4.
- **Bands (substreams)** inside a stream (6 Dec 2026): a sector needs at least **10 %** of the stream's plays to count; smaller ones are noise and count toward the nearest real sector. **1–3** real sectors show as they are: a calm stream. From **4** on, neighbouring sectors are paired: 4 → 2 bands, 5 → the loudest alone plus 2 pairs, 6 → 3 pairs, 7 → 1 + 3, and so on; if no sector reaches 10 %, the top four are paired. Each band takes the colour of the sector its mean falls into, so a pair shows as a blend of its two members. Order: the same snake (texture slowest), so neighbours look alike; each band carries a soft lighter crest instead of a separator line. First reading (monthly): 1 band in 67 streams, 2 in 212, 3 in 138, 4 once; at most 10 bands in a whole month. 
- **Hover** shows the stream's name (sector of its mean, e.g. *Cautious Adrenaline*), the band's sector name (both names for a pair) and its top albums.
- Epoch file: `arms` (share, mean, name), `cells` per arm (sector, plays, mean, top albums), the album table and the name table.

### 2.2 Splits [built 6 Dec 2026]

A split means **two moods running side by side**, far apart in the cube. Moving from one to the other is not a split, it's movement (§2.3).

**When two streams count as split** (streams as in §2.1). Two questions, both must say yes:

1. **Far apart?** Each stream has a centre (the average of its plays). Look at how many of a stream's plays sit at least **1.0** away from the other stream's centre (a straight line through the cube: one full axis, or about 0.75 on two axes, or 0.6 on all three). For both streams:
   - at least **80 %** → a **clear split**;
   - at least **50 %**, and at least **25 %** of each stream's plays within **0.25** of its own centre (dense cores) → a **muddy split**;
   - in between, the required dense core shrinks smoothly from 25 % (at 50 %) to nothing (at 80 %).
2. **At the same time?** Compare *when* each stream's plays happen. If both are spread over the same weeks (alternating daily, every few days or weekly all count), they ran in parallel. If one sits at the start and the other at the end, that's movement. Measured as the difference between the two time distributions (Kolmogorov–Smirnov, 0 = fully interleaved, 1 = one after the other): full credit up to 0.3, none from 0.6.

Split strength = "far apart" × "at the same time" (a muddy split starts at 0.3 strength, so it's always visible). Every pair of streams is tested (since 7 Dec; before, only neighbours); streams stacked between a split pair go to the side whose centre is nearer, and the gap goes where the two sides meet. Tested on a window around each epoch so a split that straddles a border isn't cut in half: a month plus one week on either side; a week plus one week before and two after (four weeks). Every play in the window goes to the nearest stream centre of the epoch.

**How it looks.**
- The **gap** between the two streams grows with the distance between their centres: small at 1.0, clearly wider at 1.5, capped.
- A **clear split**: two clean banks with an island between them. Two styles under test (toggle in the prototype): **black**, pitch black with a thin white shoreline along both banks, lightening toward a dark grey-brown (`#2e2620`) the muddier the split; and **sand**, dry pale sand (`#f8f0dd`) turning wetter and darker (up to `#d6c096`).
- A **muddy split**: thin **rivulets** braid across the island between the streams, in blended colours, like a braided river. Their number and width come from the plays that sit between the two streams; their positions come from the seeded generator.

**As built (7 Dec 2026):** 39 of 212 months have a split (25 clear), and 70 of 450 weeks (44 clear; weeks now need 70 plays). Gap (tripled 6 Dec 2026, so splits read as events and islands have room for rivulets): 30 px at distance 1.0, +120 px per 1.0 beyond, at most 108 px, never more than about twice the river's width. A split's gap is at least half its full width as soon as it exists, so muddy (weaker) splits stay visible. Rivulets: two to six per muddy gap, diagonal, clipped to the island, positions from a generator seeded with the epoch and the stream pair. The old braid lines for "scattered" months are gone.

**First test run (before building, monthly, 177 months with ≥ 100 plays):** 2 streams in 111 months, 3 in 37, 1 in 29. 49 months pass "far apart" at 50 %, 24 at 80 %. Of those 49, about 15 are clearly parallel in time (e.g. 2022-05, 2025-10, 2026-11) and about 8 are clearly movement (2012-10 and 2012-11: almost every play on its own side, but one after the other: a change of style, not a split).

### 2.3 Movement and ponds [built 7 Dec 2026]

**Settledness** says how much a period stayed with the same music, measured against the listener's own past (everyone's base rate differs). Per play:

- **repeat:** the track came back within 30 days of its last play;
- **new:** the track is played for the first time ever (from any artist: a new song by a known artist counts);
- **back:** the track returns after a year or more (movement, but not exploration).

Per period the three shares are ranked against the same shares of the periods **before** it (months: the 24 months before; weeks: the 104 weeks before; only periods with enough plays count). Score from 0 to 1 = 0.4 × rank(repeat) + 0.4 × (1 − rank(new)) + 0.2 × (1 − rank(back)). A period is never part of its own baseline, so its verdict doesn't change when later data arrives, and the baseline moves along as listening habits change. The first 12 months (26 weeks) have no baseline yet: "still learning your rhythm".

The engine's angle-based state (fluid / rigidity) could not see a pond: it skips repeats of the same album by design, so cycling through a few hundred familiar albums looked like constant movement (2022: "fluid" almost throughout, rigidity never anywhere). Settledness replaces it for river vs. pond; "scattered" is covered by splits (§2.2).

**Checked against memory (Jens):** late 2022 to early 2023 remembered as the same tunes over and over: settledness 0.79–0.94 from September to December 2022, 0.71–0.83 into spring 2023; spring 2022 ("drive and momentum") 0.46–0.65; autumn 2026 ("exploring, clicking links") 0.30–0.32, summer 2026 even 0.07–0.13. Over all 140 scored months: median 0.56, top quarter from 0.74.

**Drawing (built):** a **pond** from settledness **0.75**: it runs straight and its outer edges are smoothed over the pond's periods (no extra width: width keeps meaning plays). Below that the river **meanders**: each run of moving periods becomes one or more bends of at most 108 px (six months), alternating in direction like a real meander, as deep as the stretch moved (up to 25 px at settledness 0); bends rise and fall smoothly, so ponds are entered and left softly. Periods without a score neither bend nor count as pond. The bend is always across the flow: up and down in the horizontal prototype, left and right in the vertical layout. Exploration (the share of new tracks and artists) stays available for the grain (§2.5). Hover shows the score and the three shares.

### 2.4 Restlessness inside a stream [parked, 6 Dec 2026]

Four attempts, all built and taken out again (screenshots, private: `Moodwave-data/graphics-testing/`):

1. **Ripples** on every band border, scaled by a turbulence measure (river-v0.7.2): visual noise.
2. **Eddies** (small curls) at the borders of paired bands (not captured): interesting, but turbulence didn't read as a real thing.
3. **Braids** (an inner split at 0.6; the two closest strands swapping places every other period; river-v0.7.7): the swapping rhythm was artificial and the crossings, squeezed into a single period, looked like spikes.
4. **Inner flow** (behind a "Flow / Calm" toggle, off by default; river-v0.7.9): each period cut into time slices (months 4, weeks 3); where a stream had at least 35 plays per 7 days in a slice, its bands take that slice's mix (a substream needs 10 plays in the slice, else it keeps the period's share). Pure data, no invented motion, but at 18 px per month the weekly swings turn into steep walls and spikes, even merged into halves and damped 50 % toward the period's mix. Open lead: more room per month (36 px).

Parked: not part of the River v1 cut. Come back only with a new idea.

Thresholds agreed alongside: a day counts as listened from 10 plays, a week from **70** (the weekly view now needs 70 plays per week, was 10).

What stays: the substream rule (§2.1). How a stream's inner restlessness should show is open.

### 2.5 Exploration [planned]

A time signal, independent of the cube: the share of plays from artists you **haven't heard in 12 months, or ever**. The more exploring, the more fine grain on the river's surface, like wind on water. Exploring within one sound (new artists, same mood) gives grain without swirls. The first months of a history are all "new", so the measure starts after a warm-up year.

### 2.6 Inward and outward [planned]

The two octants at the ends of the cube's main diagonal are special: **(−,−,−) is music drawn inward, (+,+,+) is music reaching outward.** The other octants have their own meaning but aren't part of this.

- **The shape is an hourglass:** a double cone along the diagonal through 0/0/0, opening at about **55°**. A play counts by how far along the diagonal it sits and how close to it, fading out softly toward the cone's edge. Single-axis points like 0/0/1 sit right at the edge (a faint touch); mixed octants such as Catharsis or Friction (about 70° off the diagonal) stay neutral.
- **Inward** lays a soft haze over the river at that point in time (mist, dusk light), deeper inward = more haze, capped at about 35 % so the river always stays readable.
- **Outward** adds a glow: a bit more saturation and a light bloom, also capped.
- Labels stay two-sided and poetic ("drawn inward", "reaching outward"); no numbers in the interface. It describes the music, not the listener.

### 2.7 Honest gaps [built]

Empty or low-evidence epochs are drawn as explicit gaps (faded, or a dotted thread), never filled in as if observed (parametrics §7). After a long listening break the first epoch is marked "recalibrating" instead of showing a state (parametrics §4).

---

## 3. The Splash (shareable art)

A single-frame thumbprint of a period: a year, or an era the user selects.

- **Legs:** one leg per epoch (monthly at 2× depth; weekly at 4×; daily at 8×), radiating from the center clockwise like a clock (12 o'clock = January for a year view).
- **Length:** scrobble volume of the epoch (log-scaled).
- **Shape:** straight for steady epochs, increasingly bent for epochs with high supported RMS angular deviation (parametrics §4).
- **Core / fringe / droplets:** dominant archetype color at the core, runner-up bleeding along the edges, and small detached droplets for brief minority archetypes and outlier tracks.
- **Watermark** (optional).

Because the Splash is art, it may smooth and exaggerate for beauty. It must still never invent data: empty epochs are short stubs or gaps, not average-colored legs.

---

## 4. Open questions

- Which epoch length for the River by default (weekly vs. monthly).
- Scrolling direction for the vertical River (now at the bottom; whether "up" means back in time on every platform).
- Color-blind safe palette variants.
- Whether era labels from location periods appear on the River.
