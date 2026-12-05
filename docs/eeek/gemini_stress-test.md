# Moodwave Comprehensive Stress Test

**Date:** 29 November 2026  
**Scope:** Full cross-document audit (`cloud-middle-layer_2.md` v3, `continuous-vet-parametrics.md` v5.1, `moodwave-ai-personas.md` v3.1, `product-spec.md`, `SEV-math.MD`, `mood-encoding-specs.MD`, `TODO.md`).  
**Objective:** Identify hidden bottlenecks, mathematical contradictions, adversarial attack vectors, economic leaks, and operational blind spots before writing production code.

---

## Executive Summary

The Draft 3 architectural pivot—decoupling read traffic via static zstd-compressed SQLite snapshots on GitHub Releases/R2 and shrinking the cloud middle layer to a stateless gateway—is a **massive improvement**. It solves the 100 MB free-tier storage trap and eliminates read latency/privacy leaks.

However, cross-referencing all documents reveals **12 critical friction points** where assumptions collide across specs, math models, security boundaries, and monetization.

---

## 1. Security & Adversarial Vectors (The Middle Layer)

### 1.1 Sybil Attacks on `POST /v1/contributions` (CRITICAL)
* **The Assumption:** `cloud-middle-layer_2.md` §7.2 states a score is promoted when $k = 3$ independent contributions agree within $15^\circ$, without user IDs or device tokens, relying on IP rate-limiting in memory and random `batch_id`s.
* **The Failure Mode:** Because the client is open-source and authentication-free, an attacker does not need hash collisions (which SHA-256 prevents). They simply pick a real, popular track (`norm(artist):::norm(track)`), compute its legitimate 64-bit SHA-256 hash, and send **3 identical poisoned payloads** from 3 cheap residential proxies, Tor exit nodes, or IPv6 `/64` subnets.
* **Result:** Instant promotion into `delta_registry` and weekly baking into the master SQLite snapshot. Furthermore, if the attacker floods `crawl_queue` or `contribution_quarantine` with garbage hashes, they can exhaust the free-tier `< 10 MB` staging buffer (DoS via storage exhaustion).
* **Mitigation:**
  1. Require the client to submit the **raw top tags** (or hashed tag IDs + weights) alongside the V-E-T vector so the server can deterministically verify that `Moodwave.Core(tags) == submitted_VET` (prevents arbitrary coordinate injection; forces attackers to fake plausible tag sets).
  2. Never promote popular/existing tracks via crowd consensus alone—if a track has high lookup demand, route it exclusively to the server-side Catalogue Worker (`fetched` provenance). Only allow pure crowd promotion for long-tail tracks.
  3. Enforce a hard row cap (FIFO eviction) on `contribution_quarantine` so free-tier DB storage can never exceed ~5 MB.

### 1.2 The `GET /v1/tracks/delta?h=...` Privacy & Enumeration Leak (HIGH)
* **The Assumption:** 90–95% of tracks hit locally, and misses query `/v1/tracks/delta` anonymously.
* **The Failure Mode:** For a new user with 20,000 tracks, a 5–10% miss rate still means **1,000 to 2,000 uncached tracks** queried at once. If queried individually or in a single batch, the gateway sees a highly unique fingerprint of obscure tracks (which is *more* identifying than mainstream hits).
* **Mitigation:** Do not expose a per-hash `GET /v1/tracks/delta?h=...` endpoint at all. `delta_registry` holds at most 50,000 rows before a weekly re-bake. At 12 bytes/row, 50,000 rows is **~600 KB uncompressed (~320 KB zstd)**. Have clients download the entire `delta.sqlite.zst` file in one request—zero per-track leakage, zero database read queries on the gateway.

### 1.3 Client-Side Prompt Injection via MusicBrainz & Forged Payloads (MEDIUM)
* **The Assumption:** `cloud-middle-layer_2.md` §11 & `moodwave-ai-personas.md` §5.4 state that tracks resolving to MusicBrainz pass verbatim, while others become `[unverified track]`.
* **The Failure Mode:** The JSON payload is constructed **on the user's device** (`moodwave-ai-personas.md` §5). Because the app is open-source and there is no server-side verification of the payload before it hits the LLM, a user (or modified client) can trivially construct a fake JSON payload where `known: true` or bypass `[unverified track]` masking entirely to attempt prompt extraction of the secret character sheets (`persona-A`, `persona-B`, `persona-C`).
* **Mitigation:** Accept that client-constructed payloads cannot enforce MusicBrainz verification. Rely strictly on strong model-side fencing (`<listening_data>`), system-prompt hardening, and the gateway's **output leak scanner** (`cloud-middle-layer.md` §10) as the real security boundary.

