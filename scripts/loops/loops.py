"""Finds loops in a listening history: music that keeps coming round (docs/loops-and-ponds.md). Reference for Loops/ in C#.
Works on tracks only, without V-E-T. Says something about the listening, never the listener.

The definition of a loop is the detector. It counts plays, not days or sessions:
  seed    any block of 25 to 100 plays
  lap     at least 50 % of the seed's plays come back in a later block of at most 1.5x the seed's length. Counted play for
          play: a song played 10 times in the seed must come back 10 times to count for 10
  pace    every two laps in a row fit into 10x the seed's length
  loop    four laps without a silence longer than 5x the usual gap between two laps
  torch   every later block is a seed again. Streaks that overlap and share at least half of the smaller one's songs are
          one loop, so a loop can change its songs, and ends when no block finds four laps any more
A loop is noticed the moment a fourth lap is complete; nothing after that play is needed. No learning period.

Song ponds give the extra information: which familiar group of songs a loop belongs to. They are learned from the past
(songs played with a song on more days than chance explains, updated every half year), need more than a year of history
and don't influence what is found. pond_names.py names them and keeps the names in pond_names.json.
Deterministic: counting and fixed limits; no randomness, no model, no network. The same history always gives the same
loops. Only --test uses (seeded) random numbers: it reshuffles the songs of whole sessions inside 2-year blocks, which
leaves no real loops, and counts what is still found. It writes nothing.

Input:  scrobbles.db of the library (--user NAME for another listener).
Output: Output/work/loops.json (personal, git-ignored): loops with exact first and last day, songs, label and pond
        names, and the named ponds with their songs. pond_names.json (same library; never delete it): the names given.
Prints totals only; --list also prints the loops. Standard library only.

  python3 scripts/loops/loops.py [--user NAME] [--list] [--test]
"""
import argparse, json, math, pathlib, random, sqlite3, sys
from bisect import bisect_left
from collections import Counter, defaultdict
from datetime import date
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1] / "common"))
from moodwave_paths import library
import pond_names
from norm_v1 import artist_key, normalize, track_key

BLOCKS = (25, 28, 32, 36, 41, 47, 54, 62, 71, 80, 90, 100)       # sizes of a seed, in plays
BACK = 50                       # percent of the seed's plays that must come back in a lap
LAPS = 4                        # laps that make a loop
PACE = 10                       # two laps in a row must fit into so many times the seed's length
SILENCE = 5                     # a silence of so many usual gaps between two laps ends a loop
SAME = 0.5                      # part of the smaller streak's songs two streaks must share to be one loop

SIZE = 10                       # ponds: songs a pond needs
NEAR = 20                       # ponds: plays two songs may be apart
FDR = 0.01                      # ponds: share of members that may be there by chance
RELEARN = 182                   # ponds: days between two updates
YEAR = 365                      # ponds: days before the first ones
PAUSE = 1800                    # seconds of silence that end a session
SHARED = 0.5                    # named ponds: part of the smaller group's songs two groups must share to become one pond
KEEP = 0.2                      # named ponds: part of the joined ponds a song must be in to belong
NAMED = 0.25                    # part of a loop's plays a pond needs to give it its name

LOG_FACT = [0.0, 0.0]


def log_factorial(k):
    while len(LOG_FACT) <= k:
        LOG_FACT.append(LOG_FACT[-1] + math.log(len(LOG_FACT)))
    return LOG_FACT[k]


def log_tail(k, lam):
    """ln P(X >= k) for a Poisson variable with mean lam."""
    if k <= 0:
        return 0.0
    first = -lam + k * math.log(lam) - log_factorial(k)
    total, term, i = 1.0, 1.0, k
    while term > 1e-12 * total or i < lam:
        i += 1
        term *= lam / i
        total += term
    return min(0.0, first + math.log(total))


