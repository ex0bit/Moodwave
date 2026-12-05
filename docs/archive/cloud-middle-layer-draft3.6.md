# Moodwave Cloud Middle Layer

**Version:** draft 3.6, 2 Dec 2026
**Status:** concept. Architecture: static registry snapshots + stateless gateway.
**Previous drafts:** `archive/cloud-middle-layer-draft3.5.md`, `-draft3.4.md`, `-draft3.3.md`, `-draft3.2.md`, `-draft3.1.md`, `-draft3.md`, `-draft2.md`, `-draft1.md`

**Changes in draft 3.6** (Last.fm closed its API, 1–2 Dec 2026; `listenbrainz-migration.md`, parametrics v5.5):
- **Last.fm is no longer a source.** Since 1 Dec 2026 its API answers only for keys whose owner has Last.fm Pro, for reading and writing alike. Everything below that assumes the builder or the devices fetch Last.fm data (Catalogue Worker fetches, contributions of raw top tags, the commercial agreement) is **suspended**; those sections (§6–§8, §13.1) still describe the old design and are marked where they matter. A full revision of §7–§8 is open (`TODO.md`).
- **Inputs on the device:** listening history from **ListenBrainz** (open API, no key needed; it can import from Spotify) or from the user's own **data exports** (Spotify extended streaming history, Last.fm GDPR export). Last.fm may return as one **optional connector** through a central key that stays in the gateway (§4).
- **No community tags in the registry.** The tag set collected for research (29–30 Nov 2026) is **research-only**: used to fit and check parameters, never shipped, never used to seed the registry, not even as derived scores. The registry is built only from sources Moodwave may use: **Discogs** (CC0) as the album and artist layer, **crowd ratings** and users' corrections; MusicBrainz IDs from ListenBrainz's mapping link plays to Discogs masters. Where this draft still says "tags" in the registry (§6–§8), read it as suspended.
- **Contributions change:** devices can no longer fetch Last.fm tags, so there are no tag contributions. What users contribute instead are **crowd ratings** (`crowd-rating.md`: `rating_events`, aggregated into `crowd_scores` in the snapshot) and their personal track corrections.
- **Main artist per play** (parametrics v5.5): ListenBrainz plays carry full credits; the device maps them to one main artist before any registry lookup.

**Changes in draft 3.5** (energy lanes, 1 Dec 2026; parametrics §1.7):
- **Arousal per album and artist** (§6.1): two small tables carry the acoustic arousal the energy lanes need, so a fresh install gets lane-refined energy from the snapshot alone, without any per-song audio data.
- **Builder imports AcousticBrainz** (§7.1) and aggregates per album and artist; the device refines per song in the background (§7.3).
- Lane parameters live in the snapshot header next to the offsets.

**Changes in draft 3.4** (Discogs as the second source, 30 Nov 2026; parametrics v5.4):
- **Discogs is the registry's second source** (§6.1, §7.1): `discogs_album_scores` and `discogs_artist_scores`, built by the builder from the monthly **CC0** dumps. No API calls, no user contributions, no Last.fm agreement needed, shippable from day one.
- **Discogs match keys** (§5.6): loose and multi-part keys so a library album finds its Discogs master despite punctuation, edition notes or "Part 1/2".
- **Device chain per axis** (§7.3): Last.fm track → Last.fm album → Discogs album → Last.fm artist → Discogs artist (parametrics §2).
- **Offsets stay on the device** (§6.1): registry rows hold uncorrected scores; per-source offsets come from the snapshot header.

**Changes in draft 3.3** (after the tag reality check, 29 Nov 2026):
- **The registry stores entity scores, not track scores:** artist, album and (sparse) track tables. Last.fm has track-level tags for only ~5% of tracks (parametrics §2.1), so a per-track registry would mostly repeat album and artist scores. The device assembles each track's vector locally with the per-axis fallback and the dominant album (parametrics §2.2).
- `flags` byte re-defined for entity rows: covered-axes mask, `q_meta`, MusicBrainz-verified (§6.1).
- Catalogue Worker scoring order: artists → albums → only heavily played tracks (§7.2), matching the app's `TagSync`.
- Contributions are per entity (artist, album or track), including personal track corrections (§7.3, §8).

**Changes in draft 3.2** (after the stress tests in `eeek/`; triage in `eeek/triage.md`):
- `flags` byte repacked: **per-axis angle mask** (3 bits), fallback tier, `q_meta`, MusicBrainz-verified. Provenance moves to the builder only (§6.1).
- **Artist table inside the snapshot** (~250k artists, ~3 MB compressed) for instant local fallback (§6.2, §7.3).
- Contributions carry **raw top tags**; the builder recomputes V-E-T itself. **Popular tracks are promoted only by the builder's own fetch**; crowd consensus only for the long tail; quarantine has a hard size cap (§8).
- Catalogue Worker is **demand-driven until the Last.fm agreement** exists (§7.2).
- Contributions need an **explicit choice at onboarding** (opt-in; §9.2).
- Normalization keeps live / acoustic / remix variants in the key (§5.5).
- Device-built payloads can be forged by modified clients; the real injection boundary is model-side (§11).
- Bring-your-own-key stays available permanently (§4).

**Changes in draft 3.1:**
- Delta lookups are now a **static delta file** instead of a per-track API call (privacy).
- Snapshots are **gated, not public**: private object storage plus short-lived signed URLs for app installs. Open data stays a documented alternative (§13.3).
- **Hash-collision rejection** via master keys at promotion (§5.4); the "infeasible" claim for untargeted collisions is corrected.
- **Normalization spec** pinned and versioned, with test vectors (§5.5).
- **Snapshot diffs** instead of weekly full downloads; delta covers the last two snapshots (§6.4).
- Restored from draft 2: API key phases, MusicBrainz backbone and Catalogue Worker strategy, contribution trust tiers, GDPR consent, the anonymous prepaid ledger, prompt-injection hardening, licensing, open questions.
- Compressed sizes measured (§6.2).