---

## 2. Mathematical & Engine Contradictions

### 2.1 Unreconciled Spec Fork: `SEV-math.MD` vs. `continuous-vet-parametrics.md` (CRITICAL)
* **The Contradiction:** Two active documents define fundamentally different math:
  * `SEV-math.MD` uses **binary `[0,1]` inputs**, a rotation matrix $R$, **track-to-track** angular jumps ($\vec{u}_{\text{old}} \cdot \vec{u}_{\text{new}}$), and **Welford's EWMA variance** ($\text{Var}_\theta$).
  * `continuous-vet-parametrics.md` (v5.1) uses **continuous `[-1,1]` coordinates**, **track-to-pre-update-centroid** angles ($\theta$ against $C^-_{3d}$), **RMS angular deviation** ($\sqrt{B_h / M_h}$), and per-axis source masking.
* **Risk:** Implementing from the wrong file—or mixing formulas (e.g., using `SEV-math.MD`'s variance thresholds with `parametrics.md`'s RMS values)—will completely break state classification (`Rigidity` / `Fractionation`).
* **Action:** Explicitly mark `SEV-math.MD` and `mood-encoding-specs.MD` as **superseded/archived** so `continuous-vet-parametrics.md` v5.1 is the single source of truth.

### 2.2 The 12-Byte Schema Drops Per-Axis Source Masks (HIGH)
* **The Contradiction:**
  * `continuous-vet-parametrics.md` v5.1 §1.3 & §4 requires knowing **per axis** (`V`, `E`, `T`) whether the score came from `track`, `album_blend`, `album`, `artist`, or `none` (`src_A`). Specifically, **artist-level axes must NEVER enter angular (`SEV`) calculations**, and if $\sum m_A < 2$, no angle is recorded.
  * `cloud-middle-layer_2.md` §6.1 packs `flags` into **1 byte** with only **3 bits** for a single `source_level` per track!
* **The Failure Mode:** If a track gets Valence from `track` tags, Energy from `album` tags, and Texture from `artist` fallback, a single 3-bit track-level source flag cannot represent this. Worse, if the static snapshot marks the whole track as `track` or `album_blend`, the client engine will mistakenly include the `artist`-fallback Texture axis in $\theta$ calculations—violating v5.1's core rule against fake stability.
* **Mitigation:** Reallocate the 8 bits of `flags` in the 12-byte row:
  * **3 bits:** Angle-eligibility bitmask (`m_V`, `m_E`, `m_T` — `1` if `track`/`album_blend`/`album`, `0` if `artist`/`none`). This gives the client exact per-axis angle masking!
  * **2 bits:** Overall fallback tier (`track`, `album`, `artist`, `none`) for `source_mix` reporting.
  * **2 bits:** `q_meta` bucket (`0`, `0.25`, `0.50`, `0.75+`).
  * **1 bit:** Provenance (`fetched` vs. `consensus`).
  * *Total = 8 bits exact, zero schema size increase.*

### 2.3 Quantization Noise on Weak Vectors (`[-127, +127]`) (LOW–MEDIUM)
* **The Math:** Quantizing `[-1, 1]` to `int8` (`-127..+127`) gives a step size of $\Delta \approx 0.00787$.
* **Impact:** For normal vectors ($r_s > 0.2$), angular error is $< 0.5^\circ$ (negligible). However, near the neutral cutoff ($r_s \approx 0.15$) or the album-blend threshold (`|s_A| < 0.20`), quantization can shift a coordinate by $\pm 0.004$, occasionally flipping a borderline track across the neutral gray threshold (`0.15`) or slightly nudging `u = s / r_s`. Acceptable for a 12-byte budget, provided `Moodwave.Core` applies the neutral threshold (`r_s < 0.15`) *after* dequantizing.

---

## 3. Data & Scale Assumptions