class History:
    """Plays in time order as song numbers, with day (starting at 4:00 UTC) and session of each play."""

    def __init__(self, rows):
        self.names, self.album, self.uts, self.song = [], [], [], []
        ids, spelled, last = {}, {}, None
        for uts, artist, track, album in rows:
            key = spelled.get((artist, track)) or spelled.setdefault((artist, track), track_key(artist, track))
            if key not in ids:
                ids[key] = len(self.names)
                self.names.append((artist, track))
                self.album.append((artist_key(artist), normalize(album or "")))
            k = ids[key]
            if last and last[1] == k and uts - last[0] < 30:      # the same play sent twice
                continue
            self.uts.append(uts)
            self.song.append(k)
            last = (uts, k)
        self.day = [(u - 4 * 3600) // 86400 for u in self.uts]
        self.session, self.start = [], []                          # session of each play; first play of each session
        for i, u in enumerate(self.uts):
            if i == 0 or u - self.uts[i - 1] > PAUSE:
                self.start.append(i)
            self.session.append(len(self.start) - 1)

    def span(self, first, last):
        """Index range of the plays from day first to day last, both included."""
        return bisect_left(self.day, first), bisect_left(self.day, last + 1)

    def reshuffled(self, rng):
        """The same times with the songs of whole sessions in a new order inside 2-year blocks: albums stay, loops go."""
        blocks, out = defaultdict(list), []
        for i, u in enumerate(self.uts):
            b = (u - self.uts[0]) // (2 * 365 * 86400)
            if not blocks[b] or self.session[i] != self.session[i - 1]:
                blocks[b].append([])
            blocks[b][-1].append(self.song[i])
        for b in sorted(blocks):
            rng.shuffle(blocks[b])
            out += [k for part in blocks[b] for k in part]
        return out


def find_streaks(h, song):
    """[(seed's length, first play, end of the seed, ends of the laps, songs)]: every seed that finds LAPS laps. The songs
    are the seed's songs that come back in at least two laps. Ends are the index after the last play."""
    where, out, n = defaultdict(list), [], len(song)
    for i, k in enumerate(song):
        where[k].append(i)
    for size in BLOCKS:
        for i in range(0, n - size, max(1, size // 12)):
            seed, ends, laps = Counter(song[i:i + size]), [i + size], []
            hits, have = [], i + size                              # later plays of the seed's songs, up to play "have"
            while len(laps) < LAPS:
                limit = min(n, (ends[-2] if len(ends) > 2 else ends[0]) + PACE * size)
                if limit > have:
                    new = [(p, k) for k in seed for p in where[k][bisect_left(where[k], have):bisect_left(where[k], limit)]]
                    hits, have = [x for x in hits if x[0] >= ends[-1]] + sorted(new), limit
                lap = find_lap(hits, seed, size, ends[-1], limit)
                if not lap:
                    break
                laps.append(lap[1])
                ends.append(lap[0])
            if len(laps) == LAPS and not silent(h, i, ends):
                often = Counter(k for songs in laps for k in songs)
                songs = frozenset(k for k, c in often.items() if c >= 2)
                if songs:
                    out.append((size, i, ends[0], ends[1:], songs))
    return sorted(out, key=lambda x: (x[1], x[0]))


def find_lap(hits, seed, size, start, limit):
    """(end, songs) of the first block from play "start" on in which enough of the seed comes back, or None."""
    count, back, first, longest = Counter(), 0, 0, size * 3 // 2
    first = bisect_left(hits, (start, -1))
    for e in range(first, len(hits)):
        p, k = hits[e]
        if p >= limit:
            return None
        back += count[k] < seed[k]
        count[k] += 1
        while hits[first][0] <= p - longest:
            q = hits[first][1]
            back -= count[q] <= seed[q]
            count[q] -= 1
            first += 1
        if 100 * back >= BACK * size:
            while True:                                            # leave out what isn't needed at the front
                q = hits[first][1]
                if count[q] <= seed[q]:
                    if 100 * (back - 1) < BACK * size:
                        break
                    back -= 1
                count[q] -= 1
                first += 1
            return p + 1, {q for q, c in count.items() if c}
    return None


def usual_gap(h, ends):
    """Seconds between two laps: the median, at least a day."""
    gaps = sorted(h.uts[b - 1] - h.uts[a - 1] for a, b in zip(ends, ends[1:]))
    return max(86400, (gaps[(len(gaps) - 1) // 2] + gaps[len(gaps) // 2]) / 2)


def silent(h, first, ends):
    longest = SILENCE * usual_gap(h, ends)
    return any(h.uts[j] - h.uts[j - 1] > longest for j in range(first + 1, ends[-1]))


def find_loops(h, song):
    """Streaks joined to loops: dicts with the first play, the end, the end of the first fourth lap (noticed) and songs."""
    live, loops = [], []
    for size, a, seed_end, ends, songs in find_streaks(h, song):
        live = [x for x in live if x["end"] > a]
        near = [x for x in live if len(songs & x["now"]) >= SAME * min(len(songs), len(x["now"]))]
        if near:
            x = near[0]
            for y in near[1:]:                                     # a streak can join two loops
                x["songs"] |= y["songs"]
                x["first"], x["end"] = min(x["first"], y["first"]), max(x["end"], y["end"])
                x["noticed"], x["open"] = min(x["noticed"], y["noticed"]), x["open"] or y["open"]
                live.remove(y)
                loops.remove(y)
        else:
            start = next(i for i in range(a, seed_end) if song[i] in songs)
            x = dict(first=start, end=0, noticed=ends[-1], songs=set(), open=False)
            live.append(x)
            loops.append(x)
        x["end"], x["noticed"] = max(x["end"], ends[-1]), min(x["noticed"], ends[-1])
        x["songs"] |= songs
        x["now"] = songs
        x["open"] |= (len(song) <= ends[-2] + PACE * size          # the next lap could still come in time
                      and h.uts[-1] - h.uts[ends[-1] - 1] <= SILENCE * usual_gap(h, [seed_end] + ends))
    return sorted(loops, key=lambda x: (x["first"], x["end"]))


def learn_ponds(h, history=False):
    """[(day, {song: songs whose pond it is in})]: the ponds as they could be known on that day, itself included. Only the
    newest, or one for every half year (history)."""
    out, pairs, frequent = [], Counter(), set()
    days_of, near = Counter(), Counter()                           # days a song was played; how much of them NEAR covers
    active, i, due = 0, 0, h.day[0] + YEAR

    def snapshot():
        partners = defaultdict(list)
        for p, q in frequent:
            partners[p].append(q)
            partners[q].append(p)
        member = defaultdict(list)
        for s, qs in partners.items():
            if len(qs) < SIZE - 1:
                continue
            bar = math.log(FDR * len(qs) / len(days_of))           # no member can be above this
            cand = []
            for q in qs:
                v = pairs[(s, q) if s < q else (q, s)]
                lam = days_of[q] * near[s] / active
                if -lam + v * math.log(lam) - log_factorial(v) <= bar:
                    cand.append((log_tail(v, lam), q))
            cand.sort()
            size = max((r for r, (p, _) in enumerate(cand, 1) if p <= math.log(FDR * r / len(days_of))), default=0)
            if size >= SIZE - 1:
                member[s].append(s)
                for _, q in cand[:size]:
                    member[q].append(s)
        return dict(member)

    while i < len(h.song):
        d, j = h.day[i], i
        while j < len(h.song) and h.day[j] == d:
            j += 1
        while d >= due:
            if history or due + RELEARN > h.day[-1]:
                out.append((due, snapshot()))
            due += RELEARN
        seen = set()
        for x in range(i, j):
            for y in range(x + 1, min(j, x + NEAR + 1)):
                if h.session[y] != h.session[x]:
                    break
                if h.song[x] != h.song[y]:
                    seen.add((min(h.song[x], h.song[y]), max(h.song[x], h.song[y])))
        for pq in seen:
            pairs[pq] += 1
            if pairs[pq] == 2:
                frequent.add(pq)
        active += 1
        for k in set(h.song[i:j]):
            days_of[k] += 1
            near[k] += min(1.0, 2 * NEAR / (j - i))
        i = j
    return out


def inside(h, loops):
    """Percent of all plays that lie inside a loop."""
    covered = set()
    for x in loops:
        covered.update(range(x["first"], x["end"]))
    return 100 * len(covered) / len(h.song)


def merge_ponds(member):
    """[(founder song, songs)]: every pond once. From the largest song pond down, each joins the founder it shares most with (at
    least SHARED of its songs) or founds a new one. Then the ponds themselves are compared: as long as two share at least
    SHARED of the smaller one's songs, the most similar two become one, and its songs are counted again."""
    own = defaultdict(set)
    for k, ps in member.items():
        for p in ps:
            own[p].add(k)
    founders, joined, where = [], [], defaultdict(list)
    for p in sorted(own, key=lambda p: (-len(own[p]), p)):
        common = Counter(f for k in own[p] for f in where[k])
        best = min(common, key=lambda f: (-common[f], f), default=None)
        if best is not None and common[best] >= SHARED * len(own[p]):
            joined[best].append(p)
        else:
            for k in own[p]:
                where[k].append(len(founders))
            founders.append(p)
            joined.append([p])

    def songs(group):
        count = Counter(k for p in group for k in own[p])
        return {k for k, c in count.items() if c >= KEEP * len(group)}

    ponds = dict(enumerate(map(songs, joined)))

    def share(a, b):
        return len(ponds[a] & ponds[b]) / min(len(ponds[a]), len(ponds[b]))

    alike = {(a, b): x for a in ponds for b in ponds if a < b and (x := share(a, b)) >= SHARED}
    while alike:
        a, b = min(alike, key=lambda ab: (-alike[ab], ab))
        joined[a] += joined[b]
        ponds[a] = songs(joined[a])
        del ponds[b]
        alike = {ab: x for ab, x in alike.items() if not {a, b} & set(ab)}
        for c in ponds:
            if c != a and (x := share(a, c)) >= SHARED:
                alike[min(a, c), max(a, c)] = x
    return [(founders[i], ponds[i]) for i in sorted(ponds)]


def ponds_of(named, plays):
    """Names of the one or two ponds a loop's plays ({song: plays}) mostly come from; [] if no pond knows them yet."""
    out, left, total = [], dict(plays), sum(plays.values())
    for _ in range(2):
        share, name, songs = max(((sum(c for k, c in left.items() if k in s), n, s) for n, s in named),
                                 key=lambda x: (x[0], x[1]), default=(0, "", set()))
        if not share or share < NAMED * total:
            break
        out.append(name)
        left = {k: c for k, c in left.items() if k not in songs}
    return out


def label(h, songs, a, b):
    """album: 80 % of the songs from one album; playlist: 90 % of the songs are followed by their usual next one;
    pool: anything else. Only a description; all three count."""
    if max(Counter(h.album[k] for k in songs if h.album[k][1]).values(), default=0) >= 0.8 * len(songs):
        return "album"
    at, nxt = [i for i in range(a, b) if h.song[i] in songs], defaultdict(Counter)
    for i, j in zip(at, at[1:]):
        if h.session[i] == h.session[j] and h.song[i] != h.song[j]:
            nxt[h.song[i]][h.song[j]] += 1
    known = [c for c in nxt.values() if sum(c.values()) >= 3]
    total = sum(sum(c.values()) for c in known)
    return "playlist" if total >= 10 and sum(max(c.values()) for c in known) >= 0.9 * total else "pool"


def report(h, loops, named):
    """What goes into loops.json."""
    iso, out = (lambda i: date.fromordinal(719163 + h.day[i]).isoformat()), []
    for x in loops:
        a, b = x["first"], x["end"]
        plays = Counter(k for k in h.song[a:b] if k in x["songs"])
        out.append(dict(started=iso(a), ended=None if x["open"] else iso(b - 1), noticed=iso(x["noticed"] - 1),
                        label=label(h, x["songs"], a, b), ponds=ponds_of(named, plays), plays=sum(plays.values()),
                        share=round(100 * sum(plays.values()) / (b - a)),
                        songs=[dict(artist=h.names[k][0], track=h.names[k][1], plays=c)
                               for k, c in sorted(plays.items(), key=lambda z: (-z[1], h.names[z[0]]))]))
    return dict(loops=out, ponds=[dict(name=n, songs=[dict(artist=h.names[k][0], track=h.names[k][1])
                                                      for k in sorted(songs, key=lambda k: h.names[k])]) for n, songs in named])


def main():
    ap = argparse.ArgumentParser(description="Find loops in a listening history.")
    ap.add_argument("--test", action="store_true", help="only count the loops left in reshuffled histories")
    ap.add_argument("--list", action="store_true", help="print every loop")
    ap.add_argument("--user", help="another listener's library (Output/users/NAME)")
    args = ap.parse_args()
    home = library(args.user)

    con = sqlite3.connect(f"file:{home / 'scrobbles.db'}?mode=ro", uri=True)
    h = History(con.execute("SELECT uts, artist, track, album FROM scrobbles ORDER BY uts, artist, track"))
    con.close()
    if not h.song:
        sys.exit("The history is empty.")
    years = max(1.0, (h.day[-1] - h.day[0]) / 365.25)
    if args.test:
        rng = random.Random(9)
        for run in range(3):
            song = h.reshuffled(rng)
            loops = [x for x in find_loops(h, song) if h.session[x["first"]] != h.session[x["end"] - 1]]
            print(f"reshuffled {run + 1}: {len(loops) / years:.2f} loops a year, {inside(h, loops):.1f} % of the plays")
        return
    loops, ponds = find_loops(h, h.song), learn_ponds(h)
    ponds, store = merge_ponds(ponds[-1][1]) if ponds else [], pond_names.load(home)
    before = sum(len(x["before"]) for x in store)
    named = [(name, songs) for name, (_, songs) in zip(pond_names.give_names(h, ponds, store, pond_names.Music(home, args.user)), ponds)]
    pond_names.save(home, store)
    renamed = sum(len(x["before"]) for x in store) - before

    out = report(h, loops, named)
    path = home / "work" / "loops.json"
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(out, ensure_ascii=False, indent=1), encoding="utf-8")
    out = out["loops"]

    print(f"{len(h.song)} plays, {len(out)} loops ({len(out) / years:.1f} a year) with {inside(h, loops):.0f} % of the plays: "
          + ", ".join(f"{n} {k}" for k, n in Counter(x["label"] for x in out).most_common()))
    print(f"{len(named)} named ponds, {renamed} renamed; loops with one pond {sum(len(x['ponds']) == 1 for x in out)}, "
          f"two {sum(len(x['ponds']) == 2 for x in out)}, none {sum(not x['ponds'] for x in out)}")
    if args.list:
        for x in out:
            top = Counter()
            for s in x["songs"]:
                top[s["artist"]] += s["plays"]
            print(f"  {x['started']} to {x['ended'] or 'today':10s} (noticed {x['noticed']})  {x['label']:8s} {len(x['songs']):3d} songs {x['plays']:5d} plays, {x['share']:3d} %  "
                  + (" + ".join(x["ponds"]) or "(no pond)") + ": " + ", ".join(a for a, _ in top.most_common(3)))
    print(f"-> {path}")


if __name__ == "__main__":
    main()
