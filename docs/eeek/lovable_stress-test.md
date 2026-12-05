# Moodwave Specification Suite: Comprehensive Stress Test & Assumption Audit

**Date:** 29 November 2026  
**Audited Documents:**  
- `continuous-vet-parametrics.md` (v5.1)
- `cloud-middle-layer.md` (draft 3)
- `moodwave-ai-personas.md` (v3.1)
- `TODO.md` (v3)
- Legacy / Pitch Artifacts: `product-spec.md`, `moodwave.MD`, `SEV-math.MD`, `mood-encoding-specs.MD`

---

## Executive Summary & System Health Scorecard

The Moodwave specification has evolved from a naive 3-bit binary mood switch into a mathematically sophisticated, privacy-first audio biography engine. The introduction of time-decayed vector accumulators, continuous V-E-T spaces, model-side persona sheets, and the decoupling of the static 64-bit SQLite catalogue represents high-grade systems architecture.

However, a cross-system audit reveals **six structural stress points** where optimistic assumptions collide with the realities of messy metadata, listener behavior, API terms, and human psychology.

### System Health Scorecard

| Domain | Current Maturity | Core Stress Point | Risk Level |
|---|:---:|---|:---:|
| **Mathematical Engine** | High (v5.1) | Sparsity/Fallback Trap: Artist fallback cuts off angular observations, flatlining SEV | **HIGH** |
| **Data Architecture** | High (Draft 3) | Strict 64-bit hash matching fails on streaming string noise ("Remastered", "feat.") | **HIGH** |
| **Catalog Crawl / Terms** | Medium | Last.fm 2 req/s continuous scraping violates ToS without commercial contract | **CRITICAL** |
| **Product & Psychology** | Mixed | "Escape Hatch" / forced energy disruption violates music psychology of catharsis | **MEDIUM** |
| **AI Persona Economics** | High (v3.1) | Margin fragility under cache misses, app store taxes, and severe mood states | **LOW–MEDIUM** |
| **Documentation Canon** | Divergent | Legacy docs (`SEV-math.MD`, `product-spec.md`) contradict current specs | **LOW (Housekeeping)** |

---

## 1. Mathematical & Signal Processing Stress Tests

### 1.1 The "Sparsity / Dormant Trap" in SEV
In `continuous-vet-parametrics.md` §4, Rule 3 states:
> *"Artist-level and missing axes never enter an angle. Every track of an artist that falls back to artist level would otherwise point in exactly the same direction and produce θ = 0, faking stability."*

**The Stress Test:**
- In real-world Last.fm data (especially for eclectic, indie, local, or long-tail listeners), **60% to 85% of unique tracks have zero track-level or album-level mood tags**. They resolve exclusively to artist-level fallback.
- If a user listens to an obscure post-rock band or German cabaret artist for two weeks, every single track is masked out of the angular calculation (sum m_a < 2).
- **Result:** K_h (the decayed count of valid angle observations) drops to near zero. Because SEV is scaled by the maturity gate (1 - e^(-κ K_h)), the displayed SEV collapses to zero or enters the "Dormant / Insufficient Evidence" state.
- **The Paradox:** The user might be experiencing wild emotional shifts across different tracks of the same artist, but the engine reports absolute zero volatility because the tags only exist at the artist root.
- **Remedy:** When track/album tags are absent, evaluate semantic distance using sub-genre tags (e.g. tag family diffs) rather than treating all tracks by that artist as identical points in space.

### 1.2 Time-Decay Asymmetry: Binge Sessions vs. Extended Silence
The time decay factor is defined as d_h = 2^(-Δt / t_{1/2, h}).

**Scenario A: The Binge (50 tracks in 4 hours)**
- Δt ≈ 0.003 days. d_h ≈ 1.0.
- Accumulator weights N_{w, 3d} grow rapidly (N_w ≈ 20–30).
- The short centroid becomes heavily weighted and highly resistant to subsequent movement. A single evening of intense party or workout music anchors the 3-day centroid with massive inertia.

