# Moodwave Cloud Middle Layer

**Version:** draft 3.7, 4 Dec 2026
**Status:** concept. Architecture: static registry snapshots + stateless gateway.
**Previous drafts:** `archive/cloud-middle-layer-draft3.6.md`, `-draft3.5.md`, `-draft3.4.md`, `-draft3.3.md`, `-draft3.2.md`, `-draft3.1.md`, `-draft3.md`, `-draft2.md`, `-draft1.md`

**Changes in draft 3.7** (the registry ships results, not the recipe, 4 Dec 2026; parametrics v5.5 §1.6/§1.7a, `crowd-rating.md`):
- **The snapshot is a lookup table of finished scores** (§6.1): one V-E-T per album and per artist, with offsets, energy lanes and exceptions already applied by the builder. The recipe (lexicon, Discogs values, lanes, offsets, fitted parameters) never leaves the builder; Discogs and arousal tables and the offsets/lanes in the header are gone. The device's chain is album → artist → none, plus the user's own corrections.
- **Sources of the scores:** Discogs (CC0) through the private recipe, the crowd ratings (`crowd-rating.md`) teaching that recipe, and the **exceptions table** (`album_overrides`), always pinned into the snapshot (§7.1). No community tags anywhere.
- **Coverage:** all Discogs masters if the size allows (~2 M albums, est. 20–30 MB compressed), else the most-played albums; exceptions never drop out (§6.2).
- **No Catalogue Worker** (§7.2): nothing is fetched from a tag service. What grows the registry: new Discogs dumps, crowd ratings, album suggestions and anonymous misses.
- **Contributions are ratings** (§8): `rating_events` (answers to A-B-C questions generated on the device), album suggestions, personal corrections. The builder aggregates them; nothing a device sends becomes a score directly.
- **Keys:** Discogs master ID and MusicBrainz release group ID where known (§6.1), the normalized name hash as fallback.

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
- `continuous-vet-parametrics.md` v5.5 (product chain §1.6, lanes v3 §1.7a, exceptions): normalized identities, per-axis coverage, source levels, Discogs scoring (§1.6), per-source offsets (§1.4a), the per-axis fallback chain (§2), offline engine.
- Discogs monthly data dumps (CC0): masters (albums with genres and styles) and artists (names, variations, aliases).
- `moodwave-ai-personas.md` v3.1: highlight-reel payloads (~5–10 KB), ID-addressed character sheets, tone setting.
- `TODO.md` §1: location periods for local time of day.
- `product-spec.md` §5: backend and tier assumptions.
- `reference/lastfm-api.md` §4: Last.fm terms.
- Design sessions 13–29 Nov 2026: MusicBrainz backbone, crowd-sourced scoring, privacy model, hash selection, static distribution.

---

## 3. Architecture

**Revised in draft 3.7.** Three parts, none of them a server Jens has to run:

```
 ┌── Builder (Jens's machine or a scheduled GitHub Action, private repo) ───────────┐
 │  Discogs dumps (CC0) + MusicBrainz IDs (CC0) + crowd answers + exceptions table  │
 │  → private recipe (lexicon, lanes, offsets, fits) → lookup table of scores       │
 │  → snapshot + diff + delta, uploaded to object storage                           │
 └──────────────┬──────────────────────────────────────────────────────▲───────────┘
                │ publish                                              │ pull answers,
 ┌── Cloudflare (R2 storage + Workers) ──────────────┐                 │ suggestions, misses
 │  R2: snapshot / diff / delta (private bucket)     │─────────────────┘
 │  Worker: GET /v1/registry  (signed URLs)          │
 │          POST /v1/ratings  (mailbox, opt-in)      │
 │          POST /v1/reviews  (ephemeral AI relay)   │
 └──────────────▲────────────────────────────────────┘
                │ snapshot download, opt-in answers, review requests
 ┌── Device (app) ───────────────────────────────────────────────────────────────────┐
 │  Own history (ListenBrainz or exports), local SQLite; snapshot lookup; River,     │
 │  Splash, A-B-C questions from the snapshot; personal corrections. Never sends its │
 │  history anywhere.                                                                │
 └───────────────────────────────────────────────────────────────────────────────────┘
```

