# Moodwave Rendering Specification (Renderer 1.0, draft)

**Status:** draft, 29 Nov 2026. The **presentation layer** of the three-layer architecture (`continuous-vet-parametrics.md`, "Architecture"). It turns engine output (scores, states, snapshots) into visuals. Visual changes never change the analysis.
**Source:** the archetype matrix and the River/Splash design from the original design notes, translated from the old 3-bit model to the continuous v5.x engine.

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
| + − + | Dreamy Euphoria | dream pop, shoegaze, ambient house, chillwave, liquid drum & bass | saturated violet `#8a2be2` |
| + + − | Pure Adrenaline | pop-punk, ska, rock 'n' roll, garage rock, brass & funk, uplifting indie rock | punchy orange `#f8741f` |
| + + + | Anthemic Triumph | festival EDM, eurodance, hyperpop, synthwave, epic orchestral | bright indigo `#8f8cf2` |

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

**Palette fixed 5 Dec 2026** (Jens, on the River prototype; background warm ochre `#efe2c4`). Archetypes are never mixed with each other across the whole cube: a period shows its top 2–3 archetypes as separate lanes (§2).

**Colour per sector (6 Dec 2026).** Each family's palette colour is its core colour, exactly at step 3/3/3. Per axis, the colour blends toward the octant across that axis's wall: step 1 by ~13 %, step 2 by ~5 %, steps 3 and 4 not at all (about 35 % in total at 1/1/1, which also takes 15 % of the brown centre `#6b4a2b`). Step 4 pushes outward: +6 % chroma per axis at the edge. Mixed in OKLab; all blend amounts scale with the "blend" slider (default 0.45 = the values above). Because the blend is per axis, wall sectors show which family they border.

**River streams and bands (6 Dec 2026).** Streams are found on a coarser 64 grid (4 bins per axis, edges at −0.5, 0, +0.5, soft assignment), because 512 sectors are too sparse for a month: a watershed on the cell counts gives up to three arms (under 10 % merge into the nearest), ordered by valence and named after the sector of their mean. Inside an arm, each band is one of the 512 sectors (at most 6, smaller ones folded into the nearest), in one fixed colour, ordered texture slowest (synthetic on top), then valence, then energy, as a snake. Each band's top carries a soft lightness crest (+0.07 OKLab L) instead of separator lines. Epoch file: `arms` (share, mean, name), `cells` per arm (sector, plays, mean, top albums), the album table and the name table.

Archetype names and colors are presentation choices; the AI reviews use the names too, so renaming one touches them as well.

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
- **Watermark** (optional).

Because the Splash is art, it may smooth and exaggerate for beauty. It must still never invent data: empty epochs are short stubs or gaps, not average-colored legs.

---

## 4. Open questions

- Which epoch length for the River by default (weekly vs. monthly), and how to zoom.
- Color-blind safe palette variants.
- Whether era labels from location periods appear on the River.