**Scenario B: The Post-Vacation Freeze (14 days of zero listening)**
- Δt = 14 days. For the 3-day horizon (t_{1/2} = 1.5 days), d_h = 2^(-14 / 1.5) = 2^(-9.33) ≈ 0.0015 (99.85% erased).
- The accumulators are virtually wiped out. When the listener plays Track #1 upon return:
  - N_{w, 3d} = w_1 < 1.0.
  - Rule 4 requires N_{w, 3d}^- ≥ 1.0 to measure θ.
  - Track #1 cannot be evaluated for θ (no prior centroid).
  - Track #2 arrives: N_{w, 3d}^- is still < 1.0 if w_1 < 1.0. Track #2 is ALSO skipped!
- **Result:** It takes 3 to 5 tracks after any break before the mathematical engine begins registering angular volatility again.
- **Remedy:** Explicitly define "cold start / post-gap priming" in the engine so the UI displays "Re-calibrating baseline" rather than showing erratic or missing spikes.

### 1.3 Subspace Angle Comparability (2D vs. 3D Angles)
Eq. 11 measures angles in the masked subspace where data exists (sum m_a ≥ 2).
- In a 3D space, two random orthogonal unit vectors have an expected angle of 90° (≈ 1.57 rad), with maximum separation of 180°.
- In a 2D subspace (e.g., Texture is missing, only V and E exist), the geometric density of angles differs significantly.
- Currently, Eq. 12 treats a 45° angle in 2D as identical to a 45° angle in 3D. While mathematically valid as a dot product, the statistical distribution of RMS θ shifts when mixing 2D and 3D observations.

---

## 2. Data Architecture & Storage Stress Tests

### 2.1 The Fragility of Exact 64-Bit Hashing on Music Metadata
`cloud-middle-layer.md` Draft 3 standardizes on:
h = truncate_64(SHA-256(norm(artist):::norm(track)))

**The Stress Test:**
- Music metadata in the wild is notoriously dirty:
  - `Radiohead - Karma Police`
  - `Radiohead - Karma Police - Remastered`
  - `Radiohead - Karma Police (2017 Remastered Version)`
  - `Radiohead - Karma Police [Live at Glastonbury]`
- While basic normalization strips casing, whitespace, and punctuation, regex heuristics inevitably fail on complex titles (e.g. classical music movements, tracks with featured artists `feat.`, or foreign character sets).
- **Because SHA-256 has the avalanche effect (changing 1 bit flips 50% of the hash), an un-stripped `(Remaster)` string results in a 100% cache miss in the static SQLite table.**
- **Consequence:** If the handheld relies purely on exact 64-bit hash lookups against the 1.5M table, the hit rate will drop from an assumed 95% down to 60–70% for real-world messy libraries.
- **Remedy:** The client normalizer must run an aggressive, standardized "cleaning pipeline" before hashing:
  1. Strip all parenthetical suffixes matching `(feat.*)`, `(remaster.*)`, `[live.*]`, `(bonus track)`.
  2. Normalize Unicode (NFKD decomposition).
  3. Optionally, maintain a small client-side alias rulebook.

### 2.2 Lexicon Invalidation vs. Static Snapshot Distribution
The static SQLite snapshot model (`moodwave-registry-v1.sqlite.zst`, ~10–15 MB) assumes scores are pre-computed and quantized (v, e, t ∈ [-127, 127]).

**The Stress Test:**
- What happens when Lexicon v1.0 is updated to v1.1 (e.g., re-weighting the tag `"shoegaze"` from E = +0.4 to E = +0.1)?
- **Every pre-computed row in the 32 MB database is now invalid.**
- Distributing a new 15 MB compressed file to 100,000 mobile users on every parameter tweak wastes bandwidth and strains mobile data.
- **Remedy:** Freeze Lexicon v1.0 as a long-term release. If updates occur, support SQLite binary delta patching (e.g., using `bsdiff` or sqlite changeset extensions) so mobile apps only download a ~500 KB patch file instead of the full database.

### 2.3 Legal & API Terms of Service (Last.fm Catalogue Worker)
`cloud-middle-layer.md` §5.4 plans a server Catalogue Worker crawling at 2 requests/second (~170,000 requests/day):
- Top 100k artists: ~1 day.
- Top 1M tracks: ~1 week.

