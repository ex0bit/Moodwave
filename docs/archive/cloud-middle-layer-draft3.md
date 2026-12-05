# Moodwave Cloud Middle Layer

**Version:** draft 3, 29 Nov 2026  
**Status:** concept, architecture updated to static release distribution. Previous drafts: `archive/cloud-middle-layer-draft2.md`, `archive/cloud-middle-layer-draft1.md`

---

## 1. What it is for

The Moodwave engine runs on the device: one user, one SQLite file, and complete offline capability. The middle layer exists to solve three specific challenges without compromising privacy or incurring hosting debt:

1. **The Shared V-E-T Library (Track Mood Registry).** A new user shouldn't have to fetch Last.fm tags for 20,000 tracks. Every track's mood score is computed once and shared.
2. **Key management.** Handing out and rotating client API keys so keys don't have to be hardcoded into open-source app binaries.
3. **AI Persona reviews.** Persona sheets live model-side; the middle layer relays ephemeral roast requests without storing personal histories.

### The Architectural Shift in Draft 3: Decoupling Read from Write
In earlier drafts, the middle layer was assumed to host the entire 1.5M+ track database in a live, always-on PostgreSQL instance. Squeezing this into a 100 MB free-tier hosting limit was a brittle bottleneck.

**Draft 3 completely decouples the database:**
- The primary Track Mood Registry **does not live on the middle layer server**. It is compiled into a static, versioned SQLite snapshot (`moodwave-registry-v*.sqlite.zst`) and distributed via **GitHub Releases or a CDN (Cloudflare R2)**.
- Devices download this compressed snapshot once (~15–17 MB for 1.5M tracks). Lookups for 90–95%+ of listening history happen **locally on the handheld** at microsecond speed with zero server traffic and zero privacy leakage.
- The cloud middle layer shrinks into a **lightweight, stateless gateway**: it handles key handout, relays ephemeral AI reviews, and operates a tiny staging queue for contributions of previously unknown tracks.

Personal listening history **never** touches the server.

---

## 2. Sources & Prior Art

- `continuous-vet-parametrics.md` v5.1: local metadata cache keyed by normalized identity (`norm(artist):::norm(track)`), directional weight, and offline engine.
- `moodwave-ai-personas.md` v3.1: highlight-reel (~5–10 KB) payload and ID-addressed model-side character sheets.
- `TODO.md` §1: location periods for local time-of-day accuracy.
- `product-spec.md` §5: backend tier assumptions and free-tier acquisition strategy.
- Architecture review (29 Nov 2026): rejection of xxHash for untrusted inputs, rejection of SipHash due to secret-key client constraints, adoption of 64-bit truncated SHA-256, and decoupling the database into static release assets.

---

## 3. Architecture

```
 ┌─────────────────────────── Distribution CDN / GitHub ────────────────────────────┐
 │  Static Release Assets (Free bandwidth & storage)                               │
 │   • moodwave-registry-v1.0.sqlite.zst (~16 MB, 1.5M tracks)                     │
 │   • Periodic updates compiled via GitHub Actions / batch worker                 │
 └───────────────────────────────────────┬──────────────────────────────────────────┘
                                         │ Initial download / periodic refresh
                                         ▼
 ┌── Device (Handheld App) ────────────────────────────────────────────────────────┐
 │                                                                                 │
 │  Local Storage:                                                                 │
 │   • Private user SQLite: scrobbles, snapshots, saved reviews, location periods  │
 │   • Downloaded static registry SQLite (WITHOUT ROWID, 64-bit hash key)          │
 │                                                                                 │
 │  Lookup flow:                                                                   │
 │   1. Check local static registry (90–95% hits, 0 network, microsecond speed)   │
 │   2. For misses: query dynamic delta API or fetch tags directly from Last.fm   │
 │   3. Compute V-E-T locally via Moodwave.Core and stage contribution             │
 └─────────────┬──────────────────────────┬────────────────────────────────────────┘
               │                          │
               │ HTTP API (Lightweight)   │ Direct Last.fm API calls
               ▼                          ▼
 ┌── Moodwave Cloud (Stateless Gateway) ─┐ ┌── Last.fm API ────────────────────────┐
 │                                       │ │                                       │
 │  Endpoints:                           │ │  • Scrobble history (device)         │
 │   • GET  /v1/key (key handout/rot.)   │ │  • Tag lookups for misses (device)    │
 │   • GET  /v1/tracks/delta (misses)    │ │  • Chart crawls (server worker)       │
 │   • POST /v1/contributions (staging)  │ └───────────────────────────────────────┘
 │   • POST /v1/reviews (ephemeral AI)   │
 │                                       │
 │  Storage (~5–10 MB staging buffer):   │
 │   • Contribution quarantine queue     │
 │   • Delta table (promotions since vN) │
 └───────────────────────────────────────┘
```

