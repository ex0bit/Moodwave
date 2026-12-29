# Moodwave Rendering Specification (Renderer 1.0, draft)

**Status:** draft, 29 Nov 2026; River visual language 6 Dec 2026; **River v2 7 Dec 2026.** **Where the River stands (7 Dec 2026):** fine readings (every 2 days, or monthly), music hills with identities over time, streams, splits with islands, settledness with meander and lakes, colour by gravity wells, smoothing and a stack that places every hill where the river moves least, honest gaps. Turbulence is parked (§2.7); haze, glow and exploration come after v1. The **presentation layer** of Moodwave: it turns finished scores into visuals. Visual changes never change the analysis.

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
| − − − | Nostalgia (Melancholic Nostalgia) | indie folk, sad acoustic, bittersweet piano, depressive lo-fi, slow doom | ink blue `#02258d` |
| − − + | Void (The Deep Void) | dark ambient, drone, slowcore, melancholic post-rock, sad trip-hop | dark charcoal `#373c46` |
| − + − | Catharsis (Defiant Catharsis) | punk, metal, hardcore, grunge | blood red `#dd0023` |
| − + + | Friction (Anxious Friction) | breakcore, industrial techno, dark club, math rock, glitch | hope green `#01e816` |
| + − − | Serenity (Cozy Serenity) | warm jazz, soft acoustic, bossa nova, mellow soul | honey `#f9b934` |
| + − + | Euphoria (Dreamy Euphoria) | dream pop, shoegaze, ambient house, chillwave, liquid drum & bass | true purple `#9203fb` |
| + + − | Adrenaline (Candid Adrenaline) | pop-punk, ska, rock 'n' roll, garage rock, brass & funk, uplifting indie rock | punchy orange `#fe670a` |
| + + + | Triumph (Resonant Triumph) | festival EDM, eurodance, hyperpop, synthwave, epic orchestral | light indigo `#9c98fe` |

**Texture rule for examples:** T− = **tactile** (you can hear hands, strings, skins, amps, breath, a room: acoustic, organic, dry, raw, close, and also loud and distorted); T+ = **ethereal** (the sound floats, glides and blurs: electronic, synthetic, spacious, dreamlike or orchestral wash). Electronic production counts as T+ even when it's dense and punchy (EDM, industrial techno); played instruments count as T− whether they're soft (folk, piano) or brutal (distorted guitar, punk).

**Assignment by octant (6 Dec 2026).** A play's family is its octant, by the signs of V, E, T. The archetypes are defined by their corners (±1 on every axis); borders are never moved to make music fit. Energy means **intensity** (how hard the music pushes: voice, volume, drive), not danceability.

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

**Palette nudged 7 Dec 2026** (on a warm ochre background, `#efe2c4`): the table above. Each corner was pushed toward its feeling (friction = hope green, nostalgia = ink blue, catharsis = blood red, euphoria = a true purple) and away from its look-alikes; brown `#6b4a2b` is the centre. **Honey made fuller 29 Dec 2026** (`#fbca70` → `#f9b934`): the old one was pale and close to the background. **Dark pages since 29 Dec 2026:** background `#121212`, clearly darker than the void's anthracite and the ink blue, so both stay visible. The Splash is still painted on `#efe2c4`.