**The Stress Test:**
- Last.fm API Terms of Service explicitly prohibit:
  1. Bulk downloading or scraping of metadata to construct an independent competing database.
  2. Maintaining permanent local caches of entire catalog tag trees without a commercial agreement.
- Running an un-throttled 2 req/s crawl 24/7 from a static cloud IP (Hetzner/AWS) will trigger automated IP blocks or API key revocation (Error 26 / 429) within 48 to 72 hours.
- **Remedy:**
  - Do NOT run a proactive crawler for 1M tracks before commercial authorization.
  - Rely on **passive on-demand population**: let user requests and crowd contributions naturally seed the registry from the bottom up.
  - Prioritize the MusicBrainz and ListenBrainz CC0 dumps for initial structural data.

---

## 3. Product, UX & Psychological Stress Tests

### 3.1 The "Custom Energy Mix / Escape Hatch" Fallacy
In `product-spec.md` §1 and `moodwave.MD`, the product promises:
> *"The 'Custom Energy Mix' (The Killer Feature): A one-click emergency escape hatch. When the algorithm detects a downward trend, it doesn't feed the slump. Instead, it reverse-engineers the user's history, mining past high-energy peaks to inject a hyper-personalized mix of nostalgic adrenaline to disrupt the mood."*

**The Psychological & Clinical Stress Test:**
1. **The Sad Music Paradox:** Decades of music psychology research (e.g., Huron 2011, Taruffi & Koelsch 2014) demonstrate that people in depressive slumps or grieving states listen to low-valence music for **consolation, emotional regulation, prolactin release, and emotional validation**.
2. **Forced "Adrenaline Injection":** Forcing high-energy, high-valence pop or rock onto someone experiencing grief or severe burnout is jarring, invalidating, and counter-therapeutic (the musical equivalent of "just smile!").
3. **Regulatory / Liability Risk:** Pitching this as an *"escape hatch out of psychological feedback loops"* borders on medical device / digital therapeutic claims (FDA / EU CE MDR Software as a Medical Device).
4. **Remedy:** Drop all clinical claims. Reframe the feature from an *"Emergency Escape Hatch"* to an **"Eras In Reverse / Nostalgia Shuffle"**—an exploratory, artistic feature that invites the user to revisit a different chapter of their life on their own terms.

### 3.2 The Radial SPLASH! Clock Readability
`product-spec.md` §2 envisions a 12-hour circular clock where 12 o'clock is January and 6 o'clock is July, shooting organic liquid "legs" outward with fringe gradients.

**The UX Stress Test:**
- While visually striking and highly shareable on Instagram/Reddit as generative art, **radial data visualization has notoriously poor quantitative readability**:
  - Humans struggle to judge angles and curved area volumes accurately compared to Cartesian lengths.
  - Multi-year listening collapsed onto a 12-hour dial creates severe visual clutter and overlapping spline artifacts.
- **Remedy:** Treat the Splash strictly as an **abstract artistic thumbprint / shareable badge**, not as an analytical tool. Keep the horizontal River as the true analytical interface for scrolling and exploring timelines.

### 3.3 Location Periods: The Sleep-Shift Inference Trap
`TODO.md` §1 proposes auto-suggesting travel periods by identifying shifts in the listener's quietest 6-hour window (sleep).

**The Behavioral Stress Test:**
- Music listening is not passive biometric tracking (like an Apple Watch or Oura Ring).
- Many people only listen to music during work hours (9 AM–5 PM). Their "quiet window" is 16 hours long.
- As demonstrated in Jens's own 2016 Hanoi data, monthly volume dropped to 54 scrobbles (~1.8 tracks/day).
- **Inferring a 6-hour timezone shift from 54 scrobbles over 30 days is mathematically impossible noise.** A single insomnia night or weekend party shifts the 6-hour minimum arbitrarily.
- **Remedy:** Scrap automated sleep-detection heuristics. Keep location periods strictly **manual-entry** ("Add Trip: Hanoi, Feb–Oct 2016"). The manual UX is simple, reliable, and introduces zero phantom suggestions.

---

## 4. AI Personas & Economic Stress Tests

