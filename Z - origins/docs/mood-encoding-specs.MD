# Moodwave System Architecture: Continuous Function & Splash Feature

## I. The Volumetric Data Space: The V-E-T Sphere
Instead of tracking music as a flat chart, Moodwave processes every incoming track within a three-dimensional sphere. This coordinate space maps the profile of the user's music selections, creating a rolling historical baseline that serves as the anchor point for system analytics.

The system extracts the top tag cloud from the Last.fm track metadata and executes a frequency weight check against designated keyword buckets to toggle the binary V, E, and T switches:

*   **[BIT 1] - VALENCE (V) - *Emotional Direction***
    *   0 = Low Valence  --> Tags: *melancholy, sad, dark, depressing, bleak, gloom*
    *   1 = High Valence --> Tags: *happy, cheerful, uplifting, positive, feel good, bright*
*   **[BIT 2] - ENERGY (E) - *Pace and Movement***
    *   0 = Low Energy   --> Tags: *chill, ambient, slow, downtempo, relaxed, calm, mellow*
    *   1 = High Energy  --> Tags: *fast, energetic, intense, aggressive, driving, high tempo*
*   **[BIT 3] - TEXTURE (T) - *Perceptual Friction / Spatial Density***
    *   0 = Grounded     --> Tags: *heavy, raw, minimalist, basic, organic, acoustic, lo-fi*
    *   1 = Atmospheric  --> Tags: *ethereal, atmospheric, dream, synth, electronic, orchestral, complex, glitch*

### Polar Axis Alignment
The diagonal axis running through the bitwise sectors defines the user's psychological orientation:
*   **0-0-0 (The Inward Pole):** Low Valence, Low Energy, Grounded Texture. Represents absolute introspection, quiet isolation, or somatic recovery.
*   **1-1-1 (The Outward Pole):** High Valence, High Energy, Atmospheric Texture. Represents absolute expansion, social expression, or high-octane stimulation.

---

## II. Master Mood Color Matrix
The visual outputs for both the continuous wave and the splash are generated using the 8-tier bitwise matrix defined in mood-encoding-specs.txt:

| Code [V,E,T] | Mood Archetype | Core Sonic Markers | Color Overlay |
| :---: | :--- | :--- | :--- |
| **000** | The Deep Void | Dark Ambient, Slow Doom, Depressive Lo-Fi | 🖤 Charcoal Grey |
| **001** | Melancholic Nostalgia | Indie Folk, Sad Acoustic, Bitter-Sweet Piano | 💙 Ocean Blue / Slate |
| **010** | Aggressive Catharsis | Industrial Techno, Punk, Heavy Metal, Hardcore | ❤️ Bloody Crimson |
| **011** | Anxious Friction | Breakcore, Math Rock, Dark Club, Chaotic Beats | 💚 Venomous Neon Green |
| **100** | Cozy Comfort / Serenity | Ambient House, Warm Jazz, Soft Acoustic Chill | 💛 Golden Yellow / Soft Amber |
| **101** | Dreamy Euphoria | Dream Pop, Shoegaze, Liquid Drum & Bass | 💜 Pastel Violet / Rose Pink |
| **110** | Pure Adrenaline | Eurodance, Festival EDM, Hyperpop, Summer Hits | 🧡 Neon Orange / Elect. Yellow |
| **111** | Anthemic Triumph | Uplifting Indie Rock, Synthwave, Epic Orch. | 🌌 Deep Indigo |

---

## III. Core Standard Architecture: The Continuous Moodwave
The primary engine of Moodwave relies on a continuous, vertically scrolling visualizer stream. This function charts the user's historical listening data as an unbroken, evolving ribbon of raw musical choices moving through chronological time.

### 3D Wave Mapping Geometry
The geometry of the scrolling ribbon dynamically translates coordinate shifts within the V-E-T sphere into physical physical vectors on the screen:

*   **Y-Axis (Chronological Flow):** Time progresses downwards. The top of the screen displays the active moment, while history descends continuously into the past.
*   **X-Axis (The Macro-Path / System Telemetry):** Tracks the velocity of exploration and system stability via the lateral movement of the stream:
    *   *Sinusoidal Oscillation (Adaptive Drift):* Healthy musical exploration and emotional fluidity manifest as a natural, rhythmic left-to-right sway.
    *   *Linear Rigidity (The Loop/Freeze):* A total lack of coordinate exploration or behavioral trapping forces the river into a completely straight, unmoving flat line.
    *   *Fission / Fractionation (The Jolt):* Sudden, erratic shifts across non-bordering sectors cause the main river to fracture into distinct, isolated streams.
*   **Z-Axis (Line Thickness):** Reflects data volume. The absolute width of the ribbon scales based on scrobble density per time block. High musical consumption broadens the ribbon into a heavy band, while periods of silence narrow the stream into a thin thread.

### Multi-Mood Color Mapping & Stratification
The system calculates and layers the user's concurrent states for any given timeframe, creating a stratified ribbon:
*   **Primary Band:** The dominant mood archetype fills the core width of the ribbon.
*   **Secondary & Sub-Bands:** Runner-up moods border or stripe along the primary core, with the visual width of each stripe directly scaling as a function of its respective scrobble volume.

---

## IV. Extended Snapshot Feature: The Moodwave Splash! 🎨💥
While the continuous function acts as the observational engine, the **Splash** is the instantaneous, shareable snapshot of that entire dataset condensed into a single frame.

### The Visual Anatomy of a "Splash"
The Splash reimagines the linear timeline by anchoring the oldest data point to a central origin and radiating the timeline outward like a color-filled impact splatter.

*   **The Timeline (Radial Legs):** Each individual stream or "leg" extending from the center represents a segmented chronological block of the continuous wave (Month-by-Month or Week-by-Week).
*   **Chronology:** The legs spread out radially from the central origin point, moving clockwise to map the passage of time.
*   **Length & Scale (Z-Axis & X-Axis Translation):**     
    *   The **length** of each radial leg is directly proportional to the total scrobble count (Z-axis data) during that specific timeframe.
    *   The **deformity or crookedness** of the leg inherits the X-axis telemetry from the sphere: a perfectly straight leg denotes a routine, coordinate-stable period, whereas a slightly twisted, curved leg portrays a timeframe of wide, exploratory V-E-T coordinate shift.

### Color Overlay & Splatter Distribution
The multi-layered color logic from the continuous wave transfers directly onto the geometry of the splash:
*   **The Core:** The dominant primary mood color fills the thickest, central body of the radial leg.
*   **The Fringe:** The secondary mood color bleeds along the edges and tips of the leg.
*   **The Blotches:** Small splatters and droplets burst off the main leg, visually capturing minority, tertiary, or quaternary moods that briefly cropped up during that period.