**Colour by gravity wells (7 Dec 2026; replaces the per-sector colours of 6 Dec).** The colour of any point in the cube, not just of a sector: every corner and the middle pull on it, like gravity wells.
- **Corners, per axis.** Each axis value x (−1…+1) becomes p = ease((x+1)/2), where ease is smoothstep (3t² − 2t³) applied twice: flat near the walls of the cube, steep in the middle of the axis. The eight corner colours are mixed with the weights p or (1 − p) per axis (the product over the three axes), in OKLab. So a colour holds deep in its corner and crosses over to the neighbour quickly near the wall between them; because the blend is per axis, a point near a wall shows which family it borders.
- **The centre.** Brown pulls by distance r from 0/0/0 as a bell curve: weight exp(−(r/0.22)²), so only the very middle turns brown (almost nothing beyond r ≈ 0.4).
- **Check:** pairs of sectors far apart in the cube that still look alike: 2,281 with the old palette and blend, 1,041 with the nudged palette, 366 with the nudged palette and the eased curves (all three counted with the old honey).
- Names still come from the 512 sectors above; colours no longer do.
- **Two sliders under test (24 Dec 2026)**, drawing only, 50 = the curves above. **The River starts at 65 for both (29 Dec 2026).** **Corner to corner:** how a colour crosses the wall to the neighbouring family, from a straight blend (0) to a hard cut (100). **Corner to centre:** how far a corner's colour holds on the way in; a point moves outward along its ray from the centre (distance m, its largest axis value, becomes m^(2 − c/50)), so at 100 only the exact centre is brown. Points on the cube's walls don't move, so the two sliders stay independent. Once a setting is chosen, it replaces the curves above.

Archetype names and colors are presentation choices.

---

## 2. The River (analytical view)

Your listening history as a river: one glance should tell you where you were in the cube, whether you were moving or settled, exploring or at home, and whether you were living in two moods at once.

**At a glance** (status in brackets):

| What you see | What it means | Comes from |
|---|---|---|
| The river flows top to bottom, now at the bottom | time; scroll up to go back | readings every 2 days, or monthly (§2.1) [built horizontally; stays horizontal until the visuals are final, then vertical] |
| Width | how much you listened | plays per day in the reading (§2.6) [built]; the river runs straight, valence never lifts or lowers it |
| Currents | where in the cube your music sat: one current per hill of music | hills (§2.2) [built] |
| Colours | which family, how deep, which neighbour it borders | gravity wells (§1) [built] |
| The river divides | two kinds of music at the same time, with a valley between them | splits (§2.4) [built] |
| Gentle sideways meander | your listening keeps moving | settledness (§2.5) [built] |
| Straight, calm edges | you settled: a lake | settledness (§2.5) [built] |
| Fine grain on the surface | exploring new or long-unheard artists | exploration (§2.8) [planned] |
| Soft haze, or a glow | music drawn inward, or reaching outward | the hourglass (§2.9) [planned] |
| Faded stretches, dotted thread | too little data, or no listening | pauses (§2.10) [built] |

Everything is **deterministic**: the same history always gives the same picture. Where a shape needs randomness, it comes from a generator seeded with the reading and the stream, never from chance at draw time. Nothing moves or wiggles without data behind it: zero means still.

### 2.1 Readings [built 7 Dec 2026]

**Two builds, one result (7 Dec 2026):** the readings, hills, identities, streams, splits and settledness (§2.1–§2.5) run in Python (`scripts/river/build_epochs.py`, the reference) and in C# (`River/`, `dotnet run -- --river`); both write the same JSON and must match exactly (`scripts/river/compare_csharp.py`). The drawing (§2.6) lives in the prototype page until the picture holds still.

The River reads the history in overlapping windows, not calendar months:
- **2 weeks** (default): every **2 days**, the 14 days from that day. A window with fewer than **140** scored plays (10 a day) is widened to 21, then 28 days; still fewer is a **pause**.
- **Monthly** (toggle, for comparison): every **7 days**, a window of **6 weeks** (4 weeks plus a 1-week buffer on either side); a pause below **280** plays (10 a day over the 4 core weeks).

Both series run through exactly the same math below. Rules counted in time are set in days and turned into readings per series (the 2-week rule is 7 readings of 2 days, or 2 readings of 7 days).

### 2.2 Hills and streams [built 7 Dec 2026]

