# Last.fm API: Reference for Moodwave

Condensed, paraphrased reference compiled from the official docs at https://www.last.fm/api (retrieved 2026-11-11).
Covers everything Moodwave needs; for any method not listed here, see `https://www.last.fm/api/show/<package>.<method>`.

Sections marked **[Moodwave note]** are practical observations or project decisions, not official documentation.

---

## 1. Basics

- **Root URL:** `https://ws.audioscrobbler.com/2.0/` (docs show `http://`; HTTPS works and is required for `auth.getMobileSession`).
- **Style:** REST. Every call sends `method=<package>.<method>` and `api_key=<key>` plus method-specific params.
- **Read calls:** HTTP GET, params in the query string.
- **Write calls:** HTTP POST, all params (including `method`) in the body; need an authenticated session.
- **Encoding:** all params UTF-8, correctly URL-encoded (RFC 3986). Artist/track names with `&`, `+`, `/`, `#` must be encoded.
- **User-Agent:** send an identifiable User-Agent on every request (reduces ban risk).
- **Default format** is XML. Add `format=json` for JSON (`application/json`). Optional `callback=<fn>` gives JSONP.
- **Rate limits:** no published number. Docs warn that *several calls per second sustained* can get the key suspended. Error 29 = rate limit exceeded.
  - **[Moodwave note]** Stay at or below ~4–5 req/s, back off on 29, 8, 11, 16.

### 1.1 XML → JSON conversion rules (important for parsing)

1. XML attributes become string members (grouped under `@attr`).
2. Child elements become object members.
3. Text content becomes a string; if the element also has attributes, the text is under `#text`.
4. Repeated sibling elements become an array.

- **[Moodwave note]** Consequence of rule 4: if a list has **exactly one** item, it is a plain **object, not an array** (e.g. `recenttracks.track` on a final page with 1 scrobble, or `toptags.tag` with one tag). With zero items the key may be missing or empty. Parsers must handle array | object | missing.
- **[Moodwave note]** Most numbers arrive as **strings** (`"totalPages": "3019"`, `"uts": "1213031819"`). Tag `count` may be a number. Parse defensively.

### 1.2 Error responses

- JSON: `{"error": <code>, "message": "<text>"}`. This can arrive with **HTTP 200**, so always check for an `error` key.
- XML: `<lfm status="failed"><error code="N">…</error></lfm>`.

| Code | Meaning | Handling |
|---|---|---|
| 2 | Invalid service | bug |
| 3 | Invalid method | bug |
| 4 | Authentication failed / wrong HTTP method / invalid token | fix request or re-auth |
| 5 | Invalid format | bug |
| 6 | Invalid parameters (missing required param; also returned for unknown track/artist) | treat as "not found" for lookups |
| 7 | Invalid resource specified | treat as "not found" |
| 8 | Operation failed (backend) | **retry with backoff** |
| 9 | Invalid session key | re-authenticate |
| 10 | Invalid API key | config error |
| 11 | Service offline | **retry later** |
| 13 | Invalid method signature | fix signing |
| 14 | Token not authorized (auth flow) | wait for user to approve |
| 15 | Token expired | restart auth flow |
| 16 | Temporary processing error | **retry with backoff** |
| 17 | User must be logged in | auth needed |
| 26 | API key suspended | stop all requests |
| 27 | Deprecated request type | update code |
| 29 | Rate limit exceeded | **pause, then retry slower** |

(Codes 12, 18, 20–25 concern the retired radio service. 1 and 19 are listed as non-existent. 28 is not documented.)

- **[Moodwave note]** For error code 6, "Track not found" and similar lookup misses should be cached as "no tags" so they are not re-requested every sync.

### 1.3 Identifiers: what exists and what to key on

**There is no reliable unique track ID in the Last.fm API.** What is available:

| Identifier | Where it appears | Reliability | Use in Moodwave |
|---|---|---|---|
| `mbid` (MusicBrainz ID, UUID) | track, album, artist in most responses; accepted as a lookup param instead of names | **Often empty** (`""`), especially for tracks; occasionally wrong or pointing to a different release | Store when present; never the primary key |
| Artist / track / album **name** | everywhere | Always present; spelling varies (feat., remaster, case, punctuation) | **Primary key**, normalized: `artist:::track`, `artist:::album`, `artist` |
| `url` | everywhere (`last.fm/music/<Artist>/_/<Track>`) | Derived from the names, so no more stable than them; changes when Last.fm corrects or merges entries | Link-back for attribution only |
| `id` (numeric) | shown in old samples of `track.getInfo` / `album.getInfo` | **[Moodwave note]** legacy; not reliably returned today | Ignore |
| Corrected name | `@attr` of tag calls with `autocorrect=1`; `*.getCorrection` | Canonical Last.fm spelling | Store as `canonical_*` alongside the raw scrobbled name |
| Scrobble identity | none: there is **no scrobble ID** | n/a | `(date.uts, artist, track)` as the composite key |
| User | `user` name; `user.getInfo` gives `id` and `registered` | Username is unique; users can rename | Key on username, keep `registered.unixtime` |