---

## 1. What it is for

The Moodwave engine runs on the device: one user, one private SQLite file, fully offline-capable. The middle layer exists to solve three problems without compromising privacy or creating hosting debt:

1. **The shared V-E-T library (Mood Registry).** A new user shouldn't have to fetch Last.fm tags for 5,000 artists and thousands of albums. Every artist's and album's mood score (and a track's, where track-level data exists) is computed once and shared.
2. **Key management.** Handing out and rotating client API keys, so no key is hardcoded into app binaries.
3. **AI persona reviews.** Persona sheets live model-side; the middle layer relays ephemeral roast requests and stores nothing.

### The architectural shift: separate reads from writes

Earlier drafts hosted the whole 1.5M+ track registry in a live, always-on PostgreSQL instance, which barely fit a 100 MB free tier (measured: 96 MB).

**Draft 3 decouples the registry from the server:**
- The registry is compiled into a **static, versioned SQLite snapshot** (`registry-v*.sqlite.zst`, ~16 MB compressed for 1.5M tracks) and distributed through private object storage.
- Devices download it once and then patch it with small diffs. 90–95%+ of lookups happen **locally on the device**: microseconds, no network, nothing revealed.
- Newly promoted tracks between snapshots ship as a **small static delta file**. Every registry read is a download; the server never sees a lookup.
- The cloud part shrinks to a **nearly stateless gateway**: key handout, signed download URLs, an ephemeral AI-review relay, and a small staging buffer for contributions.

Personal listening history **never** lives on the server. (Review payloads pass through in memory only; §9.4.)

---

## 2. Sources

- `listenbrainz-migration.md`: the move off Last.fm (inputs, research-only tag set, feeds). `crowd-rating.md`: crowd-sourced V-E-T ratings (v1).
- `continuous-vet-parametrics.md` v5.5: normalized identities, per-axis coverage, source levels, Discogs scoring (§1.6), per-source offsets (§1.4a), the per-axis fallback chain (§2), offline engine.
- Discogs monthly data dumps (CC0): masters (albums with genres and styles) and artists (names, variations, aliases).
- `moodwave-ai-personas.md` v3.1: highlight-reel payloads (~5–10 KB), ID-addressed character sheets, tone setting.
- `TODO.md` §1: location periods for local time of day.
- `product-spec.md` §5: backend and tier assumptions.
- `reference/lastfm-api.md` §4: Last.fm terms.
- Design sessions 13–29 Nov 2026: MusicBrainz backbone, crowd-sourced scoring, privacy model, hash selection, static distribution.

---

## 3. Architecture

```
 ┌── Private object storage (Cloudflare R2) ────────────────────────────────────────┐
 │  registry-v1.4.sqlite.zst        (~16 MB, full snapshot)                        │
 │  registry-v1.3-to-v1.4.patch.zst (small diff)                                   │
 │  delta-v1.4.sqlite.zst           (promotions since v1.3, refreshed daily)       │
 └──────────────▲───────────────────────────────────────────┬───────────────────────┘
                │ publish (builder)                         │ download via signed URL
 ┌── Builder (GitHub Actions or small VM) ──┐               ▼
 │  Master dataset (full keys, MBIDs,       │   ┌── Device (app) ────────────────────────────┐
 │  provenance), MusicBrainz import,        │   │  Private user SQLite: scrobbles, snapshots, │
 │  Catalogue Worker, snapshot + diff +     │   │  saved reviews, location periods            │
 │  delta compilation                       │   │  Registry snapshot + delta (read-only)      │
 └──────────────▲───────────────────────────┘   │  Lookup: snapshot → delta → own Last.fm     │
                │ promoted contributions         │  fetch → local scoring → contribution        │
 ┌── Gateway (stateless + staging) ─────────┐   └───────┬───────────────────────┬─────────────┘
 │  GET  /v1/key        client key          │◀──────────┘                       │
 │  GET  /v1/registry   signed URLs         │                                   │ own key or
 │  POST /v1/contributions (quarantine)     │                                   │ handed-out key
 │  POST /v1/reviews    ephemeral AI relay  │                                   ▼
 │  Staging DB: quarantine (< 10 MB)        │                         ┌── Last.fm API ──┐
 └──────────────────────────────────────────┘                         └─────────────────┘
```

| Actor | Talks to Last.fm for | Key |
|---|---|---|
| **Device** | its own scrobbles; tags for tracks missing from snapshot and delta | open phase: user's own key; hosted phase: client key from the gateway |
| **Catalogue Worker** (in the builder) | charts and playcounts for ranking; tags for tracks nobody has contributed yet | server-only worker key, never leaves the builder |
| **Gateway** | nothing | holds the shared secret and signing keys, never sent to devices |

---

## 4. API keys

**Revised in draft 3.6.** The core needs no API key at all: ListenBrainz serves public listens without one (a user token only raises the rate limit), Discogs and MusicBrainz come as CC0 dumps.

