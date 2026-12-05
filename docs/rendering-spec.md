# Moodwave Rendering Specification (Renderer 1.0, draft)

**Status:** draft, 29 Nov 2026. The **presentation layer** of the three-layer architecture (`continuous-vet-parametrics.md`, "Architecture"). It turns engine output (scores, states, snapshots) into visuals. Visual changes never change the analysis.
**Source:** the archetype matrix and the River/Splash design from `Z - origins/docs/mood-encoding-specs.MD` (formerly `archive/legacy-3bit/`), translated from the old 3-bit model to the continuous v5.x engine.

**Ground rules**
- **The River is the analytical view;** it should be readable (time on one axis, honest gaps, labeled states).
- **The Splash is art:** an abstract, shareable thumbprint of a period. It is not meant for reading exact values; radial shapes are notoriously hard to judge quantitatively.
- Visual mappings below are **design hypotheses** to test with users.

---

## 1. The eight archetypes

Each archetype is one octant of the V-E-T cube, identified by the **signs** of the raw scores (`−` = negative half, `+` = positive half). Colors blend smoothly across octant borders and tracks below the neutral cutoff render gray (parametrics §6).

| Signs [V,E,T] | Archetype | Typical sound | Color |
|:---:|---|---|---|
| − − − | Melancholic Nostalgia | indie folk, sad acoustic, bittersweet piano, depressive lo-fi, slow doom | royal ink blue `#23409e` |
| − − + | The Deep Void | dark ambient, drone, slowcore, melancholic post-rock, sad trip-hop | dark charcoal `#4b4f59` |
| − + − | Aggressive Catharsis | punk, metal, hardcore, grunge | screaming red `#ff1820` |
| − + + | Anxious Friction | breakcore, industrial techno, dark club, math rock, glitch | neon green `#39e05a` |
| + − − | Cozy Comfort / Serenity | warm jazz, soft acoustic, bossa nova, mellow soul | gold `#eab63a` |
| + − + | Dreamy Euphoria | dream pop, shoegaze, ambient house, chillwave, liquid drum & bass | saturated violet `#c785ea` |
| + + − | Pure Adrenaline | pop-punk, ska, rock 'n' roll, garage rock, brass & funk, uplifting indie rock | punchy orange `#f8741f` |
| + + + | Anthemic Triumph | festival EDM, eurodance, hyperpop, synthwave, epic orchestral | bright indigo `#7a76ea` |

**Texture rule for examples (and for the lexicon):** T− = **tactile** (you can hear hands, strings, skins, amps, breath, a room: acoustic, organic, dry, raw, close, and also loud and distorted); T+ = **ethereal** (the sound floats, glides and blurs: electronic, synthetic, spacious, dreamlike or orchestral wash). Electronic production counts as T+ even when it's dense and punchy (EDM, industrial techno); played instruments count as T− whether they're soft (folk, piano) or brutal (distorted guitar, punk). Where the two ideas conflict, production (acoustic vs. electronic) wins for v1; whether "spaciousness" should become its own signal is a question for the lexicon check (parametrics §9.1).

**Fixed 29 Nov 2026.** The legacy table had been written mood-first: names and example genres fit valence and energy but were never checked against the texture definition. Corrections:
- **EDM, eurodance and hyperpop** moved from Pure Adrenaline (T−) to Anthemic Triumph (T+). Pure Adrenaline now holds the tactile high-energy sounds (pop-punk, ska, rock 'n' roll, brass & funk, uplifting indie rock, the latter moved from Anthemic Triumph).
- **Melancholic Nostalgia and The Deep Void swapped octants** (names, examples and colors travel together): sad acoustic, folk and piano are tactile (− − −); a "void" is spacious and atmospheric (− − +). Dark ambient now sits with the Void. Slow doom and lo-fi (heavy, raw) moved to the tactile side.
- **Industrial techno** moved from Aggressive Catharsis (T−) to Anxious Friction (T+); **ambient house** from Cozy Comfort (T−) to Dreamy Euphoria (T+).

**Assignment by nearest centre (5 Dec 2026).** A play counts for the archetype whose **centre** is nearest, not for the octant its signs fall in. Each centre sits where the archetype's example genres (table above) actually sit on E and T (lexicon values, only genres inside the archetype's own quadrant), with V at ±0.5 by definition. Borders then fall halfway between real centres: an album that is dark and synthetic but barely energetic (E +0.08) is The Deep Void, not Anxious Friction. The centres are computed in the private builder (`Moodwave-data/lexicon/archetype_centers.csv`); the octant rule remains the fallback without them.

