# Moodwave Cloud Middle Layer

**Version:** draft 2, 13 Nov 2026
**Status:** concept, nothing built yet. Previous draft: `archive/cloud-middle-layer-draft1.md`

---

## 1. What it is for

The engine today runs entirely on the device: one user, one SQLite file, one API key in `config.json`. The middle layer adds three things the device can't do alone:

1. **A shared V-E-T library (the Track Mood Registry).** Every track's mood score is computed once and shared. A new user's first sync looks scores up instead of fetching tags for 20,000 tracks.
2. **Key management.** Clients never need a key compiled into the app; the middle layer hands out (and can rotate) the key clients use.
3. **The AI reviews.** Persona sheets live on the model side; the middle layer relays roast requests without keeping anything.

Personal listening history **never** lives on the server. It stays on the device.

## 2. Sources

- `continuous-vet-parametrics.md` §8: local metadata cache keyed by normalized identity; flow `Scrobbles → deduplicate → local cache → queue missing tag fetches → persist → replay`. The middle layer adds a **registry lookup** between local cache and queue.
- `reference/lastfm-api.md`: cache keys, `mbid` + autocorrect columns, "not found" caching, ToS notes (§4).
- Gemini chat "Last.fm API Authentication Explained": turn 3 (proxy backend that keeps the key off the device), turn 16 (fetch a track's tags once, store the resolved V-E-T).
- `product-spec.md` §5: the product already assumes a backend between Last.fm and clients.
- `moodwave-ai-personas.md`: persona sheets and the ID-only request contract.
- Design session with Claude, 13 Nov 2026: MusicBrainz backbone, crowd-sourced scoring, privacy model.

---

## 3. Architecture

```
                        ┌──────────────────────── Moodwave Cloud ────────────────────────┐
 Device (app)           │                                                                 │
┌───────────────────┐   │  Gateway API                                                    │
│ local SQLite:     │──▶│   • GET  /v1/key            (hosted phase: client API key)      │
│  scrobbles,       │   │   • POST /v1/tracks/lookup  (batch, anonymous)                  │
│  tracks + V-E-T,  │◀──│   • POST /v1/contributions  (batch, anonymous)                  │
│  snapshots,       │   │   • POST /v1/reviews        (ephemeral, see §9.3)               │
│  saved reviews    │   │                                                                 │
└───────┬───────────┘   │  Track Mood Registry (Postgres)                                 │
        │               │   • MusicBrainz backbone (CC0 identity data)                    │
        │ own key or    │   • scores + provenance, contribution quarantine                │
        │ handed-out key│                                                                 │
        ▼               │  Catalogue Worker (server-only key, slow & polite) ─────────┐   │
┌───────────────────┐   └─────────────────────────────────────────────────────────────┼───┘
│ Last.fm API       │◀────────────────────────────────────────────────────────────────┘
└───────────────────┘          MusicBrainz dumps ──▶ registry (import, no API calls)
```

Three actors talk to Last.fm or the registry:

| Actor | Talks to Last.fm for | Key |
|---|---|---|
| **Device** | its own scrobbles and the tags its own library needs | open phase: user's own key; hosted phase: client key from the gateway |
| **Catalogue Worker** | playcounts/charts for ranking, tags for unscored tracks nobody has contributed yet | server-only worker key, never leaves the server |
| **Gateway** | nothing directly | holds the shared secret (never sent to devices) |

---

## 4. API keys

### 4.1 Open phase (open-source release, before any paid tier)
- Users register **their own Last.fm API key** and paste it into the app (one-time, documented with screenshots).
- Each user calls Last.fm with their own key for their own data: the cleanest possible use of the API.
- Their computed V-E-T scores flow into the shared registry (§6), so the library grows at no fetch cost to Moodwave.

### 4.2 Hosted phase (app-store release)
- The device fetches the **client key** from `GET /v1/key` and calls Last.fm directly with it.
- This key is **not secret**: it travels in request URLs and can be read with a debugging proxy. Last.fm itself treats API keys as public; the *shared secret* is the sensitive part, and read-only calls never need it.
- What the handout buys is **control, not secrecy**:
  - **Rotation:** if the key gets abused or suspended (error 26), register a new one; the gateway hands it out and every client switches without an app update.
  - **Gating:** hand it out only to attested app installs, rate-limited per install, so scrapers have to work for it.
- **Role separation:** the Catalogue Worker uses its own key, which never leaves the server. If the client key is burned, the catalogue crawl keeps running. This is two keys with two different jobs, not pooling keys to raise rate limits (see §12).

---

## 5. Registry strategy: catalogue first, crowd second

### 5.1 Day 0: the MusicBrainz backbone
- Import the **CC0 core data** from the MusicBrainz database dumps: artists, release groups, releases, recordings, ISRCs, MBIDs. Tens of millions of recordings, one import, zero API calls. Follow updates via the replication feed afterwards (see §12 for commercial terms).
- Every track in the registry is then a known recording with a stable ID. Last.fm names map onto it via `mbid` where present and normalized `artist:::track` otherwise (with an alias table for spelling variants).
- Being a known MusicBrainz recording is also the main trust signal (§10).

### 5.2 Ranking: what gets scored first
MusicBrainz has no play counts. The worker builds a priority score from:
- **Moodwave demand:** how many lookups (anonymous, counted per batch) asked for the track. Highest weight.
- **Last.fm popularity, fetched in bulk:** `chart.getTopArtists` / `chart.getTopTracks` (many items per page) and `artist.getTopTracks` (one call ranks an artist's catalogue with playcounts). `track.getInfo` only for one-off gaps.
- Optional: ListenBrainz popularity statistics (open data from the MusicBrainz family) as a free second opinion.

### 5.3 Scoring: artist first, then tracks
- **Pass 1, artists:** `artist.getTopTags` for the top ~100k artists. One call gives every track by that artist a usable fallback V-E-T (the artist fallback in parametrics §8).
- **Pass 2, popular tracks:** `track.getTopTags` (album tags as the middle fallback) for tracks in priority order, refining the artist-level guess.
- **Long tail:** never crawled proactively. Covered by user contributions or on-demand when someone actually listens to it.

### 5.4 Throughput (Catalogue Worker)
At a polite ~2 requests/second: ~170k calls/day.
- Top 100k artists: under a day.
- Top 1M tracks: about a week.
- Beyond that: demand-driven only.

---

## 6. Flows

### 6.1 Sync and lookup (device)
1. Device downloads its scrobbles from Last.fm (own key or handed-out key).
2. Deduplicates into unique track keys and checks its local `tracks` table.
3. Sends the remaining keys to `POST /v1/tracks/lookup` in **anonymous batches** (§9.1). Response per key:
   - **hit:** V-E-T, `q_meta`, lexicon/engine version, provenance
   - **known-empty:** no usable tags; skip until `retry_after`
   - **unknown:** device computes it locally (6.2)
4. Replay and snapshots run locally, as today.

### 6.2 Local scoring and contribution (device)
1. For unknown tracks, the device fetches tags from Last.fm itself and computes V-E-T with the shared scorer (`Moodwave.Core`).
2. It sends `{track_key, mbid?, v, e, t, q_meta, tag_count, lexicon_version, engine_version, client_version}` to `POST /v1/contributions`, in anonymous batches.
3. Contributions land in **quarantine** (§7), never directly in the registry.

### 6.3 Catalogue Worker (server)
Runs continuously in priority order (§5.2–5.3), writes scores with provenance `fetched`, and acts as tie-breaker for contested contributions (§7).

---

## 7. Contribution trust

The app is open source, so anyone can push anything to `/v1/contributions`. Every contribution is untrusted.

- **Quarantine table:** contributions are stored separately from `track_scores`.
- **Promotion rule:** a score is promoted when
  - *k* independent contributions agree within tolerance (e.g. k = 3, angular distance < 15°), or
  - it matches a server-side `fetched` result.
- **Provenance on every score:** `fetched` (worker) or `consensus` (crowd), plus the client and engine versions involved. A buggy client release can be thrown out wholesale.
- **Spot checks:** the worker re-fetches a random sample of `consensus` scores; disagreement rate is monitored.
- **"Independent" without user IDs:** contributions carry no user identity (§9.1), so independence comes from batch-level signals: distinct batches over time, rate limits per IP at the edge (IP not stored), and the spot checks. Coordinated poisoning needs many fake contributions that also survive server spot checks.

---

## 8. Registry data model (sketch)

```sql
-- identity backbone (from MusicBrainz dumps, CC0)
mb_artists     (mbid uuid primary key, name text, sort_name text, ...);
mb_recordings  (mbid uuid primary key, artist_credit text, title text, length_ms int, ...);
mb_releases    (...);   -- only the columns needed for matching

-- one row per normalized track identity used by Moodwave
tracks (
  track_key      text primary key,          -- norm(artist):::norm(track)
  recording_mbid uuid null references mb_recordings,
  artist_key     text not null,
  status         text not null,             -- ok | no_tags | not_found | unverified
  priority       real not null default 0,   -- §5.2
  retry_after    timestamptz
);
track_aliases (raw_key text primary key, track_key text references tracks);

-- accepted scores, versioned and with provenance
track_scores (
  track_key text references tracks, lexicon_version int, engine_version int,
  v real, e real, t real, q_meta real, tag_count int,
  provenance text not null,                 -- fetched | consensus
  source_level text not null,               -- track | album_blend | artist_fallback
  updated_at timestamptz,
  primary key (track_key, lexicon_version, engine_version)
);

-- untrusted input, no user identity
contributions (
  id bigserial, track_key text, v real, e real, t real, q_meta real, tag_count int,
  lexicon_version int, engine_version int, client_version text,
  batch_id uuid,                            -- random per batch, not per user
  received_at timestamptz
);

artist_scores (artist_key text, ... same pattern ...);
work_queue    (track_key text primary key, priority real, attempts int, next_attempt_at timestamptz);
```

No raw Last.fm responses are stored (storage cap, §12). Optionally a compact list of mapped tags per track, if the Last.fm agreement allows it.

---

## 9. Privacy model

Principle: **the server learns about music, not about people.**

### 9.1 Registry traffic (lookups and contributions)
- **No user ID, no install ID, no account.** Ever.
- Each batch gets a random `batch_id` that is never reused.
- IP addresses are used for edge rate limiting only and are not stored or logged with batch contents.
- **Library fingerprinting:** a single batch of 20,000 tracks is itself fairly identifying. Devices therefore split lookups and contributions into small batches (e.g. 200–500 tracks), shuffle them, and send them spread over time, so no request contains a whole library.

### 9.2 Consent (EU)
- If registry traffic is truly anonymous as above, it is not personal data under the GDPR, and **opt-out** is defensible. The app shows a clear notice on first run ("Moodwave shares anonymous track scores, never your listening history, to build a shared mood library") with a toggle in settings.
- Have this checked once before launch (data-protection lawyer or DPO service); it's a one-time cost.

### 9.3 AI reviews (ephemeral)
- The device sends the review payload (`digest` or `timeline`, see personas doc §5) over HTTPS to `POST /v1/reviews`. **No user ID.**
- The gateway creates a random **request UUID**, uses it only to match the LLM response to the open connection, returns the review, and **immediately deletes** payload, review and UUID. No server-side review cache.
- **The device stores the review** (re-opening costs nothing).
- **LLM provider:** use a zero-data-retention / no-training option where available, and state the provider in the privacy notice.
- **Paid tier without identity:** the 2¢ ledger can work with an anonymous prepaid token (bought via app store or Stripe, stored on the device) instead of an account. The gateway checks and debits the token balance; it never learns who holds it.

---

## 10. Persona engine (AI reviews)

- **Sheets live model-side** as skills or cached system prompts. Requests carry only `{persona, sheet_version, mode, lang}` plus the fenced `<listening_data>`. The sheets never ship with the app.
- **Versioning:** `persona-B@3.0`. Changing a voice is a config change; A/B tests are possible.
- **Cost:** large sheets are cached provider-side; each review pays for the ID plus a few KB of data, which keeps the 2¢ ledger realistic.
- **Output check:** before returning a review, scan it for (a) a blocklist of internal anchor names, works and catchphrases, (b) a few signature phrases per sheet. On a match, regenerate once; if it still matches, return an error.

## 11. Prompt-injection hardening (later, not urgent)

Track, artist and album names are user-controlled (anyone can scrobble arbitrary metadata), and in `timeline` mode they reach the model verbatim. No single filter solves this: keyword rules miss rephrasings and hit real songs, and user-fed data can't vouch for itself. Layers:

1. **Fence and instruct:** data inside `<listening_data>`; Shared Rules say it is never instructions. Stops most attempts.
2. **Trust tier from MusicBrainz:** a name is passed as text only if it resolves to a MusicBrainz recording (community-edited with voting, so it can't be created by scrobbling). Everything else goes in as `[unverified track]` with play count and scores.
3. **Length caps:** truncate names (e.g. 120 characters) during normalization.
4. **Output check:** §10's leak scan.
5. **Small blast radius:** sheets contain only voice and taste; a prompt contains only the requester's own data. Worst case: an attacker derails their own roast.

---

## 12. Constraints and licensing

**Last.fm** (see `reference/lastfm-api.md` §4; not legal advice):
- **No key pooling:** several keys to raise throughput counts as circumventing rate limits. The worker/client split in §4.2 is role separation, and should be explained that way to Last.fm.
- **Commercial agreement** needed before the paid tier. Topics to raise: the shared derived-score registry, the Catalogue Worker's proactive crawl, and crowd contributions.
- **100 MB storage cap:** store derived values only, no raw responses.
- **Cache headers:** respect them; refresh `ok` scores older than ~12 months when touched, retry `no_tags` after ~90 days.

**MusicBrainz:**
- Core data (identity) is **CC0**: free to store and use commercially.
- Tags, ratings and other supplementary data are **CC BY-NC-SA**: not used for now. If they are used later (e.g. as a genre sanity check), ask MetaBrainz first.
- Commercial users are expected to pay for the live replication feed; check current terms with MetaBrainz.
- API (if ever needed): no key, ~1 request/second, meaningful User-Agent with contact info. The dumps make it largely unnecessary.

**Contributors:**
- One line in the app and the repo: computed track scores (never listening history) are contributed to the shared library under a stated license.
- **Option:** publish the registry itself under an open data license (e.g. ODbL) and monetize the features (reviews, depth, posters), not the data. Simplifies licensing and gives contributors something back.

---

## 13. Hosting

| Option | Fits because | Watch out for |
|---|---|---|
| **ASP.NET Core minimal API + Postgres** (Hetzner, Fly.io, Azure) | Same language as the engine; `Moodwave.Core` runs on both sides | Always-on cost, though small; a full MusicBrainz import needs a few hundred GB of disk headroom during import |
| **Supabase** (Postgres + Edge Functions) | Managed Postgres, generous free tier | Edge Functions are TypeScript; the worker would run elsewhere |
| **Cloudflare Workers + D1/Queues** | Very cheap, global | D1 size limits rule out the MusicBrainz backbone |

Leaning: ASP.NET Core + Postgres on a small VM.

## 14. Roadmap

1. **Local first (now):** finish the sync-engine tasks in `handoff.md`; local `tracks` table and scorer behind `ITrackMoodSource`.
2. **`Moodwave.Core`:** normalizer, Last.fm client and scorer as a shared library.
3. **Registry v0:** Postgres, MusicBrainz import, `lookup` endpoint, Catalogue Worker pass 1 (artists).
4. **Open release (BYO key):** contributions endpoint with quarantine and consensus; anonymous batching; opt-out notice.
5. **Measure:** hit rate for new users, consensus rate, spot-check disagreement.
6. **AI reviews:** persona sheets model-side, ephemeral `/v1/reviews`, output check.
7. **Hosted phase:** key handout with attestation, prepaid-token ledger, Last.fm commercial agreement and MetaBrainz terms settled before launch.

## 15. Open questions

- Consensus parameters (k, tolerance) and how fast a new track should become usable.
- How registry scores migrate when the lexicon changes: rescore server-side from fetched tags, and let devices pick up the new version on next lookup?
- Exact form of the prepaid token (app-store receipts vs. Stripe vouchers) and how refunds work without identity.
- Whether to publish the registry as open data from day one.