The music of one window is a landscape over the cube, and the currents of the River are its hills.
- **Landscape.** Every play is a small soft cloud at its V/E/T point (points rounded to 0.01); the clouds add up to a density. The cloud width h comes from the window itself: h = mean of the three axis spreads (SD) × n^(−1/7), at least 0.05 (n = plays). A wide, scattered window gets a smoother landscape; a tight one keeps its detail.
- **Hilltops.** Every point steps to the nearest denser point within 2h (quick shift); where the steps end is a hilltop, and every point belongs to one hill.
- **Hills.** A hill needs at least **10 %** of the window's plays. Smaller ones join the big hill they are best connected to (highest valley between them, then nearest).
- **Valley** between two hills: the lowest density on the straight line from summit to summit, divided by the lower summit's density (1 = no dip, 0 = empty).
- **Streams.** Hills whose valley stays at **33 %** or more belong to one stream. A stream has no position of its own: its hills are its currents, each at its summit.

Unscored plays (0/0/0) are left out.

### 2.3 Identities over time [built 7 Dec 2026]

- **A current is a place in the cube, for life.** Its *home* is the mean of all the summits it has had. A hill continues the current whose summit was within 2h of its own in the reading before; otherwise it is the current that isn't flowing whose home is within 2h, **however long ago** that was. The nearest pair first, one match each. No match: a new current. Albums and songs play no part.
- **Both series share their currents.** The monthly one takes ids and homes from the 2-week one, as they were at the end of each window; only what the 2-week series never saw gets an id of its own.
- **2-week rule, per visit.** A visit of fewer than 2 weeks (a gap of up to 2 weeks doesn't end one) folds into the nearest hill of its stream that stays. If none stays, it stays visible.
- **Hash** (`#K7M2QX`): a current's lasting name. It is the second of its first play, counted from 2002, scrambled reversibly into six characters (digits and letters without 0/O and 1/I). If the hash is taken or reads as a colour (`#A3F29C`), the next play counts. A birth needs at least 2 minutes to the play before and after it, so that the song had time to play; closer ones (skips, imports, batches) stay in the River but are never a birth. Song lengths aren't in the history. So **anyone who has a hash can read when that play was**. `currents.json` (personal) keeps every hash with the current's first reading, place and 20 most played songs. New plays never change one. After new scores a current is recognised by its songs (at least half the same), otherwise it gets a new hash; unused ones are kept. Code: `scripts/river/currents.py`, `River/CurrentHashes.cs`.
- **Streams take their identity from their hills.** Each stream of the reading before hands its id to the stream that now holds most of its music. A **split**: the bigger side keeps the id, the other is a new stream branching off. A **merge**: the merged stream keeps the bigger one's id. Only a stream holding none of an earlier stream's music is new. A stream living less than 2 weeks joins the stream it is best connected to; ids are handed out again afterwards, so no stream is left renamed.

### 2.4 Splits [built 6 Dec 2026, by valleys since 7 Dec]

A split means **two kinds of music running side by side**, with a real valley between them. Moving from one to the other is not a split, it's movement (§2.5).
- **Valley** between two streams: the highest valley between any hill of one and any hill of the other. Below **10 %**: a **clear split**; below **33 %**: a **muddy split** (mud = (valley − 0.10) / 0.23).
- **At the same time?** Compare *when* each stream's plays happen (Kolmogorov–Smirnov distance between the two time distributions, 0 = fully interleaved, 1 = one after the other): full credit up to 0.3, none from 0.6.
- **Strength** = time factor × (1 for a clear split, else 0.3 + 0.7 × (1 − mud)), so a muddy split stays visible.
- **Island.** A split draws an island once it has lasted **2 weeks**. Gap = (30 + 78 × (1 − valley/0.33)) × (0.5 + 0.5 × strength) px, never more than 1.8 × the river's width + 18. Two styles under test (toggle): **black**, pitch black with a thin white shoreline, a little lighter (toward `#2e2620`) the muddier the split; and **sand** (`#f8f0dd`, wetter toward `#d6c096`).
- **Rivulets** across muddy islands: out for now (7 Dec 2026), they made the picture ugly. Back to the refinement bin.

### 2.5 Movement and lakes [built 7 Dec 2026]

**Settledness** says how much a period stayed with the same music, measured against the listener's own past (everyone's base rate differs). Per play:

- **repeat:** the track came back within 30 days of its last play;
- **new:** the track is played for the first time ever (from any artist: a new song by a known artist counts);
- **back:** the track returns after a year or more (movement, but not exploration).

Per period the three shares are ranked against the same shares of the periods **before** it (months: the 24 months before; weeks: the 104 weeks before; only periods with enough plays count). Score from 0 to 1 = 0.4 × rank(repeat) + 0.4 × (1 − rank(new)) + 0.2 × (1 − rank(back)). A period is never part of its own baseline, so its verdict doesn't change when later data arrives, and the baseline moves along as listening habits change. The first 12 months (26 weeks) have no baseline yet: "still learning your rhythm".

**Drawing (built):** a **lake** from settledness **0.75**: it runs straight and its outer edges are smoothed over the lake's periods (no extra width: width keeps meaning plays). Below that the river **meanders**: each run of moving periods becomes one or more bends of at most 108 px (six months), alternating in direction like a real meander, as deep as the stretch moved (up to 25 px at settledness 0); bends rise and fall smoothly, so lakes are entered and left softly. Periods without a score neither bend nor count as lake. The bend is always across the flow: up and down in the horizontal prototype, left and right in the vertical layout. Exploration (the share of new tracks and artists) stays available for the grain (§2.8). Hover shows the score and the three shares. The fine readings take the score of the month their window's middle falls in.

### 2.6 Drawing: width, smoothing and the stack [built 7 Dec 2026]

- **Width** = 3 + 147 × √(plays per day ÷ the busiest reading's plays per day) px; an island's gap comes on top.
- **Smoothing** (slider, default 5 readings, live): a bell-curve average over neighbouring readings, never across a pause. It smooths the width, every hill's share, every hill's summit (so its colour), the island gaps and the meander. Each hill is one series over time even when it changes stream; at every reading it is drawn in the stream it really belongs to there (smoothing the streams separately made the same music fade out of one stream while fading into another, so currents crossed the river diagonally). Smoothing only changes the drawing, never the readings; hover shows the raw reading.
- **The stack: newcomers attach (24 Dec 2026).** All currents share one stack, whatever stream they belong to, and a current never changes place. A new current starts as a point on the shore of the current that **sounds closest** at that moment (distance between the summits, at most 0.5), directly above or below it; if nothing sounds close, on the river's upper or lower edge. Of the two places it takes the one where **the river moves least** over its life (up to half a year): the sideways movement of every current's middle, weighted by its width, plus 25 px for every extra place where two streams' hills interleave. A hill away for more than 2 weeks comes back as a new current and attaches again; the old one runs out where it was. After a pause there is nothing to attach to, so every place is tried. Measured on lightly smoothed shares (6 days), so the order never changes with the slider. Before, a returning hill kept its current and jumped to its new place within one reading, tearing gaps into its neighbours that looked like islands.
- **Pauses:** the river ends and starts as one, at its true width, with a clean edge. Currents don't taper off one by one.
- **Shorelines** are shared: each current is painted down to the river's lower edge and the next one over it, so two neighbours have one border and nothing can show between them.
- **Outline** (29 Dec 2026): a white line of 2 px around the river, closed at every pause. It lies outside the river's edge, so thin stretches keep all their colour.
- **Islands** open where the two streams' currents touch and keep that place for as long as the streams still meet there. When they no longer do, the island closes there and another opens where they meet now, each smoothed on its own, so a shore never jumps. An island closes as the currents on one side of it run out; two islands with nothing between them share one shoreline.
- **Hover** shows the reading (dates, plays, settledness), its streams and splits, and the hill under the pointer with its sector name, share of its stream and top albums.

**Before v2 (6 Dec 2026, replaced):** calendar months (and weeks) with 2–4 streams of at least 25 % each, currents = sectors with at least 10 % of a stream, splits by distance between stream centres (80 % / 50 % of plays at least 1.0 away). Hills replaced streams-by-distance because the music decides where it clusters; fine readings replaced calendar bins because months cut episodes in half.

### 2.7 Restlessness inside a stream [parked, 6 Dec 2026]

Four attempts, all built and taken out again:

1. **Ripples** on every current border, scaled by a turbulence measure (river-v0.7.2): visual noise.
2. **Eddies** (small curls) at the borders of paired currents (not captured): interesting, but turbulence didn't read as a real thing.
3. **Braids** (an inner split at 0.6; the two closest strands swapping places every other period; river-v0.7.7): the swapping rhythm was artificial and the crossings, squeezed into a single period, looked like spikes.
4. **Inner flow** (behind a "Flow / Calm" toggle, off by default; river-v0.7.9): each period cut into time slices (months 4, weeks 3); where a stream had at least 35 plays per 7 days in a slice, its currents take that slice's mix (a current needs 10 plays in the slice, else it keeps the period's share). Pure data, no invented motion, but at 18 px per month the weekly swings turn into steep walls and spikes, even merged into halves and damped 50 % toward the period's mix. Open lead: more room per month (36 px).