| Actor | Holds | Never holds |
|---|---|---|
| **Builder** | recipe, exceptions table with provenance, raw answers, benchmarks | anyone's listening history |
| **Worker** (Cloudflare) | signing keys, AI key, a small answer mailbox | the recipe, histories |
| **Device** | the user's history, the snapshot (results only), the user's corrections | the recipe |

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

**Revised in draft 3.7.** Two tables, album and artist, same row: the **finished** score as the River uses it.

- `h` (8 bytes): truncated SHA-256 (§5.3) of the entity key: `norm(artist):::norm(album)` or `norm(artist)`. Where an album is known by ID, it is also stored under `h` of `discogs:<master id>` and `mbrg:<release group MBID>`, so a device with IDs (ListenBrainz mapping) finds it without name matching.
- `v`, `e`, `t` (3 bytes): quantized signed bytes, −127…+127, **after** offsets, energy lanes and exceptions. The device applies nothing; it only dequantizes.
- `flags` (1 byte): 3 bits covered-axes mask (an axis without evidence falls back to the artist row), 2 bits confidence bucket (crowd benchmark / recipe with styles / recipe genre only / artist mean), 1 bit MusicBrainz-verified (§11), 2 bits spare.

Exceptions are ordinary rows: nothing marks them, so the public table can't be fitted back to the recipe. Provenance (recipe, crowd, exception, version) lives only in the builder.

The header (`meta`) holds the snapshot version, `norm_version`, engine version, build date and row counts, but **no** offsets, lanes or lexicon.

```sql
CREATE TABLE album_scores  (h INTEGER PRIMARY KEY, v INTEGER NOT NULL, e INTEGER NOT NULL,
                            t INTEGER NOT NULL, flags INTEGER NOT NULL) WITHOUT ROWID;
CREATE TABLE artist_scores (h INTEGER PRIMARY KEY, v INTEGER NOT NULL, e INTEGER NOT NULL,
                            t INTEGER NOT NULL, flags INTEGER NOT NULL) WITHOUT ROWID;
CREATE TABLE rating_refs   (h INTEGER PRIMARY KEY, kind INTEGER NOT NULL) WITHOUT ROWID;
    -- reference albums for the A-B-C questions (benchmarks, gold questions; crowd-rating.md §6)
CREATE TABLE meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);
```

### 6.2 Footprint

Measured 29 Nov 2026 with 1.5M synthetic 12-byte rows (SHA-256 keys, clustered V-E-T values): **~31 MB raw, ~16.5 MB with zstd -19** as SQLite `WITHOUT ROWID`. The random hash bytes barely compress, so size scales with the row count (≈ 11 MB compressed per million rows).

| Table | Rows (estimate) | zstd |
|---|---:|---:|
| Albums, all Discogs masters | ~2M (plus ID aliases for the ones with IDs) | ~20–30 MB |
| Artists | ~0.5–1M | ~5–10 MB |
| Rating references | a few thousand | < 0.1 MB |

If the full catalogue is too big for a first download, ship the most-played albums first (by Discogs collection counts and anonymous demand) and the rest as a background download. **Exceptions are always included**, whatever their rank.

### 6.3 Gated, not public
- Snapshots, diffs and deltas live in **private object storage** (Cloudflare R2: no egress fees).
- `GET /v1/registry?have=v1.3` returns **short-lived signed URLs** (e.g. 15 minutes) for exactly the files the device needs: a diff if it has the previous snapshot, the full snapshot otherwise, plus the current delta.
- Signed URLs are issued only to attested app installs (hosted phase) or open-phase clients with a valid build token, rate-limited per install.
- This is **gating, not secrecy**: anything an app can download, a determined user can extract from their own device. It does stop bulk scraping, keeps the files off public listings, and makes "distributed only inside the app" a true statement for any data licence that requires it.
- A private GitHub repo is **not** an alternative: every device would share one embedded token (extractable, revocable by GitHub, and capped at ~5,000 API requests per hour for all users combined).