No Spotify, Apple Music, or ISRC identifiers are provided. Linking to streaming services requires a separate lookup (e.g. MusicBrainz → ISRC, or the streaming service's own search).

**[Moodwave note] Recommended keying:**
- Scrobbles table: `(uts, artist_norm, track_norm)` unique.
- Tag cache: `track_key = norm(artist) + ":::" + norm(track)`. Album and artist caches are separate tables, so one artist lookup serves all of that artist's tracks.
- Store `mbid` and the `autocorrect` result as extra columns. Two raw spellings that resolve to the same canonical name can then share a cache entry.

---

## 2. Methods used by Moodwave

Common to all: `api_key` required, `format=json` recommended. No user authentication is needed for these read methods unless stated.

### 2.1 `user.getRecentTracks`: scrobble history

Returns a user's scrobbles, **newest first**, paginated. Covers the **entire history** since account creation.

| Param | Req | Notes |
|---|---|---|
| `user` | yes | Last.fm username |
| `limit` | no | per page, default 50, **max 200** |
| `page` | no | default 1 |
| `from` | no | UNIX UTC timestamp; only scrobbles after it |
| `to` | no | UNIX UTC timestamp; only scrobbles before it |
| `extended` | no | `1` adds extended artist data and a `loved` flag |

```json
{
  "recenttracks": {
    "@attr": { "user": "RJ", "page": "1", "perPage": "200", "totalPages": "3019", "total": "603800" },
    "track": [
      {
        "@attr": { "nowplaying": "true" },
        "artist": { "mbid": "…", "#text": "Aretha Franklin" },
        "name": "Sisters Are Doing It For Themselves",
        "mbid": "",
        "album": { "mbid": "", "#text": "Who's Zoomin' Who?" },
        "url": "…",
        "date": { "uts": "1213031819", "#text": "9 Jun 2008, 17:16" },
        "streamable": "0"
      }
    ]
  }
}
```

- The track with `@attr.nowplaying = "true"` is the currently playing song. It is not a scrobble yet and normally has **no `date`**. Skip it.
  - **Verified 29 Nov 2026** (`Output/lastfm_api_probe.py`): the now-playing entry appears on page 1 **even inside a `from`/`to` window**, and it is **not** counted in `@attr.total` (window with 66 dated entries + 1 now-playing → `total` = 66).
- `date.uts` = scrobble time as a UNIX timestamp (UTC).
- `mbid` fields are frequently empty strings.
- **[Moodwave note]** `total` in `@attr` is commonly present (not shown in the official sample). Don't rely on it; use `totalPages`.
- **[Moodwave note] Full-sync recipe:**
  1. Request page 1 once and read the newest `date.uts` → `syncUpper`.
  2. Request every page with `to=syncUpper+1` (and `from=lastSyncedUts` for incremental syncs) so newly arriving scrobbles don't shift page boundaries mid-sync.
  3. Retry failed pages with backoff and checkpoint the last completed page so the sync can resume.
  4. De-duplicate on `(uts, artist, track)`. **Boundaries (verified 29 Nov 2026 with `Output/lastfm_api_probe.py`):** `from` is inclusive, `to` is exclusive, i.e. the window is `from ≤ uts < to`.
  5. Back-dated scrobbles (offline/imported) can appear with old timestamps after a sync; run an occasional full re-sync to catch them.
- **[Moodwave note] Ordering and "last scrobble":**
  - Scrobbles have **no ID**. The only ordering key is `date.uts`, with **one-second resolution**.
  - Latest scrobble: `limit=1&page=1`, then take the first entry **without** `@attr.nowplaying`. When something is playing, the response usually contains `limit + 1` entries (the now-playing entry is extra).
  - Equal timestamps happen (offline caches flushed at once, imports, several devices, duplicate scrobbles). Tie-break by API order: within a page, entries are newest first.
  - Assign your own sequence locally: sort ascending by `(uts, reverse API position)` and give each row a local `seq`. Back-dated scrobbles arriving later get inserted at their `uts`, so **always order by `uts`, never by insertion order**.
- **[Moodwave note]** If the user enabled "Hide recent listening" in privacy settings, this call may return no data unless made with that user's session (`sk` + `api_sig`).

### 2.2 `track.getTopTags`: primary mood source

| Param | Req | Notes |
|---|---|---|
| `artist` | yes* | *unless `mbid` given |
| `track` | yes* | *unless `mbid` given |
| `mbid` | no | MusicBrainz track ID |
| `autocorrect` | no | `1` = correct misspelled artist/track names; corrected names returned in `@attr` |

```json
{
  "toptags": {
    "@attr": { "artist": "Cher", "track": "Believe" },
    "tag": [
      { "name": "pop",   "count": 100, "url": "…" },
      { "name": "dance", "count": 88,  "url": "…" }
    ]
  }
}
```

- Sorted by `count`, descending.
- `count` is a **relative weight normalized per entity (top tag = 100)**, not a vote count.
- Empty result: `tag` is an empty array, missing, or the response is error 6. Handle all three.

### 2.3 `album.getTopTags`: fallback 1

Params: `artist` + `album` (or `mbid`), optional `autocorrect` (corrects the artist only).
Response: same `toptags` shape as track. `count` max 100.

- **[Moodwave note]** Album tags often contain non-mood noise (`albums i own`, `favorite albums`). The lexicon ignores unknown tags anyway.

### 2.4 `artist.getTopTags`: fallback 2

Params: `artist` (or `mbid`), optional `autocorrect`.
Response: same `toptags` shape.

- The official sample omits `count`. **[Moodwave note]** In practice `count` is usually present. If it's missing, treat it as 100 for the top tag and fall back to rank-based weights.

### 2.5 `track.getInfo`: metadata (optional)

Params: `artist` + `track` (or `mbid`), optional `username` (adds that user's playcount and loved status), optional `autocorrect`.
Returns `track` with `name`, `mbid`, `url`, `duration` (**milliseconds**), `listeners`, `playcount`, `artist {name, mbid, url}`, `album {artist, title, mbid, url, image[], @attr.position}`, `toptags.tag[]` (names only, no counts), and `wiki {published, summary, content}`.

- **[Moodwave note]** `listeners` can serve as a crowd-size signal for tag reliability (the spec's `q_meta`), but it costs an extra call per track.

### 2.6 `album.getInfo` / `artist.getInfo` (optional)

- `album.getInfo`: `artist` + `album` (or `mbid`), optional `username`, `lang`, `autocorrect`. Returns name, artist, mbid, url, `releasedate`, images, `listeners`, `playcount`, `toptags`, `tracks.track[]` (track `duration` in **seconds** here).
- `artist.getInfo`: `artist` (or `mbid`), optional `username`, `lang`, `autocorrect`. Returns name, mbid, url, images, `stats {listeners, plays}`, `similar.artist[]`, `tags.tag[]`, and `bio` (summary truncated at about 300 characters).

### 2.7 `track.getCorrection` / `artist.getCorrection`

Return the canonical spelling for a name.
`corrections.correction.track {name, artist {name, …}}` with `@attr.artistcorrected` / `@attr.trackcorrected` flags; the artist variant returns `corrections.correction.artist`.

- **[Moodwave note]** Usually unnecessary: `autocorrect=1` on the tag calls has the same effect without an extra request.

### 2.8 `user.getInfo`

Param: `user` (optional when authenticated). Returns `user {name, realname, url, image, country, playcount, registered {@attr.unixtime}, …}`.

- **[Moodwave note]** `playcount` gives the total number of scrobbles (useful for progress bars). `registered.unixtime` is the earliest possible scrobble date.

### 2.9 `tag.getInfo`

Param: `tag`, optional `lang`. Returns `name`, `url`, `reach` (number of users who used the tag), `taggings` (total uses), and `wiki`.

- **[Moodwave note]** Useful when building the lexicon, to gauge how common a mood tag is.

### 2.10 `user.getTopTags`

Params: `user`, optional `limit`. Returns the tags this user personally applied. Not needed for scoring.

---

## 3. Authentication (only needed for private profiles / write calls)

### 3.1 Keys

An API account has an **API key** (32 hex characters, public) and a **shared secret** (used for signing).

- **[Moodwave note]** Both ship inside the mobile app and can be extracted. Never put anything more sensitive there.

### 3.2 Flows

- **Web / browser-based (recommended for the app):**
  1. Open `https://www.last.fm/api/auth/?api_key=KEY` (web flow, with a callback URL configured in the API account) **or**
     call `auth.getToken` (signed) → open `https://www.last.fm/api/auth/?api_key=KEY&token=TOKEN` (desktop flow).
  2. The user approves in the browser.
  3. Call `auth.getSession` with `token` (signed) to receive a session key.
  - Tokens are valid for **60 minutes** and can be used **once**.
  - `auth.getSession` errors: 4 invalid token, 14 not yet authorized, 15 expired.
- **Mobile (`auth.getMobileSession`):** POST over **HTTPS only**, params `username` (or email), `password` (plaintext), `api_key`, `api_sig`. Returns `session {name, key, subscriber}`.
  - **[Moodwave note]** This requires handling the user's password. Prefer the browser flow (in-app browser / ASWebAuthenticationSession / Custom Tabs).
- **Session keys** (`sk`) have **no expiry**. They stop working only when the user revokes access in their Last.fm settings (→ error 9). Store them securely (Keychain / Keystore).

### 3.3 Authenticated calls

Add `sk=<session key>` and `api_sig=<signature>` to the normal params.

### 3.4 Signature algorithm (`api_sig`)

1. Take all params of the call **except** `format` and `callback` (and `api_sig` itself).
2. Sort them alphabetically by param name.
3. Concatenate as `<name><value>` with no separators, UTF-8.
4. Append the shared secret.
5. Take the MD5 of the result as a 32-character hex string (use lowercase).

Example: `md5("api_key" + KEY + "method" + "auth.getSession" + "token" + TOKEN + SECRET)`

```csharp
static string Sign(IDictionary<string,string> p, string secret)
{
    var sb = new StringBuilder();
    foreach (var kv in p.Where(kv => kv.Key is not ("format" or "callback" or "api_sig"))
                        .OrderBy(kv => kv.Key, StringComparer.Ordinal))
        sb.Append(kv.Key).Append(kv.Value);
    sb.Append(secret);
    var hash = MD5.HashData(Encoding.UTF8.GetBytes(sb.ToString()));
    return Convert.ToHexString(hash).ToLowerInvariant();
}
```

---

## 4. Terms of Service: points that affect Moodwave

Paraphrased from https://www.last.fm/api/tos. This is not legal advice; read the original before shipping.

- **Non-commercial only by default (cl. 3.1/3.2).** Any commercial use, including a paid premium tier, requires a **commercial agreement** with Last.fm (partners@last.fm). Commercial use without one is a material breach.
- **Storage cap (cl. 4.3.4):** at most **100 MB of Last.fm data** stored at any time, unless Last.fm agrees in writing.
  - **[Moodwave note]** Store compact derived data (scores, tag name + count) rather than raw JSON responses.
- **Rate limits (cl. 4.4):** set at Last.fm's discretion; do not circumvent them.
- **Caching:** respect the HTTP cache headers on responses.
- **Attribution (cl. 2.7, 4.2, 7):** credit Last.fm, link back to Last.fm pages for artists, tracks and users, and use the "powered by AudioScrobbler" badge. Logos and trademarks need prior approval under the brand guidelines. No publicity about the integration without written consent (cl. 8.2).
- **Privacy (cl. 2.8, 5.1.6):** handle data at least as strictly as Last.fm's privacy policy. Do not use the data to identify or contact users.
- **Data only via documented API (cl. 2.6).** No scraping of the website.
- **On termination (cl. 9.3):** stop using the API and delete all Last.fm data.
- **Excluded content (cl. 5.1.8):** images, artwork and audio are not covered by the licence.
- **Governing law:** England and Wales.

---

## 5. All API methods (index)

- **album:** addTags, getInfo, getTags, getTopTags, removeTag, search
- **artist:** addTags, getCorrection, getInfo, getSimilar, getTags, getTopAlbums, getTopTags, getTopTracks, removeTag, search
- **auth:** getMobileSession, getSession, getToken
- **chart:** getTopArtists, getTopTags, getTopTracks
- **geo:** getTopArtists, getTopTracks
- **library:** getArtists
- **tag:** getInfo, getSimilar, getTopAlbums, getTopArtists, getTopTags, getTopTracks, getWeeklyChartList
- **track:** addTags, getCorrection, getInfo, getSimilar, getTags, getTopTags, love, removeTag, scrobble, search, unlove, updateNowPlaying
- **user:** getFriends, getInfo, getLovedTracks, getPersonalTags, getRecentTracks, getTopAlbums, getTopArtists, getTopTags, getTopTracks, getWeeklyAlbumChart, getWeeklyArtistChart, getWeeklyChartList, getWeeklyTrackChart
