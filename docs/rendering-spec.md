# Moodwave Rendering Specification (Renderer 1.0, draft)

**Status:** draft, 29 Nov 2026; River visual language 6 Dec 2026. The **presentation layer** of the three-layer architecture (`continuous-vet-parametrics.md`, "Architecture"). It turns engine output (scores, states, snapshots) into visuals. Visual changes never change the analysis.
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
| Width | how much you listened | plays per epoch [built] |
| Streams and their bands | where in the cube your music sat | 64-grid arms, 512 sectors (§2.1) [built] |
| Colours | which family, how deep, which neighbour it borders | sector colours (§1) [built] |
| The river divides | two moods at the same time, far apart | split rule (§2.2) [planned] |
| Gentle sideways meander | your listening keeps moving | engine movement measure (§2.3) [planned] |
| Straight, calm edges | you settled: a pond | same measure, repetition (§2.3) [planned] |
| Swirls and eddies at band borders | a spread-out, restless stream | turbulence (§2.4) [planned] |
| Fine grain on the surface | exploring new or long-unheard artists | exploration (§2.5) [planned] |
| Soft haze, or a glow | music drawn inward, or reaching outward | the hourglass (§2.6) [planned] |
| Faded stretches, dotted thread | too little data, or no listening | evidence gates [built] |

Everything is **deterministic**: the same history always gives the same picture. Where a shape needs randomness (ripple phases, eddy and rivulet positions), it comes from a generator seeded with the epoch and the stream, never from chance at draw time. Nothing moves or wiggles without data behind it: zero means still.

### 2.1 Streams and bands [built]

- **Streams** are found on a coarse 64 grid (4 bins per axis, edges at −0.5, 0, +0.5; a play near a border counts half for each side), because a month is too sparse for 512 sectors. Today: up to three arms by watershed (the most-played regions and their surroundings; arms under 10 % merge into the nearest). With the split rule (§2.2) this becomes: a stream needs at least 25 % of the epoch's plays, so there are at most 4, usually 2 or 3.
- **Bands** inside a stream are its 512 sectors (at most 6; smaller ones fold into the nearest), each in its fixed sector colour, ordered texture slowest (synthetic first), then valence, then energy, so neighbouring bands look alike. No separator lines: each band's edge carries a soft lighter crest.
- **Hover** shows the stream's name (sector of its mean, e.g. *Cautious Adrenaline*), the band's sector name and its top albums.
- Epoch file: `arms` (share, mean, name), `cells` per arm (sector, plays, mean, top albums), the album table and the name table.

### 2.2 Splits [planned]

A split means **two moods running side by side**, far apart in the cube. Moving from one to the other is not a split, it's movement (§2.3).

**When two streams count as split.** Two questions, both must say yes:

1. **Far apart?** Each stream has a centre (the average of its plays). Look at how many of a stream's plays sit at least **1.0** away from the other stream's centre (a straight line through the cube: one full axis, or about 0.75 on two axes, or 0.6 on all three). For both streams:
   - at least **80 %** → a **clear split**;
   - at least **50 %**, and at least **25 %** of each stream's plays within **0.25** of its own centre (dense cores) → a **muddy split**;
   - in between, the required dense core shrinks smoothly from 25 % (at 50 %) to nothing (at 80 %).
2. **At the same time?** Compare *when* each stream's plays happen. If both are spread over the same weeks (alternating daily, every few days or weekly all count), they ran in parallel. If one sits at the start and the other at the end, that's movement. Measured as the difference between the two time distributions (Kolmogorov–Smirnov, 0 = fully interleaved, 1 = one after the other): full credit up to 0.3, none from 0.6.

Split strength = "far apart" × "at the same time". It's evaluated on rolling 4-week windows moved one week at a time, so a split that straddles a month boundary isn't cut in half.

**How it looks.**
- The **gap** between the two streams grows with the distance between their centres: small at 1.0, clearly wider at 1.5, capped.
- A **clear split**: two clean banks with empty ground between them.
- A **muddy split**: thin **rivulets** braid across the island between the streams, in blended colours, like a braided river. Their number and width come from the plays that sit between the two streams; their positions come from the seeded generator.

**First reading (6 Dec 2026, monthly, 177 months with ≥ 100 plays):** 2 streams in 111 months, 3 in 37, 1 in 29. 49 months pass "far apart" at 50 %, 24 at 80 %. Of those 49, about 15 are clearly parallel in time (e.g. 2022-05, 2025-10, 2026-11) and about 8 are clearly movement (2012-10 and 2012-11: almost every play on its own side, but one after the other: a change of style, not a split).

### 2.3 Movement and ponds [planned]

- **Movement** is how much your listening keeps changing direction in the cube, from the engine's angle measure (parametrics §4). Replaying the same album or artist doesn't count (the same-entity rule), but moving between an artist's different albums does: Jan Delay jumping from album to album is movement.
- **It shows as a gentle, irregular sideways meander** of the whole river, its size following the measure. Not a regular sine: a natural, slow wander.
- **A pond:** within one mood, with many of the same artists, albums and tracks coming back, the river stops meandering. Its outer edges turn straight and clean, the surface goes still with only a soft sheen, and it may widen a little, like water that has settled.
- Needs first: tuning the state thresholds (today 92 % of plays read as "fluid" and almost nothing as stuck).

### 2.4 Turbulence [planned]

How spread out the music *inside one stream* is: how evenly its plays spread over its sectors, and how far they scatter from its centre. One number from 0 (focused) to 1 (all over the place) per stream and epoch, lightly smoothed.

- **0:** smooth, laminar water; bands run parallel with clean crests.
- **Medium:** band borders start to ripple; small eddies curl in at the edges.
- **High:** strong swirls; colours fold into each other (marbling).

Build order: ripples (band edges as polylines, displaced by a few seeded waves whose size follows turbulence; neighbouring bands share each edge so widths stay true), then eddies (small seeded curls of the neighbour's colour), then marbling (a flow-field warp, first on the band outlines, a WebGL version only if needed).

Turbulence and splits never compete: two compact moods far apart are a split; one smeared-out mood is turbulence.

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