### 3.1 The "90–95% Local Hit Rate" Assumption (HIGH)
* **The Assumption:** A 1.5M-track static registry will satisfy 90–95%+ of a new user's listening history.
* **Reality Check:** Music catalogs have an extreme power-law tail. While 1.5M top tracks cover mainstream pop/rock/hip-hop well, anyone listening to regional music (e.g., German cabaret/rap like *Pizzera & Jaus*, *Liedfett*, *Ohrbooten*), niche electronic subgenres, classical movements, or remasters (`"Track - 2011 Remaster"` vs `"Track"`) will experience **30–60% miss rates** on track-level keys.
* **Consequence:**
  1. New users with niche libraries will still trigger **5,000–10,000 Last.fm API calls** on initial sync. At 2–3 req/sec (polite client rate), initial sync takes **45–90 minutes**, not seconds.
  2. **Artist-level fallback (`~100k–250k` artists)** has a vastly higher hit rate (~85–95% even for niche listeners) and only takes **~1.5–3 MB** in the SQLite snapshot!
* **Mitigation:** Include a second table (`artist_registry`, ~250k rows = ~3 MB raw / ~1.8 MB zstd) inside `moodwave-registry-v*.sqlite.zst`. When a track misses `registry`, the client immediately gets a valid `artist` fallback locally without hitting Last.fm unless it wants to upgrade the track's resolution in the background.

### 3.2 Normalization Collisions & Remaster Fragmentation (MEDIUM)
* **The Assumption:** `norm(artist):::norm(track)` cleanly maps Last.fm scrobbles to unique identities.
* **Failure Modes:**
  1. **Over-aggressive normalization:** Stripping parentheses turns `"track (live)"`, `"track (acoustic)"`, and `"track (remix)"` into the same key—even though their V-E-T coordinates (especially Energy and Texture) are polar opposites.
  2. **Under-aggressive normalization:** Leaving `"2009 remaster"` or `"feat. X"` splits identical recordings into dozens of keys, slashing registry hit rates.
  3. **Cover songs:** `"Hurt"` by Johnny Cash vs. Nine Inch Nails are disambiguated by `artist`, which works—unless Last.fm's `autocorrect` or compilation tags mangle the artist string.
* **Action:** Define the exact normalization spec in `Moodwave.Core` (strip remaster/deluxe suffixes, preserve structural variants like `live`/`acoustic`/`remix`, normalize Unicode NFKC, fold whitespace/punctuation) *before* generating the v1.0 snapshot, because changing normalization invalidates all 1.5M SHA-256 hashes.

---

## 4. Product, Monetization & Legal Stress Test

### 4.1 The 2¢ AI Compute Ledger vs. Payment Processing Fees (CRITICAL)
* **The Assumption:** `product-spec.md` §4 proposes a **$2.00 deposit** via Stripe or Apple Pay, charging **2¢ per review** (1¢ LLM cost, 1¢ margin), with anonymous prepaid tokens (`cloud-middle-layer.md` §9.3).
* **The Financial Reality:**
  * **Stripe fees:** `$0.30 + 2.9%` on a `$2.00` charge = **$0.36 fee (18% lost immediately)**. On a `$1.00` deposit, 33% vanishes to Stripe.
  * **Apple App Store / Google Play IAP:** Apple takes **15%–30%** ($0.30–$0.60 on $2.00), AND Apple’s guidelines strictly prohibit using external Stripe links inside iOS apps to unlock digital features/consumables. Furthermore, consumable IAPs are tied to Apple receipts—making "zero-identity anonymous tokens" tricky if a user reinstalls the app and hits "Restore Purchases" (consumables cannot be restored via StoreKit; only non-consumables/subscriptions can).
  * **LLM Token Math:** A `highlights` payload (~8 KB $\approx$ 2,200 tokens) + cached system prompt (~2,000 tokens at 10% read cost $\approx$ 200 effective tokens) + 400-word output (~550 tokens) = ~2,950 tokens. On a frontier model (e.g., Claude Sonnet / GPT-4o class at ~$3/M input, $15/M output), one call costs **`$0.007 + $0.008 = ~1.5¢`**, leaving almost zero margin after payment processing fees. On Flash/Haiku-class models (`~$0.10–$0.80/M`), it costs `~0.1–0.4¢` (very profitable, *if* persona voice quality holds up).
* **Mitigation:**
  1. Set minimum top-up to **$5.00** (reduces Stripe fee overhead from 18% to 8.9%) or bundle 25–50 reviews into the **$4.99 Lifetime Unlock** so the 2¢ micro-ledger is only needed by heavy power users.
  2. Benchmark persona voice quality on smaller/cheaper models (Gemini Flash / Claude Haiku) early—if a frontier model is required for Jens/Countertop Trio wit, price micro-reviews at **5¢** instead of **2¢**.