### 4.1 Last.fm as an optional connector (open)
- Since 1 Dec 2026 a Last.fm key works only while its **owner** has Last.fm Pro; new keys can't be created without it. Bring-your-own-key therefore means "bring your own Pro subscription" and is no longer a sensible default.
- If Last.fm comes back, it is through **one central key** owned by the project (with Pro), never shipped in the app. Option A: the gateway **proxies** Last.fm calls (`device → gateway → Last.fm`), so the key never leaves the server; cost: the gateway sees which Last.fm user's history is fetched, which must be covered in the privacy model (§9). Option B: short-lived signed request URLs; Last.fm's request signing (`api_sig`) needs the shared secret, so it can't be delegated without exposing the secret, and Option B only works for unsigned read calls.
- Before any of this: verify that a Pro key behaves like an ordinary app key for many users, and Last.fm's terms for that use (§13.1).
- The earlier client-key handout and the worker/client key split (draft 3.5 §4.2) are suspended with it.

### 4.2 ListenBrainz
- No key for reading public listens. Users who keep their listens private can store their own token on the device (Settings), never sent to the middle layer.
- Rate limits per IP: the device paces itself (`X-RateLimit-*` headers). The middle layer does not need ListenBrainz at all.

---

## 5. Track identity and hashing

Every track is identified by its normalized key:
```
track_key = norm(artist) + ":::" + norm(track)
```
Snapshots and deltas use an 8-byte (64-bit) hash `h` of that key.

### 5.1 Why xxHash is rejected
xxHash (xxh64, xxh3) is built for hashtable speed and provides **no second-preimage resistance**. Anyone can submit contributions, so an attacker could cheaply craft a string `fake_artist:::fake_title` whose xxHash collides with a popular track (e.g. *Bohemian Rhapsody*) and aim poisoned V-E-T coordinates at it.

### 5.2 Why SipHash with a server secret fails
SipHash resists collision attacks only while its key stays secret. If the server keeps the key, devices can't compute `h` offline. If the key ships in the app, it's public (open source), and the guarantee is gone.

### 5.3 The standard: truncated cryptographic hash
Moodwave uses the **first 8 bytes (64 bits) of SHA-256** (BLAKE3 is an acceptable alternative):
$$h = \text{truncate}_{64}(\text{SHA-256}(\text{UTF-8}(\text{track\_key})))$$

1. **Targeting one specific track:** finding a string that collides with one chosen track needs $\approx 2^{64} \approx 1.8 \times 10^{19}$ SHA-256 evaluations. Infeasible.
2. **Hitting *any* registry track is not infeasible:** with $N = 1.5 \times 10^6$ targets, the work drops to $2^{64}/N \approx 1.2 \times 10^{13}$ evaluations, which is minutes on a gaming GPU. Hitting any of the top 1,000 tracks takes $\approx 1.8 \times 10^{16}$, roughly two weeks of GPU time. The hash alone is therefore **not** the defence; §5.4 is.
3. **Accidental collisions** are negligible. By the birthday bound, for $N = 1.5 \times 10^6$:
   $$P(\text{collision}) \approx \frac{N^2}{2 \times 2^{64}} = \frac{(1.5 \times 10^6)^2}{3.69 \times 10^{19}} \approx 6.1 \times 10^{-8}$$
   Even at $N = 10^7$ tracks, $P \approx 2.7 \times 10^{-6}$.
4. **Zero app footprint:** SHA-256 is built into every platform (`CryptoKit`/`CommonCrypto`, Java `MessageDigest`, .NET `SHA256`, browser `crypto.subtle`).

### 5.4 Collision rejection at promotion (the real defence)
The **master dataset** in the builder keeps the full `track_key` (and MBID where known) for every `h` it has ever published. Contributions always carry the full `track_key`, never just a hash.

At promotion:
- If `h` is new, store `h → track_key` with the promoted score.
- If `h` already exists **and the stored `track_key` differs** from the contributed one, the contribution is a collision (accidental or crafted): **reject it**, log it, and never let it touch the existing entry.

That closes collision attacks entirely, independent of hash strength. The snapshot on the device still contains only `h`; the keys stay in the builder.

### 5.5 Normalization spec (must be bit-identical everywhere)
If two platforms normalize "Beyoncé", "Sigur Rós", full-width characters or "feat." slightly differently, they compute different hashes and silently miss each other's scores. Normalization is therefore a **versioned spec with test vectors**, shipped in `Moodwave.Core` and stored in every snapshot header (`norm_version`).

Rules for `norm_version = 1` (implemented in `Tools/Normalizer.cs`; the vectors in `data/normalization/norm_v1_vectors.json` are the authority):
1. Unicode **NFKC**.
2. **Remove invisible format characters** entirely: zero-width space, zero-width (non-)joiner, word joiner, BOM, soft hyphen (U+200B, U+200C, U+200D, U+2060, U+FEFF, U+00AD).
3. **Lowercase per character, context-free** (invariant culture), with U+0130 `İ` mapped to plain `i` first. No final-sigma rule (`ΟΔΟΣ` → `οδοσ`), no expansions (`ß` stays `ß`). This is deliberately *not* full case folding: Python's `str.lower()`, for example, applies context rules and must not be used in ports.
4. Unify punctuation variants: curly quotes, backtick and acute to `'`, curly and angle double quotes to `"`, all hyphens and dashes (U+2010 hyphen and U+2011 non-breaking hyphen, as used by MusicBrainz, plus figure, en and em dash, horizontal bar, minus, small and full-width hyphen-minus) to `-`.
5. Trim; collapse all whitespace runs (including non-breaking spaces) to one ASCII space.
4. **Alias key** for packaging noise only: a second key strips remaster / reissue / deluxe / anniversary markers, bare years, "bonus track", and featured-artist credits ("feat.", "ft.", "featuring", in the title *and* the artist field). Lookups try the primary key first, then the alias key.
5. **Never strip structural variants:** "live", "acoustic", "unplugged", "remix", "edit", "demo", "instrumental", "orchestral" stay in both keys. They are different recordings with different V-E-T (a live or acoustic version often differs sharply in energy and texture).
6. No transliteration and no accent stripping in v1 ("Sigur Rós" ≠ "Sigur Ros"); the alias table in the master dataset maps known variants. NFKC (not NFKD) is deliberate: it keeps accented characters as single code points.