---

## 4. API Keys & Traffic Roles

| Actor | Talks to Last.fm for | Key Used |
|---|---|---|
| **Device** | User's scrobble sync; tag fetches for unknown tracks | Open phase: user's own key. Hosted phase: client key from `GET /v1/key`. |
| **Catalogue Worker** | Chart crawls, popularity ranking, seeding top artists/tracks | Dedicated server worker key, kept server-side. |
| **Cloud Gateway** | Never calls Last.fm directly; only serves clients | Holds shared secrets; coordinates review requests. |

### 4.1 Key Handout (`GET /v1/key`)
In the hosted app release, the client fetches the current Last.fm client key from the gateway. The key is not secret (it travels in URLs), but dynamic distribution enables instant rotation if a key gets throttled or abused, without forcing an app store release.

---

## 5. Track Identity & The Hash Selection

Every track is identified by its normalized string:
```
track_key = norm(artist):::norm(track)
```

To achieve extreme compactness on disk and wire, internal indices use an 8-byte (64-bit) integer hash $h$.

### 5.1 Why xxHash is Rejected
xxHash (xxh64, xxh3) is a non-cryptographic hash engineered for hashtable speed. It provides **zero second-preimage resistance**. Because anyone can submit contributions, an attacker could trivially craft a malicious string `fake_artist:::fake_title` whose 64-bit xxHash collides with a popular target track (e.g. Queen's *Bohemian Rhapsody*). The attacker could then inject poisoned V-E-T coordinates aimed directly at that song.

### 5.2 Why SipHash with a Server Secret Fails
SipHash is a keyed PRF that resists collision attacks, but only if the key remains secret. If the server keeps the key secret, client devices cannot independently compute the lookup hash $h$ offline. If the key is embedded in the client binary, the secret is public (open source), defeating the security guarantee.

### 5.3 The Standard: Truncated Cryptographic Hash (SHA-256)
Moodwave standardizes on the **first 8 bytes (64 bits) of SHA-256** (or BLAKE3):
$$h = \text{truncate}_{64}(\text{SHA-256}(\text{track\_key}))$$

1. **Targeted Preimage Resistance ($2^{64}$):** For an attacker to deliberately target an existing popular track, finding a colliding string requires $\approx 2^{64} \approx 1.84 \times 10^{19}$ SHA-256 evaluations. This is computationally infeasible.
2. **Accidental Collision Probability ($6 \times 10^{-8}$):** By the birthday paradox, for $N = 1.5 \times 10^6$ tracks, the probability of any accidental collision occurring across the entire catalogue is:
   $$P(\text{collision}) \approx \frac{N^2}{2 \times 2^{64}} = \frac{(1.5 \times 10^6)^2}{3.68 \times 10^{19}} \approx 6.1 \times 10^{-8}$$
   Even at $N = 10 \times 10^6$ tracks, the probability is only $\approx 2.7 \times 10^{-6}$ (less than 3 in a million).
3. **Zero App Footprint:** SHA-256 is natively implemented and hardware-accelerated in every major operating system runtime (Apple `CryptoKit` / `CommonCrypto`, Android Java `MessageDigest`, and Browser `crypto.subtle`). It requires 0 KB of additional binary dependencies.

---

## 6. The Static Distribution Model (Lifting the 100 MB Limit)

By decoupling the read-heavy catalogue from the cloud server, storage and bandwidth limitations are solved permanently.

### 6.1 Record Sizing & Structure
Each track entry requires exactly **12 bytes**:
- `h` (8 bytes): 64-bit truncated SHA-256 hash
- `v`, `e`, `t` (3 bytes): Quantized signed bytes ($-127 \dots +127$)
- `flags` (1 byte): Source level (track/album/artist), provenance (consensus/fetched), $q_{\text{meta}}$ bucket, reserve bits

### 6.2 Catalogue Footprint Comparison (1.5 Million Tracks)

| Format | Raw Size | Compressed (zstd) | Distribution Target |
|---|---|---|---|
| **Packed Binary Bucket** | **18 MB** | **~15 MB** | Embedded asset or CDN download |
| **SQLite (`WITHOUT ROWID`)** | **31 MB** | **~16.5 MB** | **Recommended standard snapshot** |
| PostgreSQL 16 (live hosted) | 96 MB | N/A (RAM + disk) | Barely fits 100 MB tier; query overhead |

Compressed sizes measured 29 Nov 2026 (zstd level 19, 1.5M synthetic rows with SHA-256 keys and clustered V-E-T values). The 8 hash bytes per row are random and barely compress, so ~15 MB is close to the floor for 1.5M tracks; real V-E-T values may compress slightly better than the synthetic ones.

### 6.3 Distribution Strategy
- The baseline catalogue of 1.5M tracks (or expanded to 5M+ tracks) is compiled into a standalone SQLite database clustered on $h$:
  ```sql
  CREATE TABLE registry (
    h INTEGER PRIMARY KEY,
    v INTEGER NOT NULL,
    e INTEGER NOT NULL,
    t INTEGER NOT NULL,
    flags INTEGER NOT NULL
  ) WITHOUT ROWID;
  ```
- The snapshot is compressed with `zstd` (~16 MB) and hosted as an asset on **GitHub Releases** or **Cloudflare R2**. GitHub allows release files up to 2 GB with free, unlimited global bandwidth; Cloudflare R2 has zero egress fees.
- Handheld apps download this file upon installation or over unmetered Wi-Fi. 
- Lookups on the device are local SQLite B-Tree index seeks ($\mathcal{O}(\log N)$, under 0.05 milliseconds per track), completely offline.

---

## 7. Dynamic Flows & Lifecycle

### 7.1 Client Sync & Lookup
1. **Local Sync:** The app fetches recent scrobbles from Last.fm.
2. **Local Registry Seek:** For each unique track, the app checks its local static `registry.sqlite`. Over 90% of tracks hit instantly.
3. **Delta Lookup:** For misses, the app queries `GET /v1/tracks/delta?h=...` to check if the middle layer has verified the track since the last snapshot release.
4. **Local Fallback & Scoring:** For remaining misses, the app fetches tags from Last.fm directly, scores the track locally with `Moodwave.Core`, and writes it to its local cache.
5. **Anonymous Contribution:** The app submits unknown track tags/scores to `POST /v1/contributions`.

### 7.2 Contribution Trust & Promotion
1. **Quarantine:** Incoming contributions are untrusted and land in the middle layer's quarantine queue.
2. **Consensus Rule:** A track score is promoted to the dynamic delta table when:
   - $k = 3$ independent contributions agree within angular distance $< 15^\circ$, or
   - The Catalogue Worker fetches and validates tags independently.
3. **Snapshot Re-baking:** Once a week (or when the delta table accumulates 50,000 new tracks), a GitHub Actions workflow:
   - Dumps the verified delta into the master dataset.
   - Builds a new `moodwave-registry-v1.x.sqlite.zst`.
   - Publishes a new GitHub release asset.
   - Flushes the middle layer's promoted delta buffer.

---

## 8. Lean Middle Layer Data Model

The middle layer only hosts the dynamic transition buffer:

```sql
-- Staged untrusted contributions
CREATE TABLE contribution_quarantine (
  id BIGSERIAL PRIMARY KEY,
  track_hash BIGINT NOT NULL,              -- 64-bit truncated SHA-256
  track_key TEXT NOT NULL,                 -- norm(artist):::norm(track)
  v SMALLINT NOT NULL,
  e SMALLINT NOT NULL,
  t SMALLINT NOT NULL,
  q_meta SMALLINT NOT NULL,
  tag_count INT NOT NULL,
  engine_version INT NOT NULL,
  batch_id UUID NOT NULL,                  -- Ephemeral batch identifier
  received_at TIMESTAMPTZ DEFAULT NOW()
);

-- Promoted tracks since the last static release
CREATE TABLE delta_registry (
  h BIGINT PRIMARY KEY,                    -- 64-bit truncated SHA-256
  v SMALLINT NOT NULL,
  e SMALLINT NOT NULL,
  t SMALLINT NOT NULL,
  flags SMALLINT NOT NULL,
  promoted_at TIMESTAMPTZ DEFAULT NOW()
);

-- High-priority crawl queue for Catalogue Worker
CREATE TABLE crawl_queue (
  track_key TEXT PRIMARY KEY,
  priority REAL NOT NULL DEFAULT 1.0,
  attempts INT DEFAULT 0,
  next_attempt_at TIMESTAMPTZ
);
```

**Total Storage Footprint on Middle Layer:** Under **10 MB**, well within any free-tier hosting limits.

---

## 9. Privacy Model: Music, Not Listeners

1. **Zero-Knowledge Catalogue:** Because 90–95% of track lookups occur locally inside the downloaded SQLite database, the middle layer never sees the user's library.
2. **Anonymous Contributions:** Submissions to `POST /v1/contributions` carry no user ID, no device token, and no session identifier. Tracks are shuffled into small batches (100–200 tracks) with random `batch_id`s spread over time to prevent library fingerprinting.
3. **IP Ephemerality:** IP addresses are processed in memory at the edge for rate limiting and DDoS prevention; they are never logged or joined to contributions.
4. **Ephemeral AI Reviews (`POST /v1/reviews`):**
   - The device sends an extracted highlight payload (`moodwave-ai-personas.md` §5).
   - The gateway attaches a random ephemeral UUID to relay the request to the LLM model.
   - As soon as the streaming response finishes, payload, prompt, and response are discarded from server memory. No review cache exists on the server; the review is stored solely on the user's device.

---

## 10. AI Persona Review Engine

- Character sheets reside entirely on the model side as cached system prompts or skills (`persona-A`, `persona-B`, `persona-C`).
- Devices submit compact, device-extracted highlight summaries (~5–10 KB) rather than raw scrobble dumps.
- Requests pass an ID, mode, language, and fenced `<listening_data>`.
- The gateway enforces a strict leak check before returning the text, filtering out internal anchor names or unprompted system leaks.

---

## 11. Hosting Strategy (True Free Tier)

| Component | Technology | Cost / Limitations |
|---|---|---|
| **Static Catalogue** | GitHub Releases / Cloudflare R2 | **$0 / mo.** Unlimited bandwidth, 2 GB file limits. |
| **Gateway API** | Cloudflare Workers or Fly.io / Hetzner micro | **$0 / mo.** Free-tier handles 100k+ req/day easily. |
| **Delta & Staging DB** | Cloudflare D1, Turso (SQLite), or Supabase Postgres | **$0 / mo.** Active data volume is <10 MB. |
| **Release Builder** | GitHub Actions (cron scheduled) | **$0 / mo.** Generates and compresses SQLite snapshots. |

The system has no single points of hosting failure and scales gracefully without operational cost spikes.

---

## 12. Roadmap

1. **Local-First Core:** Solidify `Moodwave.Core` (normalization, truncated SHA-256 hashing, vector math).
2. **Offline Snapshot Generator:** Batch script to convert raw Last.fm/MusicBrainz dumps into the lean 12-byte SQLite `WITHOUT ROWID` table.
3. **GitHub Release Pipeline:** Automated build and zstd compression of `moodwave-registry-v1.0.sqlite.zst`.
4. **App Client Integration:** Handheld engine downloads and mounts the static registry for instant local lookups.
5. **Gateway Staging & AI Relay:** Minimal API implementation for key distribution, delta queries, contribution quarantine, and ephemeral LLM proxying.