Parked: not part of the River v1 cut. Come back only with a new idea.

Thresholds agreed alongside: a day counts as listened from 10 plays, a week from **70** (the weekly view now needs 70 plays per week, was 10).

How a stream's inner restlessness should show is open; since v2 the hills inside a stream carry part of it.

### 2.8 Exploration [planned]

A time signal, independent of the cube: the share of plays from artists you **haven't heard in 12 months, or ever**. The more exploring, the more fine grain on the river's surface, like wind on water. Exploring within one sound (new artists, same mood) gives grain without swirls. The first months of a history are all "new", so the measure starts after a warm-up year.

### 2.9 Inward and outward [planned]

The two octants at the ends of the cube's main diagonal are special: **(−,−,−) is music drawn inward, (+,+,+) is music reaching outward.** The other octants have their own meaning but aren't part of this.

- **The shape is an hourglass:** a double cone along the diagonal through 0/0/0, opening at about **55°**. A play counts by how far along the diagonal it sits and how close to it, fading out softly toward the cone's edge. Single-axis points like 0/0/1 sit right at the edge (a faint touch); mixed octants such as Catharsis or Friction (about 70° off the diagonal) stay neutral.
- **Inward** lays a soft haze over the river at that point in time (mist, dusk light), deeper inward = more haze, capped at about 35 % so the river always stays readable.
- **Outward** adds a glow: a bit more saturation and a light bloom, also capped.
- Labels stay two-sided and poetic ("drawn inward", "reaching outward"); no numbers in the interface. It describes the music, not the listener.

### 2.10 Honest gaps [built]

Readings without enough plays are pauses: a dotted thread, never filled in as if observed. Smoothing never reaches across a pause. After a long listening break the first epoch is marked "recalibrating" instead of showing a state.

### 2.11 The step down [built 28 Dec 2026]

A click goes one level deeper each time; everything else fades to a dark grey, a little lighter than the page, and the white lines dim with it.

- **Current → five songs.** The current lights up wherever it flowed in the whole history, only that one; its ends fade over a few days. Below the river: its name in the clicked reading, its hash, the moment and song of its birth, which visit this is, and its five most played songs in that reading. In the JSON: `currents` (`{id: [hash, first song, second of the first play]}`).
- **Song → its ponds.** A pond is a named group of songs that are often played together. Songs in none are marked and can't be clicked.
- **Pond → its ten most played songs** and where it flows: it shows in a current from 3 plays and 5 % of the current's plays in a reading, softened over two weeks, brighter the more of the current it fills.
- **Loops** are bars under the river, at the days they ran. Clicking one lights it up where its songs flowed in that time (same 3 plays and 5 %), with its ten most played songs and its ponds. In the JSON: `loops` (`[started, ended, label, songs, share of the plays, ponds, top songs, runs 2 weeks, runs monthly]`).
- **Ponds and loops** are found by `Loops/` (`loops-and-ponds.md`) and read from `Output/work/loops.json`. Without it the songs still open, but have no ponds.
- In the JSON: every hill's fifth item is its top songs; `songs`, `song_ponds` and `ponds` (`[name, songs, of these with a score, top songs, runs 2 weeks, runs monthly]`, a run is `[hill, first reading, [plays, ...]]`). Python and C# must match here too.