### 6.4 Updates: diffs and the delta file
- **Snapshots** are rebuilt weekly (or when 50,000 promotions have accumulated).
- **Diffs:** each new snapshot also ships as a binary patch from the previous one (`zstd --patch-from`). A weekly diff should be a small fraction of the full ~16 MB; devices more than one version behind download the full snapshot.
- **Delta file:** promotions since the snapshot *before* the current one, rebuilt daily as a small SQLite file with the same three tables and row format. Because it spans **two** snapshot versions, a device that hasn't applied the newest snapshot yet still sees every promotion.
- Devices refresh over Wi-Fi by default; mobile data on request.
- **Lexicon or engine major versions** re-score every row, so their diff is nearly a full snapshot. They're batched into rare major releases (parametrics §9.1) and shipped as a full download.

---

## 7. Registry strategy and flows

**Revised in draft 3.7.**

### 7.1 The build (builder)
1. **Backbone:** Discogs monthly dumps (masters, artists; CC0), the MusicBrainz JSON dump for release group ↔ Discogs master links (CC0 core data; `research/scripts/musicbrainz/rg_discogs_extract.py`).
2. **Recipe:** score every master with the private recipe (Discogs lexicon, offsets, energy lanes v3: parametrics §1.6, §1.7a). The recipe is fitted on the benchmarks (step 3); research-only data (community tag archive, MusicBrainz tags) may inform the fit but never ships.
3. **Crowd:** aggregate the answers from the mailbox into album positions and benchmarks (`crowd-rating.md` §4–§5); refit the recipe on them; albums the recipe still misses badly become crowd exceptions.
4. **Exceptions:** merge the exceptions table (`album_overrides`: Jens's anchors, crowd exceptions) over the recipe's scores. Pinned: always in the snapshot.
5. **Artists:** play-weighted means of their albums' scores (weights from Discogs collection counts until there is demand data).
6. **Compile** snapshot, diff, delta (§6.4); upload to R2.

### 7.2 How the registry grows (no Catalogue Worker)
Nothing is fetched from a tag service. The registry grows from:
- **New Discogs dumps** (monthly): new masters get recipe scores automatically.
- **Crowd ratings:** each refit moves whole lanes, including albums nobody rated.
- **Album suggestions** (`crowd-rating.md` §6.1): albums the database doesn't know, picked by users from their own history, with a first A-B-C placement.
- **Anonymous misses:** an opt-in counter of album keys the device couldn't find (no history, no user ID, batched): tells the builder which gaps matter.

### 7.3 Device lookup
1. Sync the history (ListenBrainz or an export); map each play to one main artist (parametrics §2.2) and its dominant album.
2. Look up each album in `album_scores`: by ID hash if the play carries a Discogs master or release group ID, else by name hash (primary, then alias key, §5.5). Then the artist in `artist_scores`.
3. Per axis: the user's own correction → album → artist → none. That's all the chain there is on the device.
4. Optional, opt-in: answer A-B-C questions generated from the snapshot (`crowd-rating.md` §3, §6), suggest missing albums, send miss counts. Everything goes to `POST /v1/ratings` in anonymous batches (§9.1).

No per-album lookup ever reaches the server.

---

## 8. Contribution trust

**Revised in draft 3.7.** The app is open source, so anyone can post anything to `/v1/ratings`. Nothing a device sends becomes a score directly: answers only count through aggregation in the builder.

### 8.1 Mailbox and aggregation
- Answers land in the Worker's **mailbox** (hard size cap, e.g. 10 MB, oldest unprocessed rows evicted first) and are pulled by the builder.
- **Aggregation, not acceptance** (`crowd-rating.md` §4, §7): positions come from many raters' comparisons (Bradley–Terry / Thurstone), with gold questions and rater weights; random or malicious answering is cheap to detect and down-weight.
- **Option D answers** ("none of these") never enter the recipe fit; only agreement among several raters turns them into exceptions (`crowd-rating.md` §3.2).
- **Suggestions** need several independent raters before an album enters the snapshot.
- Provenance (client version, batch) is kept in the builder, so a buggy release can be thrown out wholesale.

### 8.2 Trust tiers

| Source | Verification | Weight in aggregation |
|---|---|---|
| Builder (Jens's anchors, reviewed exceptions) | private repo | authoritative |
| Store app (hosted phase) | Apple App Attest / Google Play Integrity | normal |
| Open-source / unattested build | none possible | lower; more agreement needed |

Self-reported `client_version` is a **label** for rolling back bad releases, not proof.

### 8.3 Spot checks
Benchmarks are re-asked to fresh raters now and then; a benchmark whose answers drift is re-opened. Disagreement is monitored per client version.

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

**Revised in draft 3.7.**

**Builder (private, not size-constrained):** the recipe, the exceptions table with provenance, raw answers, benchmarks, the Discogs and MusicBrainz backbone, collision log. Runs on Jens's machine or a scheduled GitHub Action in the private data repo.

**Worker mailbox (< 10 MB):**
```sql
CREATE TABLE rating_mailbox (
  id          INTEGER PRIMARY KEY,
  batch_id    TEXT    NOT NULL,          -- random per batch, never per user
  kind        TEXT    NOT NULL,          -- place | order | suggest | miss
  axis        TEXT,                      -- v | e | t
  target      TEXT,                      -- album key or ID hash
  refs        TEXT,                      -- reference albums shown
  answer      TEXT,                      -- chosen ref / 'none:<album>' / 'none:lower|higher' / 'skip'
  round       INTEGER, shift REAL,
  client_version TEXT,
  trust_tier  INTEGER NOT NULL,
  received_at INTEGER NOT NULL
);
```
Rows are pulled by the builder and deleted after processing. No per-device state exists on the Worker (the per-install rater id of `crowd-rating.md` §9 is under review for GDPR, §9.2).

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
| Builder | Jens's machine, or a scheduled GitHub Action in the private data repo | free |

Free-tier limits change; check them before relying on them.

---

## 15. Roadmap

**Revised in draft 3.7** (the project roadmap is `ROADMAP.md`):
1. **Local-first core:** `Moodwave.Core` with normalization spec v1 + test vectors, truncated SHA-256, the product chain (v0.6 D).
2. **Crowd prototype:** one rater, local rating page (v0.7).
3. **Builder v0:** Discogs + MusicBrainz backbone, recipe, exceptions, lookup-table compile.
4. **Snapshot pipeline:** compile, zstd, diffs, delta; upload to R2.
5. **App integration:** download via signed URLs, apply diffs, local lookup, A-B-C questions from the snapshot.
6. **Open release:** ratings mailbox, aggregation, suggestions, explicit opt-in at onboarding.
7. **Measure:** hit rates for light/typical/power listeners, benchmark agreement, diff sizes.
8. **AI reviews:** model-side sheets, ephemeral `/v1/reviews`, output check, tone setting.
9. **Hosted phase:** attestation, prepaid-token ledger, licensing (code AGPL + commercial, dataset licence) settled before launch.

---

## 16. Open questions

- Aggregation parameters per trust tier and how many raters a suggestion needs.
- Recipe updates move many rows at once: ship as a diff, or as a new major snapshot?
- Prepaid token: app-store receipts vs. Stripe vouchers; refunds and lost tokens without identity.
- Gated vs. open registry (§13.4).
- Normalization v1 details: which suffixes go into the alias key, and how feat./featuring/ft. are handled.