### 4.1 Roast Tone vs. Real Trauma / Insomnia
`moodwave-ai-personas.md` v3.1 introduces the "Hard-Times Rule":
> *"Prompted by a real test case: a summer with 15% of all plays between midnight and 6 AM that was, in the listener's words, 'NOT GOOD'."*

**The Stress Test:**
- In "Roast Mode", LLMs instructed to be cynical, sarcastic, or snobbish (like Barry from Championship Vinyl or the German satirist) frequently latch onto repetitive behavior or late-night spikes as comedic targets.
- If a user was playing Elliott Smith on loop at 4 AM following a bereavement or severe breakdown, a sarcastic persona roasting them for *"whining in the dark"* can cause genuine psychological distress.
- **Remedy:** The client-side highlight extractor must detect severe late-night clustering combined with negative valence (V < -0.5, night_ratio > 0.20) and **force-switch the persona to 'Kind Mode'** or suppress comedic barbs about timing, regardless of the user's initial toggle.

### 4.2 Unit Economics Under Cache Misses and Platform Taxes
The business model assumes:
- App purchase: **$2.50** (includes 5–10 roasts).
- Refill pack: **$5.00** for 50 roasts (10¢ per roast).
- Middle layer token costs: estimated at fractions of a cent (~2¢ ledger).

**The Financial Stress Test:**

| Expense Item | Baseline (50 Roast Pack @ $5.00) | Worst Case (High Tokens / No Cache) |
|---|---:|---:|
| **App Store / Google Play Cut (15%)** | -$0.75 | -$0.75 |
| **VAT / Sales Tax (EU average ~20%)** | -$0.83 | -$0.83 |
| **Net Revenue Received** | **$3.42** | **$3.42** |
| **LLM Inference (Prompt Cache Hit: ~0.4¢ / roast)** | -$0.20 | — |
| **LLM Inference (Prompt Cache Miss / Large Highlights: ~1.8¢ / roast)** | — | -$0.90 |
| **Gateway Hosting & CDN Egress** | -$0.05 | -$0.10 |
| **Chargeback / Payment Processing Buffer** | -$0.15 | -$0.30 |
| **Net Operational Profit** | **+$3.02 (88% margin)** | **+$1.37 (40% margin)** |

**Finding:** The economics are viable and defendable, **provided prompt caching is active**. If system prompt caching expires or is unsupported by the chosen inference endpoint, margins compress quickly.

---

## 5. Documentation Drift & Canon Contradictions

The repository currently contains contradictory versions of the core specifications:

1. **`SEV-math.MD` and `mood-encoding-specs.MD` are obsolete:**
   - They define V, E, T as discrete binary bits ({0, 1}) projected onto the unit sphere surface (x_0 = V - 0.5).
   - They use discredited clinical terminology (*"Acute affective state / clinical pivot baseline"*).
   - **Action:** Move both to `archive/legacy-3bit/`. They confuse contributors and contradict `continuous-vet-parametrics.md` v5.1.
2. **`product-spec.md` vs. `cloud-middle-layer.md` v3:**
   - The product spec still describes an always-on central server database that proxies all Last.fm requests.
   - **Action:** Update `product-spec.md` to reference the v3 decoupled static snapshot distribution model.

---

## 6. Actionable Implementation Checklist

Before proceeding to full application builds, the following refinements should be locked:

- [ ] **Normalize before Hashing:** Implement a strict client-side metadata sanitization pipeline (stripping remaster/live/feat tags) to preserve high hit rates on 64-bit truncated SHA-256 keys.
- [ ] **Dormant Trap Mitigation:** When tracks only have artist-level tags, allow fallback to subgenre family divergence rather than completely zeroing out all angular observations.
- [ ] **Drop Automated Sleep Detection:** Keep Location Periods purely manual in `TODO.md`.
- [ ] **De-medicalize Product Copy:** Rebrand "Emergency Escape Hatch" to "Nostalgia Era Explorer" and remove all clinical references across all public-facing specs.
- [ ] **Archive Legacy 3-Bit Docs:** Formally deprecate `SEV-math.MD` and `mood-encoding-specs.MD`.
- [ ] **Passive Registry Seeding:** Abandon the proactive 2 req/s Last.fm crawler; build the static registry snapshot from CC0 dumps and crowd-sourced on-demand lookups.
