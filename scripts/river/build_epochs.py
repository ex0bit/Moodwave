"""The River's readings (rendering-spec §2): hills of music with identities over time, streams, splits, settledness.

Input:  Output/scrobbles.db (history) and a scored baseline (V-E-T per track).
        Output/work/loops.json, if it is there: the song ponds (named groups of songs) for the step down (§2.11).
Output: Output/river/epochs_<baseline>.json and Output/river/river.html (the River, data embedded; personal, git-ignored).

  python3 scripts/river/build_epochs.py [--baseline NAME] [--user NAME]     (NAME: Output/users/NAME/)
"""
import argparse, bisect, csv, json, math, re, sqlite3, sys, pathlib
from collections import Counter, defaultdict
try:                                   # numpy makes the River's landscapes about 4x faster; without it the same math
    import numpy as np                 # runs in plain Python (identical results, just slower)
except ImportError:
    np = None
from datetime import datetime, timezone, timedelta
sys.path[:0] = [str(p) for p in pathlib.Path(__file__).resolve().parents[1].iterdir() if p.is_dir()]  # scripts/*
from moodwave_paths import library, newest_baseline
from norm_v1 import artist_key, normalize, track_key
from currents import first_play, name_currents, too_close

ap = argparse.ArgumentParser()
ap.add_argument("--baseline", help="default: the one in baselines/current.txt, else the newest")
ap.add_argument("--user", help="another listener's library (Output/users/NAME/)")
args = ap.parse_args()
HOME = library(args.user)
args.baseline = args.baseline or newest_baseline(HOME)

EPS = 1e-6
SEP = re.compile(r",\s+|\s+&\s+|\s+x\s+|\s+(?:feat\.?|ft\.?|featuring|with|vs\.?)\s+", re.I)

# albums (artist + album as listened; plays without an album fall back to the artist), named in the hover
STRANDS, STRAND_IX = [], {}


def strand_id(artist, album):
    key = (artist_key(artist), normalize(album) if album else "")
    if key not in STRAND_IX:
        STRAND_IX[key] = len(STRANDS)
        STRANDS.append(f"{artist} — {album}" if album else f"{artist} (no album)")
    return STRAND_IX[key]


# ---- scored tracks
tracks = {}
for r in csv.DictReader(open(HOME / "baselines" / args.baseline / "track_vectors_merged.csv", encoding="utf-8")):
    tracks[r["track_key"]] = (float(r["v"]), float(r["e"]), float(r["t"]))


def lookup(artist, track):
    s = tracks.get(track_key(artist, track))
    return s if s is not None else tracks.get(track_key(SEP.split(artist)[0], track))


con = sqlite3.connect(f"file:{HOME / 'scrobbles.db'}?mode=ro", uri=True)
plays = con.execute("SELECT uts, artist, track, album FROM scrobbles ORDER BY uts, artist, track").fetchall()   # as the C# store
con.close()


# ---- every play with its place in the cube and the album it was played from; unscored plays (0/0/0) are left out
events, missing = [], 0        # (uts, (v, e, t), strand, song)
SONGS, SONG_KEYS, SONG_IX, SONG_PLAYS, SCORED = [], [], {}, Counter(), set()    # songs by track key: [artist, track] as first played
for uts, artist, track, alb in plays:
    song = SONG_IX.setdefault(track_key(artist, track), len(SONGS))
    if song == len(SONGS):
        SONGS.append([artist, track]); SONG_KEYS.append(track_key(artist, track))
    SONG_PLAYS[song] += 1
    s = lookup(artist, track)
    if s is None:
        missing += 1; continue
    sid = strand_id(artist, alb)
    if math.sqrt(s[0] * s[0] + s[1] * s[1] + s[2] * s[2]) > EPS:
        events.append((uts, s, sid, song))
        SCORED.add(song)


TOO_CLOSE = too_close([p[0] for p in plays])


def month_key(uts):
    d = datetime.fromtimestamp(uts, timezone.utc)
    return f"{d.year:04d}-{d.month:02d}"


CELL_ALBUMS = 6                 # top albums named per hill
TOP_SONGS, POND_SONGS = 5, 10   # songs named per hill and per pond
POND_MIN, POND_SHARE = 3, 0.05  # a pond shows in a hill from so many plays and this share of the hill's plays