**INTERIM, remove before release: valence dead zone.** Plays with |V| < 0.05 count as neutral / ambivalent instead of bright or dark (`scripts/river/build_epochs.py --valence-deadzone`, recorded in the epoch file's meta). Reason: engine valence is unreliable until crowd ratings exist (parametrics §1.6). Once valence comes from the crowd, set it to 0 and delete the option.

**Palette fixed 5 Dec 2026** (Jens, on the River prototype; background warm ochre `#efe2c4`). Archetypes are never mixed with each other across the whole cube: a period shows its top 2–3 archetypes as separate lanes (§2).

**Colour slide (5 Dec 2026).** The eight palette colours are the cube's **corners**, the extremes of their octants. A position in between gets a colour by the trilinear blend of parametrics Eq. 18–20, computed in OKLab: per axis p = clamp(1/2 + s/(2·η)). Deep inside an octant only its own corner counts; within η of a wall the corner across that wall blends in, so a colour is only ever touched by its own octant and its three direct neighbours. η is a presentation setting (prototype default 0.45, slider 0.15–0.9). In the River, each lane flows in up to eight **sub-streams**: the archetype's region split around the archetype's centre (above or below it on V, E and T). A sub-stream is as wide as its share of the lane's plays and coloured from the mean position of its plays, so the one facing the corner stays pure and the ones facing a neighbour tilt toward it. Order top to bottom changes one axis at a time (brighter half on top: cells 111, 110, 100, 101, 001, 000, 010, 011), so neighbouring bands look alike. No separator lines: each band's top carries a soft lightness crest (+0.07 OKLab L, fading down) that follows the band's curve; bands taper in and out at period borders. Usually 3–5 sub-streams carry visible weight. Hover lists a sub-stream's top albums. Epoch file: `cells` per lane per period (cell, plays, mean vector, top albums) and an album table.
The **centre** has its own colour, a proper brown (`#6b4a2b`, prototype): music that hits neither valence, energy nor texture should look like it. Its weight is Π(1 − |s_i|/η), which is 1 at exactly 0/0/0 and 0 as soon as any one axis is η from zero, so the brown only appears near the very centre, never along a single wall.

Archetype names and colors are presentation choices; the personas use the names (`moodwave-ai-personas.md` §5.2), so renaming one is a sheet change too.

---

## 2. The River (continuous view, analytical)

A continuous ribbon of listening history moving through time.

| Visual property | Engine source (v5.x) |
|---|---|
| **Time axis** | snapshot epochs (weekly or monthly), in order; quiet epochs stay visible as gaps |
| **Width** | scrobble volume per epoch |
| **Color** | mean direction of the epoch, via the archetype blend (parametrics §6) |
| **Stripes** | runner-up archetypes as side stripes, width scaled by their share of plays |
| **Lateral sway** | the state machine (parametrics §5): *Fluid* = natural, rhythmic sway; *Rigidity* = a straight, unmoving line; *Fractionation* = the ribbon splits into separate streams |
| **Gaps** | empty or low-evidence epochs drawn as explicit gaps (dotted or faded), never interpolated as if observed (parametrics §7) |
| **Recalibrating** | after a long listening break, the first epoch is marked "recalibrating baseline" instead of showing a state (parametrics §4) |

Labels name states plainly ("steady", "exploring", "scattered"), never in clinical terms.

---

## 3. The Splash (shareable art)

A single-frame thumbprint of a period: a year, or an era the user selects.

- **Legs:** one leg per epoch (monthly at 2× depth; weekly at 4×; daily at 8×), radiating from the center clockwise like a clock (12 o'clock = January for a year view).
- **Length:** scrobble volume of the epoch (log-scaled).
- **Shape:** straight for steady epochs, increasingly bent for epochs with high supported RMS angular deviation (parametrics §4).
- **Core / fringe / droplets:** dominant archetype color at the core, runner-up bleeding along the edges, and small detached droplets for brief minority archetypes and outlier tracks.
- **Watermark** on the free tier.

Because the Splash is art, it may smooth and exaggerate for beauty. It must still never invent data: empty epochs are short stubs or gaps, not average-colored legs.

---

## 4. Open questions

- Which epoch length for the River by default (weekly vs. monthly), and how to zoom.
- Color-blind safe palette variants.
- Whether era labels from location periods (`TODO.md` §1) appear on the River.