---

## 3. The Splash (shareable art)

A single-frame thumbprint of a period: a year, or an era the user selects.

- **Legs:** one leg per epoch (monthly at 2× depth; weekly at 4×; daily at 8×), radiating from the center clockwise like a clock (12 o'clock = January for a year view).
- **Length:** scrobble volume of the epoch (log-scaled).
- **Shape:** straight for steady epochs, increasingly bent for epochs in which the music moved a lot.
- **Core / fringe / droplets:** dominant archetype color at the core, runner-up bleeding along the edges, and small detached droplets for brief minority archetypes.
- **Watermark** (optional).

**Prototypes under test (24 Dec 2026)**, `scripts/splash/`: Burst (wet, glossy sheets exploding from the middle, round a clock) and Paintball (about 110 balls dealt out by share of plays; no time, so no pauses). Kept for later: Oil (thick oil paint in one sheet, daubs round a clock) and Crown (a frozen liquid crown in 3D). Oil takes its order from Crown and its wildness from Bloom. Marble, Throw and Spray were tried and set aside. They take the place of the leg rules above while under test. Shared rules:
- Same data, same picture. Irregularities come from a hash of the calendar date and the family, never from a running random state.
- New listening leaves older parts in place: weeks sit on a year dial, months on a five-year dial, and the full history on a dial of whole five-year blocks whose open wedge is still to come. Paintball has no dial: ball number k of a family keeps its spot.
- An epoch is never averaged into one colour. Its families stay apart, each in the colour of its own mean.

Because the Splash is art, it may smooth and exaggerate for beauty. It must still never invent data: empty epochs are short stubs or gaps, not average-colored legs.

---

## 4. The Sphere (right now) [prototype, 24 Dec 2026]

The colour cube seen as a ball that turns so the music playing now is always front and centre. The River is the history, the Splash the keepsake, the Sphere the moment. Prototype: `scripts/sphere/` (`build_sphere.py` → `Output/sphere/sphere.html`, a replay of the stored plays; live "now playing" comes later).

- **Surface.** Every direction from 0/0/0 is followed out to the wall of the cube and takes that point's colour (§1): corner to corner only, no brown. On the surface *corner to corner* is 75, crisper than the 50 of §1.
- **Spot.** Seen from the front, the ball is 2 wide (radius 1). Within **0.2** of the current point the surface sinks towards the centre, in the very middle to the point's own depth, and takes the colour of the place in the cube it has sunk to. On the way in, *corner to corner* goes back to 50. So the middle shows exactly the point's colour by the curves of §1 (the River draws it at 65/65, a little closer to the corner), and everything outside 0.2 the pure surface. The spot's size doesn't depend on the music. It has no outline.
- **Turning.** The current point faces the viewer, energy points up, so the same music always gives the same picture. Dragging looks around; letting go turns back.
- **No score:** no spot, and the ball rests where it was.
- **Family borders.** Thin lines where an axis is zero divide the ball into its eight families. They fade out inside the spot.
- **Dent.** Light from the upper left falls into the spot: the upper-left wall is darker, the lower-right one brighter, more so the deeper the point sits. The light stays on the outer wall, so the floor shows the point's own colour.
- **To adjust:** switches for borders and dent (both on); sliders for spot size (0.2), spot fill (80: how much of the spot the point's colour fills), *corner to corner* on the surface (75) and inside (50), *corner to centre* (50), and shading (0, so every colour is exact).

---

## 5. Open questions

- Which reading for the River by default (2 weeks vs. monthly; both built for comparison).
- Scrolling direction for the vertical River (now at the bottom; whether "up" means back in time on every platform).
- Color-blind safe palette variants.