`data/normalization/norm_v1_vectors.json` (37 vectors: accents, NFKC, punctuation, whitespace and invisible characters, packaging aliases, structural variants, featured artists, Cyrillic, Japanese, German, Greek final sigma, Turkish dotted I, capital ß, decomposed accents, emoji) runs as a unit test on every platform build (`tests/Moodwave.Tests`). A change to any rule bumps `norm_version` and requires a full snapshot rebuild.

### 5.6 Discogs match keys
Discogs titles are spelled independently of Last.fm ("Mercedes-Dance" vs "Mercedes Dance", "Coco" vs "Coco Part 1", "- EP", "(International Version)"). Exact Norm v1 keys matched only 57 % of album plays in one library; the keys below raise that to 71 %. They are **match keys only**, never identities: the entity key and hash stay Norm v1 (§5.5).

The builder stores each Discogs album row under its Norm v1 key and, if different, under its **loose key**; the device tries, in order:
1. Norm v1 key `norm(artist):::norm(title)`
2. Norm v1 alias key (packaging noise stripped, §5.5 rule 4)
3. **Loose key** `norm(artist):::~loose(title)`: all bracketed and " - …" tails removed, "pt." / "part" / "teil" unified to "part", number words one…five and roman i…iv to digits, then every non-alphanumeric character removed.
4. **Part key** `norm(artist):::^part(title)`: like loose, but a trailing "part N" / "vol N" is dropped, so a multi-part release finds its parent master.

Rules 3 and 4 also send live, re-release and remaster editions without their own master to the original album, which is the intended parent-album fallback. Artist parts: a combined artist ("Yusuf / Cat Stevens", "A & B", "A feat. B") is also tried part by part. The loose and part rules get their own test vectors next to `norm_v1_vectors.json` before shipping.

---

## 6. Static distribution

### 6.1 Record layout
The snapshot holds **one table per entity level** (artist, album, track), all with the same **12-byte** row:
- `h` (8 bytes): truncated SHA-256 (§5.3) of the entity key: `norm(artist)`, `norm(artist):::norm(album)` or `norm(artist):::norm(track)`
- `v`, `e`, `t` (3 bytes): quantized signed bytes, −127…+127, **before** the zero-point offset (parametrics Eq. 3d is applied on the device)
- `flags` (1 byte), exactly 8 bits:
  - **3 bits: covered-axes mask** `c_V, c_E, c_T`: which axes this entity has tag evidence for (parametrics Eq. 3b). The device needs it for the per-axis fallback: an album may cover valence and energy but not texture, which then comes from the artist.
  - **2 bits: `q_meta` bucket** (0, 0.25, 0.5, ≥ 0.75).
  - **1 bit: MusicBrainz-verified** (the artist, release group or recording exists in MusicBrainz; used for the prompt-injection trust tier, §11).
  - 2 bits spare.

**Discogs tables** (`discogs_album_scores`, `discogs_artist_scores`) use the same 12-byte row. Differences:
- `h`: the Discogs album row is stored under its Norm v1 key and, where different, its loose key (§5.6); the artist row under the normalized Discogs artist name and its name variations (Discogs disambiguation suffixes like "(2)" removed). Where several Discogs artists share a name, the one with the most masters wins and the **ambiguous bit** is set.
- `v`, `e`, `t`: the **uncorrected** Discogs score `(W⁺ − W⁻)/(W⁺ + W⁻ + β_D)` (parametrics Eq. 3g without `q` and `δ`); for artists, the mean of their album scores (Eq. 3h).
- `flags`: 3 bits covered-axes mask; 1 bit `q_D` (1 = at least one style, 0 = genre only → 0.5); 1 bit MusicBrainz-verified; 1 bit ambiguous (artist rows only); 2 bits spare.

**Arousal tables** (`album_arousal`, `artist_arousal`): 9-byte rows, `h` (same key as the score tables) + `a` (1 byte, signed, arousal × 127). Arousal is AcousticBrainz's `(party + aggressive)/2 − relaxed`, averaged over the album's or artist's recordings that have audio data (parametrics Eq. 3i). Only entities with data get a row. The energy lanes use the most specific level available: the track's own value (device, background), else its dominant album's, else its artist's. In one library the album level supplied about a quarter of the rap lane's plays and the artist level another fifth.

The device computes `q_D · (s − δ_D)` with the offsets from the snapshot header, then runs the chain, then the energy lanes. Offsets for both sources (`δ` per source and axis, parametrics §1.4a) live in the header, so recalibrating never requires republishing rows.

