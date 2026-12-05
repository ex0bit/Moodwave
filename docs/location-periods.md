# Location periods (local time after the fact)

**Status:** idea, scoped 29 Nov 2026
**Will touch:** device data model, highlight extractor (`moodwave-ai-personas.md` §5.3), renderer (time-of-day visuals, era labels). **Not** the V-E-T engine: it runs on UTS only and is unaffected by time zones (`continuous-vet-parametrics.md` §3).

## Problem
Scrobbles are stored in UTS, which is correct, but "late night" only means something in local time *where the listener was*. Jens lived in Hanoi for most of 2016: a 20:00 Berlin-time session there was 01:00–02:00 local, i.e. a genuine late-night session, and his real late-night listening shows up as early evening in Berlin time. Without location data the highlight reel misreads every trip and every move.

## Data model (device only)
```sql
location_periods (
  id        integer primary key,
  start_uts integer not null,
  end_uts   integer,                 -- null = still ongoing
  tz        text not null,           -- IANA zone, e.g. 'Asia/Ho_Chi_Minh'
  label     text,                    -- optional, user-chosen: 'Hanoi', 'Tour', 'abroad'
  source    text not null            -- manual | suggested_confirmed
);
```
- Anything not covered by a period uses the user's home zone (default: device time zone at setup).
- Local time = UTS converted with the zone of the period that contains it. IANA zones handle daylight saving automatically.
- Overlaps are not allowed; the editor splits or trims.

## UX
- A simple "Where were you?" editor: add a period with dates and a city; the city maps to an IANA zone.
- Era labels on the River/Splash ("Hanoi 2016") come for free from `label`.

## Manual first, strict hints second (decided 29 Nov 2026)
**Manual entry is the main path** ("Add a period: Hanoi, Feb–Oct 2016"). Optionally, the app may show a *hint* derived from the daily rhythm, under strict conditions:

- **Method:** per month, find the quietest 6-hour window in home time.
- **Only hint when** the month has **≥ 300 plays**, the shift is **≥ 3 hours**, and it holds for **≥ 3 consecutive months**. Listeners whose quiet window is very long (e.g. they only listen during work hours) never meet the conditions and never get hints.
- A hint is a question ("Your nights look shifted by ~6 hours from Feb to Oct 2016. Were you abroad?"); the user confirms and picks the place. Nothing is ever applied automatically.
- **Evidence from Jens's own history (2015–2017, Berlin time):** the quiet window sits at ~02:00 through late 2015, then in several 2016 months jumps to 18:00–21:00 Berlin time, which is midnight to ~03:00 in Hanoi (UTC+7). But 2016 volume was only 54–323 plays a month, so under the rules above this history would get **no** hint. A single insomnia night can move the window at that volume. Manual entry is the realistic path for cases like this.

## Privacy
- Location periods **never leave the device**.
- Payloads contain only times already converted to local time, plus the IANA zone (needed so the persona knows the hours are local). A `label` is included only if the user explicitly allows it for reviews.

## Open questions
- Granularity: is a day enough, or do flights need hours? (Probably a day; the first night's jet lag is a feature, not a bug.)
- Should the home zone itself be a period, so moving permanently (e.g. back from Hanoi) is just another period?