### 4.2 Last.fm API Terms of Service & Rate Limits (HIGH)
* **The Assumption:** Devices use a gateway-distributed client key (`GET /v1/key`) to fetch tags directly from Last.fm, while a server worker crawls charts at 2 req/sec.
* **The Risk:**
  1. **Shared Key Ban Risk:** If 5,000 users install the app on launch week and all query Last.fm using the *same* `GET /v1/key` client key, Last.fm sees burst traffic from thousands of IPs under one API key. While Last.fm rate-limits primarily by IP + key, sudden aggregate spikes on a single key have historically triggered automated key suspension (Error 26).
  2. **Commercial Restriction:** Last.fm's standard API ToS prohibits commercial use without written permission, and their business/partnership inbox is notoriously slow to respond. Launching a paid tier ($4.99 + 2¢ ledger) before receiving approval puts the hosted client key at risk of revocation.
* **Mitigation:**
  * Including the **artist fallback table** in the static snapshot (§3.1) cuts initial client tag fetches by ~80%, dramatically lowering aggregate pressure on the shared client key.
  * Keep the **BYO API Key** path permanently available in Settings even in the hosted phase as an instant fallback if the shared key is ever throttled.

### 4.3 "Custom Energy Mix" OAuth Scope Creep (`product-spec.md` §3) (MEDIUM)
* **The Assumption:** A `$0 token cost` backend feature builds playlists and pushes them directly to Spotify/Apple Music via OAuth.
* **Reality Check:**
  * Spotify restricted Web API access in late 2024–2026: new apps are locked into **Development Mode** (max 25 allowlisted users) unless approved for Extended Quota Mode, which requires a registered business entity, commercial traction, and strict compliance reviews.
  * Building OAuth flows + track ID resolution (Last.fm string $\to$ Spotify URI) adds massive maintenance burden and contradicts the stateless, zero-account architecture.
* **Mitigation:** Defer direct Spotify/Apple Music OAuth to v2.0. In v1.0, export the generated "Custom Energy Mix" as a **copyable tracklist, M3U file, or Deezer/YouTube Music search links** directly on the device—zero OAuth, zero backend, zero third-party API gatekeeping.

### 4.4 GDPR & Anonymous Opt-Out Contributions (`cloud-middle-layer.md` §9.2) (LOW–MEDIUM)
* **The Assumption:** Because `POST /v1/contributions` strips IPs and user IDs, it is not personal data and can be opt-out.
* **Nuance:** Under EU GDPR / ePrivacy Directive (Art. 5(3)), accessing or transmitting information from a user's terminal equipment (even anonymized telemetry/contributions) can trigger consent rules depending on strict national interpretations (especially in Germany, e.g., TDDDG § 25), unless strictly necessary for the service requested by the user.
* **Mitigation:** During first-run onboarding, make the toggle an explicit **one-tap opt-in** ("Help build the free community mood library? Your listening history never leaves your phone." `[Yes, contribute scores]` / `[No thanks]`). Most users happily click Yes when privacy is clearly explained, eliminating regulatory ambiguity completely.

---

## 5. Summary Action Matrix

| Priority | Finding | Recommended Fix |
|---|---|---|
| **P0** | Sybil poisoning on `/v1/contributions` | Require raw tags + weights so server verifies `Moodwave.Core(tags) == V-E-T`; restrict crowd promotion to long-tail tracks; cap quarantine table rows. |
| **P0** | Reconcile `SEV-math.MD` vs `parametrics.md` | Archive `SEV-math.MD` and `mood-encoding-specs.MD`; lock `continuous-vet-parametrics.md` v5.1 as sole math spec. |
| **P1** | 12-byte schema loses per-axis angle mask | Repack the 1-byte `flags` field to store a **3-bit angle-eligibility mask** (`m_V, m_E, m_T`). |
| **P1** | Niche listener miss rates (30–60%) | Bundle a **250k-row `artist_registry` table (~2 MB zstd)** inside the static snapshot for instant local artist fallbacks. |
| **P1** | Delta lookup privacy & DB read load | Replace `GET /v1/tracks/delta?h=...` with a single static `delta.sqlite.zst` (~300 KB) download. |
| **P2** | 2¢ ledger fee erosion & Apple IAP rules | Raise minimum top-up to $5, bundle starter credits in the $4.99 unlock, and benchmark Flash/Haiku models for persona quality. |
| **P2** | Spotify OAuth gatekeeping | Drop OAuth playlist push from v1.0; export local M3U / tracklists instead. |