# ---- song ponds and loops (docs/loops-and-ponds.md), found by scripts/loops/
PONDS, SONG_PONDS = [], defaultdict(list)          # (name, songs); song -> ponds
LOOPS, SONG_LOOPS = [], defaultdict(list)          # (loop, songs); song -> (loop, first second, end)
pond_file = HOME / "work" / "loops.json"
if pond_file.exists():
    found = json.loads(pond_file.read_text(encoding="utf-8"))
    ids_of = lambda songs: sorted({SONG_IX[k] for k in (track_key(x["artist"], x["track"]) for x in songs) if k in SONG_IX})
    day_start = lambda iso: int(datetime.fromisoformat(iso).replace(tzinfo=timezone.utc).timestamp()) + 4 * 3600   # days start at 4:00
    for x in found.get("loops", []):
        ids = ids_of(x["songs"])
        for k in ids:
            SONG_LOOPS[k].append((len(LOOPS), day_start(x["started"]), day_start(x["ended"]) + 86400 if x["ended"] else math.inf))
        LOOPS.append((x, ids))
    for p in found.get("ponds", []):
        ids = ids_of(p["songs"])
        for x in ids:
            SONG_PONDS[x].append(len(PONDS))
        PONDS.append((p["name"], ids))


def _d2(a, b):
    return (a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2 + (a[2] - b[2]) ** 2


def ks_dist(ta, tb):
    """Kolmogorov-Smirnov distance between two sets of play times: 0 = fully interleaved, 1 = one after the other."""
    ta, tb = sorted(ta), sorted(tb)
    return max(abs(bisect.bisect_right(ta, t) / len(ta) - bisect.bisect_right(tb, t) / len(tb)) for t in ta + tb)


# ---- the 512 sectors: 8 bins of 0.25 per axis (index 0..7 from -1 to +1), sector = 64·iV + 8·iE + iT. Inside its
# octant a sector has a step per axis from 1 (next to zero) to 4 (at the edge); the sum of the three steps sets the
# name tier: 3-4 inner (the middle sector and its three neighbours), 11-12 outer (the corner and its three
# neighbours), else core (rendering-spec §1).
NAMES = {   # octant bits V,E,T (1 = positive): (inner, core, outer)
    "000": ("Hazy Nostalgia", "Melancholic Nostalgia", "Sorrowful Nostalgia"),
    "001": ("Enter The Void", "The Deep Void", "Beyond The Void"),
    "010": ("Calm Catharsis", "Defiant Catharsis", "Relentless Catharsis"),
    "011": ("Mellow Friction", "Anxious Friction", "Frantic Friction"),
    "100": ("Vivid Serenity", "Cozy Serenity", "Velvet Serenity"),
    "101": ("Bittersweet Euphoria", "Dreamy Euphoria", "Hypnotic Euphoria"),
    "110": ("Cautious Adrenaline", "Candid Adrenaline", "Pure Adrenaline"),
    "111": ("Reluctant Triumph", "Resonant Triumph", "Anthemic Triumph"),
}


def sector(s_):
    b = [min(7, max(0, int((x + 1.0) / 0.25))) for x in s_]
    return b[0] * 64 + b[1] * 8 + b[2]


def sector_idx(q):
    return (q // 64, q // 8 % 8, q % 8)


def sector_name(q):
    idx = sector_idx(q)
    bits = "".join("1" if i >= 4 else "0" for i in idx)
    steps = sum(i - 3 if i >= 4 else 4 - i for i in idx)
    return NAMES[bits][0 if steps <= 4 else 2 if steps >= 11 else 1]


# continuous calendar: empty months stay in the series
first = datetime.fromtimestamp(plays[0][0], timezone.utc); last = datetime.fromtimestamp(plays[-1][0], timezone.utc)
months, y, m = [], first.year, first.month
while (y, m) <= (last.year, last.month):
    months.append(f"{y:04d}-{m:02d}"); m += 1
    if m == 13: y, m = y + 1, 1

KS_FULL, KS_NONE = 0.3, 0.6   # splits: full strength up to 0.3 (interleaved plays), none from 0.6 (one after the other)
UT_ = [e[0] for e in events]


def window(t0, t1):
    return events[bisect.bisect_left(UT_, t0):bisect.bisect_left(UT_, t1)]


# ---- settledness (rendering-spec §2.5): river or lake, measured against the listener's own past. Per play: does the
# track come back within 30 days of its last play (repeat), is it played for the first time ever (new; any artist),
# or does it return after a year or more (back)? Per month the three shares are ranked against the same shares of the
# 24 months BEFORE it (only months with at least 100 plays count), so a month is never part of its own baseline and
# its verdict never changes when later data arrives. Score 0..1:
# 0.4 x rank(repeat) + 0.4 x (1 - rank(new)) + 0.2 x (1 - rank(back)). Needs 12 months of baseline, else null.
SETTLE_DAYS_REP, SETTLE_DAYS_BACK = 30, 365
flags_m = defaultdict(Counter)
_last = {}
for uts, artist, track, alb in plays:
    tk = track_key(artist, track)
    c_ = flags_m[month_key(uts)]
    if tk not in _last:
        f = "new"
    elif uts - _last[tk] >= SETTLE_DAYS_BACK * 86400:
        f = "back"
    elif uts - _last[tk] < SETTLE_DAYS_REP * 86400:
        f = "rep"
    else:
        f = None
    c_["n"] += 1
    if f: c_[f] += 1
    _last[tk] = uts


def settle(series, flags, win, min_plays, min_base):
    shares = []
    for ep in series:
        c_ = flags.get(ep["id"], Counter()); n = c_["n"]
        shares.append({k: c_[k] / n for k in ("rep", "new", "back")} if n >= min_plays else None)
    def rank(x, vals):
        return (sum(1 for v in vals if v < x) + 0.5 * sum(1 for v in vals if v == x)) / len(vals)
    for i, ep in enumerate(series):
        sh = shares[i]
        if sh is None:
            continue
        base = [b for b in shares[max(0, i - win):i] if b]
        out = {k: round(v, 3) for k, v in sh.items()}
        if len(base) >= min_base:
            out["score"] = round(0.4 * rank(sh["rep"], [b["rep"] for b in base]) + 0.4 * (1 - rank(sh["new"], [b["new"] for b in base]))
                                 + 0.2 * (1 - rank(sh["back"], [b["back"] for b in base])), 3)
        else:
            out["score"] = None
        ep["settle"] = out


month_out = [{"id": k} for k in months]
settle(month_out, flags_m, 24, 100, 12)

# ================= River v2 (rendering-spec §2, 7 Dec 2026): fine steps, music hills, identities =================
# Every 2 days a 2-week window is read (widened to 21 / 28 days when it has fewer than 140 scored plays; still fewer =
# a pause); the monthly series reads 6 weeks every 7 days (SERIES below). In each window the music is smoothed into a landscape over the cube (each play a small
# Gaussian cloud; width from the window's own spread: mean SD x n^(-1/7)). Every hilltop is a candidate; a hill
# needs HILL_MIN of the window's plays (smaller ones join the neighbour they are best connected to). Hills whose
# valley stays above MERGE of the lower summit belong to one stream; a stream's currents are its hills, each placed
# at its summit. Between streams: valley below CLEAR = clear split, below MERGE = muddy, if played at the same time.
# Identity: a hill continues if its summit stays within two smoothing widths of last step's summit, or of the home of a
# current that isn't flowing (the mean of its summits, however long ago); a visit of fewer than NEW_MIN_DAYS is folded
# into the nearest hill of its stream that stays. Streams inherit identity from their
# hills. Order (ranks): a new stream or hill is placed next to its nearest neighbour and keeps its place afterwards.
# Two series are built with the same math: the fine one (a 2-week window every 2 days) and the monthly one (4 weeks
# with a 1-week buffer on either side, so 6 weeks, every 7 days; at least 10 plays a day over the 4 core weeks).
SERIES = {"steps": dict(step_days=2, wins=(14, 21, 28), min_plays=140),
          "steps_m": dict(step_days=7, wins=(42,), min_plays=280)}
HILL_MIN, MERGE, CLEAR = 0.10, 0.33, 0.10
NEW_MIN_DAYS = 14                                 # the 2-week rule, in days (7 steps of 2 days, 2 steps of 7 days)


def landscape(W):
    """Hills and streams of one window. W: usable events. Returns (h, hills, streams, valley(i, j))."""
    U = Counter(tuple(round(x, 2) for x in e[1]) for e in W)
    pts = list(U); w = [U[q] for q in pts]; n = len(W)
    mu = [sum(U[q] * q[i] for q in pts) / n for i in range(3)]
    sd = [math.sqrt(sum(U[q] * (q[i] - mu[i]) ** 2 for q in pts) / n) for i in range(3)]
    h = max(0.05, (sum(sd) / 3) * n ** (-1 / 7)); inv = -1 / (2 * h * h)
    if np is not None:
        P = np.array(pts, dtype=float); Wt = np.array(w, dtype=float)
        def dens_many(X):                                 # density at the rows of X (numpy; same sums as one by one)
            d2 = ((X[:, None, :] - P[None, :, :]) ** 2).sum(-1)
            return np.exp(inv * d2) @ Wt
        DD = ((P[:, None, :] - P[None, :, :]) ** 2).sum(-1)
        D = (np.exp(inv * DD) @ Wt).tolist()
        Da = np.array(D)
        cand_ = np.where((Da[None, :] > Da[:, None]) & (DD <= (2 * h) ** 2), DD, np.inf)   # quick shift: nearest denser point within 2h
        best_ = cand_.argmin(1)
        parent = [int(best_[i]) if np.isfinite(cand_[i, best_[i]]) else i for i in range(len(pts))]
        T_ = np.arange(1, 20)[:, None] / 20
        def valley(a, b):
            m = dens_many(P[a] + (P[b] - P[a]) * T_).min()
            return float(m) / min(D[a], D[b])
    else:
        def dens(x):
            return sum(wk * math.exp(inv * _d2(x, q)) for q, wk in zip(pts, w))
        D = [dens(q) for q in pts]
        parent = list(range(len(pts)))
        for i, q in enumerate(pts):                   # quick shift: step to the nearest denser point within 2h
            best = None
            for j, r in enumerate(pts):
                if D[j] > D[i]:
                    dd = _d2(q, r)
                    if dd <= (2 * h) ** 2 and (best is None or dd < best[0]):
                        best = (dd, j)
            if best:
                parent[i] = best[1]
        def valley(a, b):
            qa, qb = pts[a], pts[b]
            m = min(dens([qa[k] + (qb[k] - qa[k]) * t / 20 for k in range(3)]) for t in range(1, 20))
            return m / min(D[a], D[b])
    def root(i):
        while parent[i] != i:
            i = parent[i]
        return i
    basin = defaultdict(list)
    for i in range(len(pts)):
        basin[root(i)].append(i)
    size = {m: sum(w[i] for i in idx) for m, idx in basin.items()}
    big = [m for m in basin if size[m] >= HILL_MIN * n] or [max(basin, key=lambda m: size[m])]
    for m in list(basin):                              # small hills join the big hill they are best connected to
        if m in big:
            continue
        t = max(big, key=lambda b: (valley(m, b), -_d2(pts[m], pts[b])))
        basin[t] += basin.pop(m)
    grp = {m: m for m in big}
    def g(x):
        while grp[x] != x:
            x = grp[x]
        return x
    for v, a, b in sorted(((valley(a, b), a, b) for i, a in enumerate(big) for b in big[i + 1:]), reverse=True):
        if v >= MERGE and g(a) != g(b):
            grp[g(b)] = g(a)
    of_pt = {}
    for m, idx in basin.items():
        for i in idx:
            of_pt[pts[i]] = m
    hills = {m: {"summit": pts[m], "peak": D[m], "ev": []} for m in big}
    for e in W:
        hills[of_pt[tuple(round(x, 2) for x in e[1])]]["ev"].append(e)
    streams = defaultdict(list)
    for m in big:
        streams[g(m)].append(m)
    return h, hills, list(streams.values()), valley


def step_windows(step_days, wins, min_plays):
    t = datetime.fromtimestamp(events[0][0], timezone.utc).replace(hour=0, minute=0, second=0, microsecond=0)
    end = datetime.fromtimestamp(events[-1][0], timezone.utc)
    while t <= end:
        W, days = [], wins[0]
        for days in wins:
            W = window(t.timestamp(), (t + timedelta(days=days)).timestamp())
            if len(W) >= min_plays:
                break
        yield t, days, (W if len(W) >= min_plays else None)
        t += timedelta(days=step_days)


month_score = {m["id"]: (m.get("settle") or {}).get("score") for m in month_out}
def river_series(step_days, wins, min_plays, base=None):
    """One series of readings (rendering-spec §2): hills, identities, streams, splits. base: what the 2-week series knows
    about its currents (homes, next id), so the monthly one gives them the same ids. Returns (steps, ranks, runs of the
    ponds, runs of the loops, the currents, base for the next series)."""
    new_min = max(2, round(NEW_MIN_DAYS / step_days))
    # A current is a place in the cube, for life: its home is the mean of the summits it has had.
    homes, nid = base or ([], 0)                  # homes: [end of the reading, id, home] in order
    at_home, learned, given = 0, [], set()
    raw_steps, known = [], {}                     # known: id -> {home, sum, n, summit, last (step index)}
    for si, (t, days, W) in enumerate(step_windows(step_days, wins, min_plays)):
        if W is None:
            raw_steps.append({"start": t, "days": days, "pause": True}); continue
        h, hills, streams_, valley = landscape(W)
        ends = (t + timedelta(days=days)).timestamp()
        while at_home < len(homes) and homes[at_home][0] <= ends:
            _, hid, home = homes[at_home]; at_home += 1; given.add(hid)
            known.setdefault(hid, {"summit": None, "last": None})["home"] = home
        cand = []                                 # first the hills of the reading before, then currents coming home; nearest first
        for m, H in hills.items():
            for hid, K in known.items():
                near = K["last"] == si - 1 and _d2(H["summit"], K["summit"]) <= (2 * h) ** 2
                d = _d2(H["summit"], K["summit"] if near else K["home"])
                if near or d <= (2 * h) ** 2:
                    cand.append((0 if near else 1, d, m, hid))
        cand.sort(); used_h, ids = set(), {}
        for _, _, m, hid in cand:
            if m not in ids and hid not in used_h:
                ids[m] = hid; used_h.add(hid)
        for m, H in hills.items():
            if m not in ids:
                ids[m] = nid; known[nid] = {"sum": (0.0, 0.0, 0.0), "n": 0}; nid += 1
            hid = ids[m]; K = known[hid]
            K["summit"], K["last"] = H["summit"], si
            if hid not in given:
                K["sum"] = tuple(a_ + b_ for a_, b_ in zip(K["sum"], H["summit"])); K["n"] += 1
                K["home"] = tuple(a_ / K["n"] for a_ in K["sum"]); learned.append((ends, hid, K["home"]))
        raw_steps.append({"start": t, "days": days, "n": len(W), "h": h, "hills": {ids[m]: H for m, H in hills.items()},
                          "streams": [[ids[m] for m in grp_] for grp_ in streams_], "valley": valley, "mid": {ids[m]: m for m in hills}})

    # the 2-week rule: a visit of fewer than new_min readings (a gap of up to new_min doesn't end one) folds into the
    # nearest hill of its stream that stays
    seen, stays = defaultdict(list), set()        # stays: (reading, id)
    for si, st in enumerate(raw_steps):
        for hid in st.get("hills", ()):
            seen[hid].append(si)
    for hid, at in seen.items():
        visit = []
        for si in at + [None]:
            if visit and (si is None or si - visit[-1] > new_min):
                if len(visit) >= new_min:
                    stays.update((v, hid) for v in visit)
                visit = []
            visit.append(si)
    born = {}                                     # id -> (date, summit, seconds of its plays) of the first reading that shows it
    for real in (True, False):                    # with plays that had time to play; only a current without any takes the others
        for si, st in enumerate(raw_steps):
            for grp_ in st.get("streams", ()):
                alone = not any((si, x) in stays for x in grp_)      # nothing to fold into, so its hills stay visible
                for x in grp_:
                    if x not in born and (alone or (si, x) in stays):
                        H = st["hills"][x]
                        at = sorted({e[0] for e in H["ev"] if not (real and e[0] in TOO_CLOSE)})
                        if at:
                            born[x] = (st["start"].strftime("%Y-%m-%d"), H["summit"], at)
    for si, st in enumerate(raw_steps):
        if st.get("pause"):
            continue
        for grp_ in st["streams"]:
            est = [x for x in grp_ if (si, x) in stays]
            for x in [x for x in grp_ if (si, x) not in stays]:
                if not est:
                    continue
                tgt = min(est, key=lambda y: _d2(st["hills"][x]["summit"], st["hills"][y]["summit"]))
                st["hills"][tgt]["ev"] += st["hills"].pop(x)["ev"]
                grp_.remove(x)

    # stream identities (from their hills) and ranks (a newcomer sits next to its nearest neighbour, then keeps its place)
    hill_rank, stream_rank, prev_of, sid_next = {}, {}, {}, 0
    def place(rank, key, others, near):
        if not others:
            rank[key] = float(len(rank)); return
        r0 = rank[near]; above = [rank[o] for o in others if rank[o] > r0]
        rank[key] = (r0 + min(above)) / 2 if above else r0 + 1.0
    def assign_sids():
        """Stream ids from the hills: every stream of the previous step hands its id to the stream that now holds most of
        its music (a split: the bigger side keeps it, the other side is the new stream branching off; a merge: the merged
        stream keeps the id of the bigger one). Only a stream holding none of an earlier stream's music is new."""
        nonlocal sid_next
        prev_of = {}
        for st in raw_steps:
            if st.get("pause"):
                continue
            mass = Counter()
            for i, grp_ in enumerate(st["streams"]):
                for x in grp_:
                    if x in prev_of:
                        mass[(i, prev_of[x])] += len(st["hills"][x]["ev"])
            sids, used = [None] * len(st["streams"]), set()
            for (i, k), _ in sorted(mass.items(), key=lambda kv: -kv[1]):
                if sids[i] is None and k not in used:
                    sids[i] = k; used.add(k)
            for i in range(len(sids)):
                if sids[i] is None:
                    sids[i] = f"S{sid_next}"; sid_next += 1
            st["sids"] = sids
            for i, grp_ in enumerate(st["streams"]):
                for x in grp_:
                    prev_of[x] = sids[i]
    # the 2-week rule for streams: a stream living fewer than new_min steps joins the stream it is best connected
    # to; ids are handed out again afterwards, so a folded stream never leaves a renamed one behind
    for _ in range(3):
        assign_sids()
        slife = Counter(k for st in raw_steps if not st.get("pause") for k in st["sids"])
        folded = False
        for st in raw_steps:
            if st.get("pause") or len(st["streams"]) < 2:
                continue
            keep = [i for i, k in enumerate(st["sids"]) if slife[k] >= new_min] or [max(range(len(st["streams"])), key=lambda i: sum(len(st["hills"][x]["ev"]) for x in st["streams"][i]))]
            for i in [i for i in range(len(st["streams"])) if i not in keep]:
                j = max(keep, key=lambda j: max(st["valley"](st["mid"][a_], st["mid"][b_]) for a_ in st["streams"][i] for b_ in st["streams"][j]))
                st["streams"][j] += st["streams"][i]; st["streams"][i] = []; folded = True
            st["sids"] = [k for i, k in enumerate(st["sids"]) if st["streams"][i]]
            st["streams"] = [g_ for g_ in st["streams"] if g_]
        if not folded:
            break
    assign_sids()
    for st in raw_steps:
        if st.get("pause"):
            continue
        sids = st["sids"]
        main = {sids[i]: max(grp_, key=lambda x: len(st["hills"][x]["ev"])) for i, grp_ in enumerate(st["streams"])}
        for i, grp_ in enumerate(st["streams"]):
            k = sids[i]
            if k not in stream_rank:
                others = [o for o in sids if o in stream_rank]
                near = min(others, key=lambda o: _d2(st["hills"][main[o]]["summit"], st["hills"][main[k]]["summit"])) if others else None
                place(stream_rank, k, others, near)
            for x in grp_:
                if x not in hill_rank:
                    others = [o for o in grp_ if o in hill_rank]
                    near = min(others, key=lambda o: _d2(st["hills"][o]["summit"], st["hills"][x]["summit"])) if others else None
                    place(hill_rank, x, others, near)

    steps_out, last_run, pond_at, loop_at = [], {}, defaultdict(list), defaultdict(list)    # pond -> runs [hill, first reading, [plays, ...]]
    for st in raw_steps:
        mid_t = st["start"] + timedelta(days=st["days"] / 2)
        rec = {"start": st["start"].strftime("%Y-%m-%d"), "days": st["days"]}
        if st.get("pause"):
            rec["pause"] = True; steps_out.append(rec); continue
        rec["plays"] = st["n"]; rec["settle"] = month_score.get(mid_t.strftime("%Y-%m"))
        rec["streams"], rec["hills"] = {}, {}
        for i, grp_ in enumerate(st["streams"]):
            k = st["sids"][i]; ev = [e for x in grp_ for e in st["hills"][x]["ev"]]
            if not ev:
                continue
            mainx = max(grp_, key=lambda x: len(st["hills"][x]["ev"]))
            rec["streams"][k] = [round(len(ev) / st["n"], 4), [round(v, 3) for v in st["hills"][mainx]["summit"]], sector_name(sector(st["hills"][mainx]["summit"]))]
            rec["hills"][k] = [[x, len(st["hills"][x]["ev"]), [round(v, 3) for v in st["hills"][x]["summit"]],
                                [list(a_) for a_ in Counter(e[2] for e in st["hills"][x]["ev"]).most_common(CELL_ALBUMS)],
                                [a_ for a_, _ in Counter(e[3] for e in st["hills"][x]["ev"]).most_common(TOP_SONGS)]] for x in grp_]
            for x in grp_:
                ev = st["hills"][x]["ev"]
                in_ponds = Counter(p for e in ev for p in SONG_PONDS.get(e[3], ()))
                in_loops = Counter(l for e in ev for l, t0, t1 in SONG_LOOPS.get(e[3], ()) if t0 <= e[0] < t1)
                for at, inside in ((pond_at, in_ponds), (loop_at, in_loops)):
                    for p in sorted(inside):
                        if inside[p] >= POND_MIN and inside[p] >= POND_SHARE * len(ev):
                            run = last_run.get((id(at), p, x))
                            if run and run[1] + len(run[2]) == len(steps_out):
                                run[2].append(inside[p])
                            else:
                                last_run[id(at), p, x] = run = [x, len(steps_out), [inside[p]]]
                                at[p].append(run)
        sp = {}
        ks_ = list(rec["streams"])
        for i in range(len(ks_)):
            for j in range(i + 1, len(ks_)):
                A_ = rec["hills"][ks_[i]]; B_ = rec["hills"][ks_[j]]
                v = max(st["valley"](st["mid"][a_[0]], st["mid"][b_[0]]) for a_ in A_ for b_ in B_)
                if v >= MERGE:
                    continue
                ta = [e[0] for x in A_ for e in st["hills"][x[0]]["ev"]]; tb = [e[0] for x in B_ for e in st["hills"][x[0]]["ev"]]
                tf = max(0.0, min(1.0, (KS_NONE - ks_dist(ta, tb)) / (KS_NONE - KS_FULL)))
                if tf <= 0:
                    continue
                mud = 0.0 if v < CLEAR else (v - CLEAR) / (MERGE - CLEAR)
                sp[f"{ks_[i]}|{ks_[j]}"] = [round(tf * (1.0 if mud == 0 else 0.3 + 0.7 * (1 - mud)), 3), round(v, 3), round(mud, 3)]
        if sp:
            rec["splits"] = sp
        steps_out.append(rec)
    alive = {x for rec in steps_out for lst in rec.get("hills", {}).values() for x in (c[0] for c in lst)}
    ranks_out = {"h": {str(k): round(v, 6) for k, v in hill_rank.items()}, "s": {k: round(v, 6) for k, v in stream_rank.items()}}
    songs = defaultdict(Counter)                  # id -> its plays per song, a play counting in every reading that holds it
    for st in raw_steps:
        for x, H in st.get("hills", {}).items():
            songs[x].update(e[3] for e in H["ev"])
    currents = {x: (*born[x], songs[x]) for x in sorted(alive)}
    return steps_out, ranks_out, pond_at, loop_at, currents, (learned, nid)


series_out = {"steps": river_series(**SERIES["steps"])}
series_out["steps_m"] = river_series(**SERIES["steps_m"], base=series_out["steps"][5])
steps_out, ranks_out, pond_at, loop_at = series_out["steps"][:4]
# every current's hash, for life (currents.json, §2.3)
store = HOME / "currents.json"
CURRENTS, stored = name_currents({**series_out["steps_m"][4], **series_out["steps"][4]}, SONG_KEYS,
                                 json.loads(store.read_text(encoding="utf-8")) if store.exists() else [])

used = {al[0] for so, *_ in series_out.values() for st in so for lst in st.get("hills", {}).values() for c in lst for al in c[3]}
strand_tab = {str(i): [STRANDS[i]] for i in sorted(used)}   # names only: no per-album scores in the page

# the step down (§2.11): current -> its songs -> their ponds -> a pond's songs and where it flows
top_of = [sorted(ids, key=lambda x: (-SONG_PLAYS[x], x))[:POND_SONGS] for _, ids in PONDS]
shown = {x for so, *_ in series_out.values() for st in so for lst in st.get("hills", {}).values() for c in lst for x in c[4]}
top_loop = [[k for k in (SONG_IX[track_key(s["artist"], s["track"])] for s in x["songs"])][:POND_SONGS] for x, _ in LOOPS]   # most played in it first
shown = shown.union(*top_loop)
by_second = {}
for e in events:
    by_second.setdefault(e[0], e[3])
first_song = {h: by_second.get(first_play(h)) for h in CURRENTS.values()}    # the song a current began with: its hash holds the second
songs_tab = {str(x): SONGS[x] for x in sorted(shown.union(*top_of, {x for x in first_song.values() if x is not None}))}
song_ponds = {str(x): SONG_PONDS[x] for x in sorted(shown) if x in SONG_PONDS}
ponds_tab = [[name, len(ids), sum(x in SCORED for x in ids), top_of[i], pond_at.get(i, []), series_out["steps_m"][2].get(i, [])] for i, (name, ids) in enumerate(PONDS)]
pond_ix = {name: i for i, (name, _) in enumerate(PONDS)}
loops_tab = [[x["started"], x["ended"], x["label"], len(ids), x["share"], [pond_ix[n] for n in x["ponds"]], top_loop[i], loop_at.get(i, []),
              series_out["steps_m"][3].get(i, [])] for i, (x, ids) in enumerate(LOOPS)]

out = HOME / "river" / f"epochs_{args.baseline}.json"
out.parent.mkdir(parents=True, exist_ok=True)
meta = {"names": NAMES, "baseline": args.baseline, "built": datetime.now(timezone.utc).isoformat(timespec="minutes"), "plays": len(plays),
        "unmatched_plays": missing}
out.write_text(json.dumps({"meta": meta, "albums": strand_tab, "steps": steps_out, "ranks": ranks_out,
                           "steps_m": series_out["steps_m"][0], "ranks_m": series_out["steps_m"][1],
                           "songs": songs_tab, "song_ponds": song_ponds, "ponds": ponds_tab, "loops": loops_tab,
                           "currents": {str(k): [h, first_song[h], first_play(h)] for k, h in sorted(CURRENTS.items())}}, separators=(",", ":"), ensure_ascii=False), encoding="utf-8")
part = store.with_name(store.name + ".part")
part.write_text(json.dumps(stored, ensure_ascii=False, indent=1), encoding="utf-8"); part.replace(store)
page = HOME / "river" / "river.html"
tpl = (pathlib.Path(__file__).parent / "river.html").read_text(encoding="utf-8")
page.write_text(tpl.replace("/*__DATA__*/null", out.read_text(encoding="utf-8")), encoding="utf-8")

print(f"{len(plays):,} plays ({missing:,} without a score), " + ", ".join(f"{k}: {len(v[0])} readings" for k, v in series_out.items()))
print(f"-> {out}\n-> {page}")