The **track table is sparse**: it only holds tracks with real track-level evidence (Last.fm track tags, which exist for ~5% of tracks; later possibly AcousticBrainz or consensus corrections). Everything else is assembled on the device: for each axis, track → album (the track's dominant album) → artist, as in parametrics §2. The source level and the scoring signature (parametrics §4) follow from which table supplied each axis, so they don't need to be stored.

Provenance (`fetched` / `consensus`) is not needed on the device and lives only in the builder's master dataset. The lexicon version, engine version and `norm_version` live once in the snapshot header, not per row. Devices dequantize before applying thresholds (parametrics §1.5).

### 6.2 Footprint

Measured 29 Nov 2026 with 1.5M synthetic 12-byte rows (SHA-256 keys, clustered V-E-T values): **~31 MB raw, ~16.5 MB with zstd -19** as SQLite `WITHOUT ROWID`; ~18 MB raw / ~15 MB zstd as packed buckets; PostgreSQL 16 needed 96 MB (rejected). The 8 random hash bytes per row barely compress, so size scales with the row count. Estimated per table:

| Table | Rows (estimate) | Raw | zstd |
|---|---:|---:|---:|
| Artists | ~250k | ~5 MB | ~3 MB |
| Albums | ~1M (the albums carrying most listening) | ~21 MB | ~11 MB |
| Tracks (sparse) | ~75k–150k | ~2–3 MB | ~1–2 MB |
| Discogs albums | to be measured: masters of all artists in the artist table, each under up to two keys | | |
| Discogs artists | ~ the artist table, plus name variations | | |
| **Snapshot (Last.fm tables)** | | **~30 MB** | **~15–16 MB** |

The Discogs tables add to this; their size is measured before the first snapshot. One library's filter kept ~316k masters for ~5.6k listened artist names (all masters of those artists, singles included), so a full-catalogue Discogs table is in the low millions of rows. If that is too large, ship masters of artists in the artist table first and the rest by demand.

```sql
-- one table per level, identical layout; h = truncate64(SHA-256(entity key))
CREATE TABLE artist_scores (h INTEGER PRIMARY KEY, v INTEGER NOT NULL, e INTEGER NOT NULL,
                            t INTEGER NOT NULL, flags INTEGER NOT NULL) WITHOUT ROWID;
CREATE TABLE album_scores  (h INTEGER PRIMARY KEY, v INTEGER NOT NULL, e INTEGER NOT NULL,
                            t INTEGER NOT NULL, flags INTEGER NOT NULL) WITHOUT ROWID;
CREATE TABLE track_scores  (h INTEGER PRIMARY KEY, v INTEGER NOT NULL, e INTEGER NOT NULL,
                            t INTEGER NOT NULL, flags INTEGER NOT NULL) WITHOUT ROWID;
-- second source, built from the Discogs CC0 dumps; same layout
CREATE TABLE discogs_album_scores  (h INTEGER PRIMARY KEY, v INTEGER NOT NULL, e INTEGER NOT NULL,
                                    t INTEGER NOT NULL, flags INTEGER NOT NULL) WITHOUT ROWID;
CREATE TABLE discogs_artist_scores (h INTEGER PRIMARY KEY, v INTEGER NOT NULL, e INTEGER NOT NULL,
                                    t INTEGER NOT NULL, flags INTEGER NOT NULL) WITHOUT ROWID;

-- energy-lane input (parametrics Eq. 3i); a = round(127 * arousal)
CREATE TABLE album_arousal  (h INTEGER PRIMARY KEY, a INTEGER NOT NULL) WITHOUT ROWID;
CREATE TABLE artist_arousal (h INTEGER PRIMARY KEY, a INTEGER NOT NULL) WITHOUT ROWID;

CREATE TABLE meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);
-- snapshot_version, norm_version, lexicon_version, discogs_lexicon_version, discogs_dump (e.g. 20261101),
-- engine_version, built_at, row counts per table, offsets per source and axis (JSON), beta_discogs,
-- energy_lanes (JSON rows of data/lexicon/energy_lanes_v1.csv)
```

### 6.3 Gated, not public
- Snapshots, diffs and deltas live in **private object storage** (Cloudflare R2: no egress fees).
- `GET /v1/registry?have=v1.3` returns **short-lived signed URLs** (e.g. 15 minutes) for exactly the files the device needs: a diff if it has the previous snapshot, the full snapshot otherwise, plus the current delta.
- Signed URLs are issued only to attested app installs (hosted phase) or open-phase clients with a valid build token, rate-limited per install.
- This is **gating, not secrecy**: anything an app can download, a determined user can extract from their own device. It does stop bulk scraping, keeps the files off public listings, and makes "distributed only inside the app" a true statement for the Last.fm agreement (§13.1).
- A private GitHub repo is **not** an alternative: every device would share one embedded token (extractable, revocable by GitHub, and capped at ~5,000 API requests per hour for all users combined).

### 6.4 Updates: diffs and the delta file
- **Snapshots** are rebuilt weekly (or when 50,000 promotions have accumulated).
- **Diffs:** each new snapshot also ships as a binary patch from the previous one (`zstd --patch-from`). A weekly diff should be a small fraction of the full ~16 MB; devices more than one version behind download the full snapshot.
- **Delta file:** promotions since the snapshot *before* the current one, rebuilt daily as a small SQLite file with the same three tables and row format. Because it spans **two** snapshot versions, a device that hasn't applied the newest snapshot yet still sees every promotion.
- Devices refresh over Wi-Fi by default; mobile data on request.
- **Lexicon or engine major versions** re-score every row, so their diff is nearly a full snapshot. They're batched into rare major releases (parametrics §9.1) and shipped as a full download.

---

## 7. Registry strategy and flows

### 7.1 Day 0: the MusicBrainz backbone (builder)
- Import the **CC0 core data** from the MusicBrainz dumps into the builder: artists, release groups, releases, recordings, ISRCs, MBIDs. One import, no API calls; follow updates via replication (§13.2).
- Map Last.fm names onto MusicBrainz artists, release groups and recordings via `mbid` where present, otherwise via the entity keys and the alias table.
- An entity that resolves to MusicBrainz counts as **verified** (prompt-injection trust tier, §11). The backbone stays in the builder; only scores ship to devices.
- **Discogs (second source).** Import the monthly **masters** and **artists** dumps (CC0). Score every master with the Discogs lexicon (`data/lexicon/discogs_v1.csv` + the main lexicon) and parametrics Eq. 3e–3h, aggregate artist scores, write both Discogs tables under the match keys of §5.6. Refresh monthly with the next dump; re-score everything on a lexicon change (one offline pass, no API). **AcousticBrainz (lane input).** Import the AcousticBrainz high-level data dumps (frozen since 2022; check the current license and download terms before relying on them), join recordings to albums and artists through the MusicBrainz backbone, and write `album_arousal` / `artist_arousal`. The lanes' typical arousal (`a_lane`) is fitted here, on the whole catalogue, not on one listener. Because Discogs data is CC0, these tables are the registry's **day-one album layer**: available before any Last.fm agreement and without crowd input. Users never contribute Discogs scores; the builder is their only author.

### 7.2 Catalogue Worker (builder)
**Ranking.** MusicBrainz has no play counts. Priority comes from:
- **Moodwave demand:** how often a track arrived as a contribution or miss (counted anonymously). Highest weight.
- **Last.fm popularity in bulk:** `chart.getTopArtists` / `chart.getTopTracks`, and `artist.getTopTracks` (one call ranks an artist's catalogue). `track.getInfo` only for single gaps.
- Optional: ListenBrainz popularity statistics.

**Scoring order** (the same order as the app's `Tools/TagSync.cs`):
- **Pass 1, artists:** `artist.getTopTags` for the top ~100k artists. One call gives every track of that artist a usable fallback.
- **Pass 2, albums:** `album.getTopTags` for the albums carrying most listening. Album tags are the real middle layer.
- **Pass 3, heavily played tracks only:** `track.getTopTags` yields tags for only ~5% of tracks, so it's reserved for the most-played tracks, where a precise score matters most.
- **Long tail:** never crawled proactively; covered by contributions and real demand.

**Refresh.** Pull charts weekly and score only new entries. Re-score established tracks rarely (yearly) or on lexicon updates; re-check very new releases after 1–2 months, when their tags have filled in.

**Throughput.** At ~2 requests/second: ~170k calls/day. Top 100k artists in under a day, top 1M tracks in about a week.

**Before the Last.fm agreement: demand-driven only.** Until Last.fm has agreed in writing (§13.1), the worker fetches only tracks and artists that users actually missed or contributed, at a low rate (well under 1 request/second), and no proactive chart crawl runs. The registry then grows bottom-up from real listening, seeded by artist-level scores for artists users actually have. The proactive top-100k-artists / top-1M-tracks passes start only after the agreement.

### 7.3 Device lookup and contribution
1. Sync scrobbles from Last.fm (own key or handed-out key).
2. Deduplicate into unique artists, albums and tracks; for each track determine its **dominant album** (parametrics §2.2); compute the entity keys and hashes (§5.3, §5.5).
3. Look up every entity in the local **snapshot**, then in the local **delta** (primary key first, then alias key): artists in `artist_scores`, albums in `album_scores`, tracks in `track_scores`. Look up the dominant album and the artist in the Discogs tables with the match keys of §5.6.
4. Apply the offsets per source (snapshot header), then assemble each track's vector **per axis** with the chain, then apply the energy lanes with album or artist arousal from the snapshot. **Fill coarse to fine, resolve fine to coarse:** draw from artist values first so the first screen appears at once, then let album values and later per-song values replace them as they arrive: Last.fm track → Last.fm album → Discogs album → Last.fm artist → Discogs artist (parametrics §2). An album whose Last.fm tags carry no mood (*rap, hip-hop*) takes its valence from Discogs and keeps energy and texture from Last.fm. Even niche libraries get a full first picture from the artist and Discogs tables alone, without any network call.
5. In the background, refine per song where it pays off: track-level arousal for lane tracks (AcousticBrainz by MusicBrainz recording ID) replaces the album/artist value. Also fetch tags from Last.fm for entities missing from the snapshot (a Discogs hit doesn't make the Last.fm album fetch redundant: Last.fm tags carry the mood that Discogs styles mostly lack), in the app's order: artists → albums → heavily played tracks (`Tools/TagSync.cs`); score them locally with `Moodwave.Core` and store them in the private local database.
6. If the user has opted in (§9.2), contribute the new **entity** scores to `POST /v1/contributions`: `{level, key, mbid?, top_tags: [[tag, weight], …], v, e, t, q_meta, lexicon_version, engine_version, norm_version, client_version}`, in anonymous batches (§9.1). `top_tags` holds at most the 20 strongest tags. Personal track corrections (parametrics §2.3) are contributed as track-level entries with `top_tags` empty and a `correction` flag; they follow the same consensus rules.

Hit rates for niche libraries can be far below the mainstream 90–95% (regional music, small labels, classical movements). The artist table is what keeps the first sync fast for them.

No per-track lookup ever reaches the server.

---

## 8. Contribution trust

The app is open source, so anyone can push anything to `/v1/contributions`. Every contribution is untrusted.

### 8.1 Quarantine and promotion
- Contributions land in the gateway's **quarantine** table and are forwarded to the builder in batches. The quarantine has a **hard cap** (e.g. 5 MB, oldest unprocessed rows evicted first), so flooding it can't exhaust the free-tier database.
- **Collision check first** (§5.4): a contribution whose entity key differs from the master key for its `h` (at the same level) is rejected.
- **Recompute, don't trust:** the builder recomputes V-E-T from the contributed `top_tags` with the current lexicon and discards the contributed coordinates if they don't match. An attacker can no longer inject arbitrary coordinates, only plausible-looking tag sets.
- **Personal track corrections** (parametrics §2.3) carry no tags, so they can't be recomputed. They only count through consensus: a track-level correction is promoted when enough independent listeners correct the same track in the same direction (higher threshold than tag-based contributions; to be set in testing).
- **Popular entities are never promoted by the crowd.** Any artist, album or track on the charts, or requested by many installs, is promoted only from the builder's own Last.fm fetch (provenance `fetched`); contributions for it just raise its fetch priority. (Corrections of popular tracks are the exception: Last.fm has no track tags to fetch for them, so consensus is the only source.) Sybil attacks (three fake contributions from three proxies) can therefore only touch the long tail, where the damage is small.
- A **long-tail** score is promoted to the next delta when:
  - enough independent contributions agree within tolerance (initially angular distance < 15°, weights per trust tier below), or
  - it matches a Catalogue Worker fetch.
- **Provenance** is stored on every master entry (`fetched` / `consensus`, plus client and engine versions), so a buggy client release can be thrown out wholesale.

### 8.2 Trust tiers
Client-side hashes or self-reported versions prove nothing: a modified client can report anything. Real verification only exists where a third party vouches for the app:

| Source | Verification | Weight in consensus |
|---|---|---|
| Catalogue Worker | runs in the builder | authoritative |
| Store app (hosted phase) | Apple App Attest / Google Play Integrity | high: 1–2 agreeing contributions suffice |
| Open-source / unattested build | none possible | low: needs more independent agreement (e.g. k = 3) or a worker spot check |

Self-reported `client_version` is kept as a **label** for rolling back bad releases, not as proof.

### 8.3 Spot checks
The worker re-fetches a random sample of `consensus` entries; the disagreement rate is monitored per client version. Rising disagreement pauses consensus promotion for that version.

---

## 9. Privacy model: music, not listeners

### 9.1 Registry traffic
- **Lookups never leave the device.** Snapshot, diff and delta are downloads; the server learns only that an install fetched a file.
- **Contributions carry no user ID, no device ID and no session token.** Each batch has a random, never-reused `batch_id`.
- Batches are **small (100–200 tracks), shuffled and spread over time**, so no request contains a whole library (a 20,000-track list is identifying even without an ID).
- IP addresses are used in memory at the edge for rate limiting only and are never logged with contribution contents.

### 9.2 Consent (EU)
Even anonymous contributions read data from the user's device and send it out. Under the German TDDDG §25 (and the ePrivacy rules behind it) that can require consent unless it's strictly necessary for the service the user asked for, and contributing to a shared library isn't. So contributions are **opt-in, via an explicit choice at onboarding**:

> *Help build the free community mood library? Moodwave shares anonymous track scores, never your listening history. [Yes, contribute] [No thanks]*

Nothing is pre-selected, the choice can be changed in settings, and the app works fully either way. If the traffic is anonymous as described above, it is also not personal data under the GDPR. Have the design checked once before launch (data-protection lawyer or DPO service).

### 9.3 Paid tier without identity
The 2¢ AI ledger (`product-spec.md` §4) runs on an **anonymous prepaid token** bought via app store or Stripe and stored on the device. The gateway checks and debits the token balance; it never learns who holds it. Refunds and lost tokens are an open question (§16).

### 9.4 AI reviews (ephemeral)
- The device sends a highlight or digest payload (`moodwave-ai-personas.md` §5) with no user ID.
- The gateway attaches a random request UUID, relays to the LLM, returns the review, and **immediately discards** payload, prompt, response and UUID. No server-side review cache; the device stores the review.
- Use the LLM provider's zero-data-retention / no-training option where available, and name the provider in the privacy notice.

---

## 10. AI persona review engine

- Character sheets live **model-side** as cached system prompts or skills (`persona-A` … `persona-E`). Requests carry only `{persona, sheet_version, mode, lang, length, tone}` plus the fenced `<listening_data>`.
- Payloads are device-built highlight reels or digests (~3–10 KB), never raw scrobble dumps.
- **Versioning:** `persona-B@3.1`; voice changes are config changes, A/B tests possible.
- **Cost:** sheets cached provider-side, so each review pays for a few KB of data.
- **Output check:** before returning, scan for (a) a blocklist of internal anchor names, works and catchphrases, (b) a few signature phrases per sheet (leaked sheet text). On a match, regenerate once; if it still matches, return an error.

---

## 11. Prompt-injection hardening (later, not urgent)

Track, artist and album names are user-controlled (anyone can scrobble arbitrary metadata) and reach the model inside highlight payloads. No single filter solves this. Layers:

1. **Fence and instruct:** data inside `<listening_data>`; the Shared Rules say it is never instructions.
2. **MusicBrainz trust tier:** names are passed as text only if they resolve to a MusicBrainz recording (community-edited with voting, so they can't be created by scrobbling). Everything else goes in as `[unverified track]` with play count and scores. The device knows this from the `verified` bit in the snapshot flags (§6.1).
   **Limit:** payloads are built on the device, so a modified client can skip the masking or forge `known` / `verified` flags. This layer protects honest users from booby-trapped scrobbles; it is **not** a security boundary against someone attacking the sheets with their own client. That boundary is layers 1, 4 and 5.
3. **Length caps:** truncate names (e.g. 120 characters) during normalization.
4. **Output check:** §10's leak scan.
5. **Small blast radius:** sheets hold only voice and taste; a prompt holds only the requester's own data.

---

## 12. Builder and gateway data

**Builder (master dataset, not size-constrained):** full `track_key`, alias keys, MBIDs, scores per lexicon/engine version, provenance, collision log, MusicBrainz backbone. Runs on GitHub Actions (scheduled jobs) or a small VM; the MusicBrainz import needs a few hundred GB of disk during import, which favours the VM.

**Gateway staging (< 10 MB):**
```sql
CREATE TABLE contribution_quarantine (
  id             BIGSERIAL PRIMARY KEY,
  track_hash     BIGINT  NOT NULL,          -- 64-bit truncated SHA-256
  track_key      TEXT    NOT NULL,          -- required for collision rejection (§5.4)
  mbid           UUID,
  v SMALLINT NOT NULL, e SMALLINT NOT NULL, t SMALLINT NOT NULL,
  q_meta         SMALLINT NOT NULL,
  top_tags       JSONB   NOT NULL,          -- up to 20 [tag, weight] pairs, for recomputation
  source_level   SMALLINT NOT NULL,
  lexicon_version INT NOT NULL, engine_version INT NOT NULL, norm_version INT NOT NULL,
  client_version TEXT,
  trust_tier     SMALLINT NOT NULL,         -- attested / unattested (§8.2)
  batch_id       UUID    NOT NULL,          -- random per batch, never per user
  received_at    TIMESTAMPTZ DEFAULT NOW()
);
```
Quarantine rows are forwarded to the builder and deleted after processing; the table has a hard size cap (§8.1). No per-device state exists on the gateway.

---

## 13. Constraints and licensing

Not legal advice; see `reference/lastfm-api.md` §4 for the source terms.

### 13.1 Last.fm
**Suspended (draft 3.6):** Last.fm is not a source while its API needs Pro (§4.1). The points below apply only if it returns as an optional connector through a central key; the commercial agreement would then also have to cover that key's use for many users.

- **No key pooling.** The worker/client split (§4.2) is role separation and should be explained that way.
- **Commercial agreement** before the paid tier. Topics: client calls with the app key; the Catalogue Worker's chart pulls and proactive scoring; a registry of derived scores **distributed to app installs as a snapshot**; contributions; volumes; attribution in the UI.
- **100 MB storage cap:** snapshots contain only derived values (quantized V-E-T, flags), no raw Last.fm data. Whether derived scores count, and whether in-app distribution is acceptable, belongs in the agreement.
- **Tags in the builder:** contributed `top_tags` are raw Last.fm data. Keeping them lets the builder re-score after lexicon changes without refetching, but at 1.5M tracks it far exceeds 100 MB. Until the agreement allows it: use tags for recomputation, then discard them (keep only derived scores); refetch on lexicon changes.
- **Proactive crawling** waits for the agreement (§7.2).
- **Cache headers and refresh:** respect them; refresh policy as in §7.2.

### 13.2 MusicBrainz
- Core data (identity) is **CC0**: free to store and use commercially.
- Tags, ratings and other supplementary data are **CC BY-NC-SA**: not used. If wanted later (e.g. genre sanity check), ask MetaBrainz first.
- Commercial users are expected to pay for the live replication feed; check current terms with MetaBrainz.

### 13.3 Discogs
- The monthly data dumps are **CC0**: storing, scoring and shipping derived scores is free, including commercially. Attribution isn't required; a credit line ("album styles from Discogs") is still good form.
- Only the dumps are used, never the Discogs API (its terms differ and it isn't needed).
- Derived scores only ship; raw genres and styles stay in the builder (they could ship too, since they're CC0, if a feature needs them).

### 13.4 The registry itself: gated or open
Two coherent options; pick one consciously:
- **Gated (default in this draft):** snapshots only via signed URLs to app installs (§6.3). Keeps the library as a product asset; the cleaner story for Last.fm.
- **Open data:** publish the registry under an open data license (e.g. ODbL) and monetize the features (reviews, depth, posters). Contributors get something back, licensing questions get simpler, but competitors get the library too, and Last.fm has to agree to public redistribution of derived scores.

### 13.5 Contributors
One line in the app and the repo: computed track scores (never listening history) are contributed to the shared library under the license chosen in §13.4.

---

## 14. Hosting (true free tier)

| Component | Technology | Cost |
|---|---|---|
| Snapshot, diffs, delta | Cloudflare R2 (private bucket, signed URLs) | free tier covers ~10 GB storage; no egress fees |
| Gateway API | Cloudflare Workers (or Fly.io / small VM) | free tier covers ~100k requests/day |
| Staging DB | Cloudflare D1, Turso or Supabase | < 10 MB active data |
| Builder + Catalogue Worker | small VM (MusicBrainz import) or GitHub Actions for the light jobs | a few euros/month for the VM |

Free-tier limits change; check them before relying on them.

---

## 15. Roadmap

1. **Local-first core:** `Moodwave.Core` with normalization spec v1 + test vectors, truncated SHA-256, scoring, vector math.
2. **Builder v0:** MusicBrainz import, demand-driven Catalogue Worker (proactive passes only after the Last.fm agreement), master dataset with keys and provenance, artist table.
3. **Snapshot pipeline:** compile the 12-byte `WITHOUT ROWID` snapshot, zstd, diffs, delta; upload to R2.
4. **App integration:** download via signed URLs, apply diffs, local lookup (snapshot → delta → own fetch).
5. **Open release (BYO key):** contributions with quarantine, collision check and consensus; anonymous batching; explicit opt-in at onboarding.
6. **Measure:** hit rates for light/typical/power listeners, consensus and spot-check disagreement rates, diff sizes.
7. **AI reviews:** model-side sheets, ephemeral `/v1/reviews`, output check, tone setting.
8. **Hosted phase:** attestation, key handout, prepaid-token ledger; Last.fm agreement, MetaBrainz terms and the gated-vs-open decision settled before launch.

---

## 16. Open questions

- Consensus parameters per trust tier (k, tolerance) and how fast a new track should become usable.
- Lexicon updates: rebuild the whole snapshot from stored tags in the builder, ship as a new major version, and let devices re-download?
- Prepaid token: app-store receipts vs. Stripe vouchers; refunds and lost tokens without identity.
- Gated vs. open registry (§13.4).
- Normalization v1 details: which suffixes go into the alias key, and how feat./featuring/ft. are handled.
