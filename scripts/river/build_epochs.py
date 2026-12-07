"""Epoch layer for the River and the Splash (parametrics §3-§7): replay the whole history through the engine and
freeze one snapshot per calendar month and per ISO week.

Input:  Output/scrobbles.db (history) and a scored baseline (per-track V-E-T and source per axis, e.g. product_v0.6d_ov).
Output: Output/river/epochs_<baseline>.json and Output/river/river.html (the River, data embedded; personal, git-ignored).

Replay, per play in time order (UTS only):
  decay   all accumulators by 2^(-dt / half-life) for the horizons 3d (1.5 d), 2w (7 d), 3m (45 d)       Eq. 7-8
  angle   against the short centroid *before* the play, in the subspace of axes with a source; skipped for the
          same scoring signature with a different track (album / artist runs), with < 2 axes, or without a
          coherent prior centroid; weight w * f (f: track 1.0, album 0.75, artist 0.5)                    Eq. 11-13
  add     w * u to the centroids (u = direction, w = min(1, |s|))                                        Eq. 9-10
  state   SEV per horizon, drift Ω (2w vs 3m), ratio ΔSEV, gates, state machine with memory               Eq. 14-17, §5
Snapshot per epoch (§7): plays, usable plays, source levels, mean raw vector, archetype shares (Eq. 18-19),
RMS angle inside the epoch and its support, share of plays per state, state at the end, evidence flag.
All thresholds are the spec's starting hypotheses.

  python3 scripts/river/build_epochs.py [--baseline product_v0.6d_ov]
"""
import argparse, bisect, csv, json, math, re, sqlite3, sys, pathlib
from collections import Counter, defaultdict
try:                                   # numpy makes the River's landscapes about 4x faster; without it the same math
    import numpy as np                 # runs in plain Python (identical results, just slower)
except ImportError:
    np = None
from datetime import datetime, timezone, timedelta
sys.path[:0] = [str(p) for p in pathlib.Path(__file__).resolve().parents[1].iterdir() if p.is_dir()]  # scripts/*
from moodwave_paths import BASELINES, LEXICON, OUTPUT, SCROBBLES_DB
from norm_v1 import artist_key, normalize, track_key

ap = argparse.ArgumentParser()
ap.add_argument("--baseline", default="product_v0.6d_ov")
ap.add_argument("--min-month", type=int, default=10, help="usable plays a month needs to count as supported")
ap.add_argument("--valence-deadzone", type=float, default=0.05,
                help="INTERIM, remove before release: plays with |V| below this count as neutral, not bright or dark "
                     "(engine valence is unreliable until crowd ratings exist; rendering-spec §1)")
ap.add_argument("--min-week", type=int, default=70, help="usable plays a week needs to count as supported (10 a day)")
args = ap.parse_args()

EPS = 1e-6
DAY = 86400.0
HALF = {"3d": 1.5 * DAY, "2w": 7 * DAY, "3m": 45 * DAY}
KAPPA, DELTA = 0.08, 0.02
F_LEVEL = {"track": 1.0, "album_blend": 1.0, "album": 0.75, "artist": 0.5, "override": 0.75}
NEUTRAL_R, ETA = 0.15, 0.15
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
for r in csv.DictReader(open(BASELINES / args.baseline / "track_vectors_merged.csv", encoding="utf-8")):
    lv = []
    for a in "vet":
        base = r[f"src_{a}"].split("+")[0]
        level = "override" if base.startswith("override") else base.split("_", 1)[-1] if "_" in base else base
        lv.append(level)
    tracks[r["track_key"]] = ((float(r["v"]), float(r["e"]), float(r["t"])), tuple(lv), r["dominant_album"], artist_key(r["artist"]))


def lookup(artist, track):
    k = track_key(artist, track)
    if k in tracks:
        return k, tracks[k]
    first = SEP.split(artist)[0]
    k2 = track_key(first, track)
    return (k2, tracks[k2]) if k2 in tracks else (k, None)


con = sqlite3.connect(f"file:{SCROBBLES_DB}?mode=ro", uri=True)
plays = con.execute("SELECT uts, artist, track, album FROM scrobbles ORDER BY uts, artist, track").fetchall()   # as the C# store
con.close()


def norm3(x):
    return math.sqrt(x[0] * x[0] + x[1] * x[1] + x[2] * x[2])


def angle(a, b):
    na, nb = norm3(a), norm3(b)
    c = (a[0] * b[0] + a[1] * b[1] + a[2] * b[2]) / (na * nb)
    return math.acos(max(-1.0, min(1.0, c)))


ARCH = ["MN", "DV", "AC", "AF", "CC", "DE", "PA", "AT"]   # octants in (V,E,T) bit order 000..111 (rendering-spec §1)


def arch_of(s):
    """The one archetype a play counts for: its octant by the signs of V, E, T (rendering-spec §1), or "N" (neutral)
    below the neutral cutoff (§6) or, interim, inside the valence dead zone."""
    if norm3(s) < NEUTRAL_R or abs(s[0]) < args.valence_deadzone:
        return "N"
    return ARCH[(4 if s[0] >= 0 else 0) + (2 if s[1] >= 0 else 0) + (1 if s[2] >= 0 else 0)]


def arch_shares(s):
    p = [max(0.0, min(1.0, 0.5 + x / (2 * ETA))) for x in s]
    out = []
    for b in range(8):
        bv, be, bt = (b >> 2) & 1, (b >> 1) & 1, b & 1
        out.append((p[0] if bv else 1 - p[0]) * (p[1] if be else 1 - p[1]) * (p[2] if bt else 1 - p[2]))
    return out


# ---- replay
S = {h: [0.0, 0.0, 0.0] for h in HALF}
N = {h: 0.0 for h in HALF}
A = {h: 0.0 for h in HALF}; B = {h: 0.0 for h in HALF}; M = {h: 0.0 for h in HALF}; K = {h: 0.0 for h in HALF}
state, prev_t, prev_sig, prev_track = "neutral", None, None, None
events = []   # (uts, s or None, levels, theta, wtheta, state)
missing = 0


def sev(h):
    if M[h] <= EPS:
        return None
    return math.sqrt(B[h] / M[h]) * (1 - math.exp(-KAPPA * K[h]))


def centroid(h):
    return [x / N[h] for x in S[h]] if N[h] > EPS else None


def evaluate(cur):
    c3, c2, cm = centroid("3d"), centroid("2w"), centroid("3m")
    r3 = norm3(c3) if c3 else 0.0
    ok_dirs = c2 is not None and cm is not None and norm3(c2) >= 0.10 and norm3(cm) >= 0.10
    s2, sm = sev("2w"), sev("3m")
    valid = ok_dirs and s2 is not None and sm is not None and K["2w"] >= 12 and K["3m"] >= 18
    if not valid:
        return "neutral"
    omega = angle(c2, cm)
    ratio = s2 / (sm + DELTA)
    frac_in = ratio >= 1.70 or omega >= 0.60
    rig_in = ratio <= 0.45 and omega <= 0.40
    if cur == "neutral":
        if not (K["2w"] >= 14 and K["3m"] >= 20 and N["2w"] >= 12 and r3 >= 0.15):
            return "neutral"
        return "fractionation" if frac_in else "rigidity" if rig_in else "fluid"
    if cur == "fractionation":
        if ratio <= 1.65 and omega <= 0.55:
            return "rigidity" if rig_in else "fluid"
        return "fractionation"
    if cur == "rigidity":
        if ratio >= 0.50 or omega >= 0.45:
            return "fractionation" if frac_in else "fluid"
        return "rigidity"
    return "fractionation" if frac_in else "rigidity" if rig_in else "fluid"


for uts, artist, track, alb in plays:
    if prev_t is not None:
        dt = uts - prev_t
        for h, half in HALF.items():
            d = 2.0 ** (-dt / half)
            S[h] = [x * d for x in S[h]]; N[h] *= d; A[h] *= d; B[h] *= d; M[h] *= d; K[h] *= d
    prev_t = uts
    key, t = lookup(artist, track)
    if t is None:
        missing += 1
        events.append((uts, None, ("none",) * 3, None, 0.0, state)); continue
    s, levels, album, akey = t
    sid = strand_id(artist, alb)   # the album as listened (display name from the history)
    r = norm3(s)
    if r <= EPS:
        events.append((uts, None, levels, None, 0.0, state)); continue
    u = [x / r for x in s]
    w = min(1.0, r)
    sig = tuple((lv, (key if lv in ("track", "album_blend") else album if lv in ("album", "override") else akey if lv == "artist" else ""))
                for lv in levels)
    theta, wth = None, 0.0
    mask = [lv != "none" for lv in levels]
    same = sig == prev_sig and key != prev_track
    c3 = centroid("3d")
    if not same and sum(mask) >= 2 and c3 is not None and N["3d"] >= 1:
        sm_ = [s[i] if mask[i] else 0.0 for i in range(3)]
        cm_ = [c3[i] if mask[i] else 0.0 for i in range(3)]
        if norm3(sm_) > EPS and norm3(cm_) >= 0.10:
            theta = angle(sm_, cm_)
            wth = w * min(F_LEVEL.get(levels[i], 0.5) for i in range(3) if mask[i])
            for h in HALF:
                A[h] += wth * theta; B[h] += wth * theta * theta; M[h] += wth; K[h] += 1
    for h in HALF:
        S[h] = [S[h][i] + w * u[i] for i in range(3)]; N[h] += w
    prev_sig, prev_track = sig, key
    state = evaluate(state)
    events.append((uts, s, levels, theta, wth, state, sid))

# ---- epochs
def month_key(uts):
    d = datetime.fromtimestamp(uts, timezone.utc)
    return f"{d.year:04d}-{d.month:02d}"


def week_key(uts):
    d = datetime.fromtimestamp(uts, timezone.utc)
    y, w, _ = d.isocalendar()
    return f"{y:04d}-W{w:02d}"


CELL_ALBUMS = 6
# ---- streams (rendering-spec §2.6, "Before v2"): the epoch's plays are grouped by position (k-means, k = 4, 3 or 2: the largest
# k where every group holds at least STREAM_MIN of the plays; otherwise one stream). Deterministic: the starting
# centres are the most-played 0.25-sectors, picked greedily by plays x distance to the centres already chosen, so
# the same plays always give the same streams. Streams are ordered by texture (A0 = most synthetic), then valence.
STREAM_MIN, STREAM_MAX, KM_ITER = 0.25, 4, 40


def _d2(a, b):
    return (a[0] - b[0]) ** 2 + (a[1] - b[1]) ** 2 + (a[2] - b[2]) ** 2


def _mean(P):
    n = len(P)
    return [sum(p[i] for p in P) / n for i in range(3)]


def kmeans(P, k):
    cnt, acc = Counter(), defaultdict(lambda: [0.0, 0.0, 0.0])
    for p in P:
        q = sector(p); cnt[q] += 1
        for i in range(3): acc[q][i] += p[i]
    cand = [(n, [acc[q][i] / n for i in range(3)], q) for q, n in cnt.items()]
    cand.sort(key=lambda c: (-c[0], c[2]))
    cents = [cand[0][1]]
    while len(cents) < k and len(cents) < len(cand):
        best = max(cand, key=lambda c: (c[0] * min(_d2(c[1], x) for x in cents), -c[2]))
        cents.append(best[1])
    lab = None
    for _ in range(KM_ITER):
        new = [min(range(len(cents)), key=lambda j: _d2(p, cents[j])) for p in P]
        if new == lab:
            break
        lab = new
        groups = [[p for p, l in zip(P, lab) if l == j] for j in range(len(cents))]
        cents = [_mean(g) if g else cents[j] for j, g in enumerate(groups)]
    return lab, cents


def ks_dist(ta, tb):
    """Kolmogorov-Smirnov distance between two sets of play times: 0 = fully interleaved, 1 = one after the other."""
    ta, tb = sorted(ta), sorted(tb)
    return max(abs(bisect.bisect_right(ta, t) / len(ta) - bisect.bisect_right(tb, t) / len(tb)) for t in ta + tb)


def stream_groups(usable):
    P = [e[1] for e in usable]
    for k in range(STREAM_MAX, 1, -1):
        if len(P) < k * 4:
            continue
        lab, cents = kmeans(P, k)
        sizes = Counter(lab)
        if len(sizes) == k and min(sizes.values()) >= STREAM_MIN * len(P):
            return lab, cents
    return [0] * len(P), [_mean(P)]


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


# ---- substreams inside a stream (rendering-spec §2.6, "Before v2"): sectors with at least SUB_MIN of the stream's plays are real,
# the rest is noise and folds into the nearest real sector. 1-3 real sectors show as they are (a calm stream). From 4
# on they are paired with their nearest neighbour in the cube; with an odd count the loudest stays alone (4 -> 2,
# 5 -> 1 + 2, 6 -> 3, 7 -> 1 + 3 ...). If no sector reaches SUB_MIN, the top four are paired. A substream is drawn
# in the colour of the sector its mean falls into; its members are kept for the hover.
SUB_MIN, SUB_CALM = 0.10, 3


def _sdist(p, q):
    a, b = sector_idx(p), sector_idx(q)
    return sum((a[i] - b[i]) ** 2 for i in range(3))


def substreams(sw, sv, sa, n):
    real = sorted([q for q in sw if sw[q] >= SUB_MIN * n], key=lambda q: (-sw[q], q))
    if not real:
        real = sorted(sw, key=lambda q: (-sw[q], q))[:4]
    W = {q: sw[q] for q in real}; V = {q: list(sv[q]) for q in real}; A = {q: Counter(sa[q]) for q in real}
    for q in sw:                                   # noise folds into the nearest real sector
        if q in W:
            continue
        t = min(real, key=lambda h: (_sdist(q, h), h))
        W[t] += sw[q]; A[t].update(sa[q])
        for i in range(3): V[t][i] += sv[q][i]
    if len(real) <= SUB_CALM:
        groups = [[q] for q in real]
    else:
        rest = list(real)
        groups = []
        if len(rest) % 2:
            groups.append([rest.pop(0)])           # the loudest stays alone
        while rest:                                # pair the closest two, repeatedly
            p, q = min(((p, q) for i, p in enumerate(rest) for q in rest[i + 1:]), key=lambda pq: (_sdist(*pq), pq))
            groups.append([p, q]); rest.remove(p); rest.remove(q)
    out = {}
    for g in groups:
        w = sum(W[q] for q in g); v = [sum(V[q][i] for q in g) / w for i in range(3)]
        alb = Counter()
        for q in g: alb.update(A[q])
        sid = sector(v)
        if sid in out:                             # two groups landing in the same sector merge
            o = out[sid]; tot = o[1] + w
            o[2] = [(o[2][i] * o[1] + v[i] * w) / tot for i in range(3)]; o[1] = tot; o[3].update(alb); o[4] += g
        else:
            out[sid] = [sid, w, v, alb, list(g)]
    return [[o[0], o[1], [round(x, 3) for x in o[2]], [list(x) for x in o[3].most_common(CELL_ALBUMS)], sorted(o[4])]
            for o in sorted(out.values(), key=lambda o: o[0])]


# ---- inner flow (rendering-spec §2.7): each epoch is cut into FLOW_SLICES equal time slices (months 4, weeks 3).
# Per stream and slice, if the stream has at least FLOW_WEEK plays per 7 days in that slice, the slice gets its own
# substream mix; a substream with fewer than FLOW_SUB plays in the slice keeps its share for the whole epoch. Slices
# below the threshold stay null (the renderer uses the epoch's mix there).
FLOW_WEEK, FLOW_SUB = 35, 10


def flow_slices(mem, cells, sw, span, nslices):
    t0, t1 = span
    if t1 <= t0:
        return None
    to_cell = {q: c[0] for c in cells for q in c[4]}
    members = list(to_cell)
    def cell_of(q):
        if q not in to_cell:
            to_cell[q] = to_cell[min(members, key=lambda h: (_sdist(q, h), h))]
        return to_cell[q]
    month_share = {c[0]: c[1] / sum(x[1] for x in cells) for c in cells}
    days = (t1 - t0) / 86400 / nslices
    thr = FLOW_WEEK * days / 7
    slots = [[] for _ in range(nslices)]
    for e in mem:
        j = min(nslices - 1, max(0, int((e[0] - t0) / (t1 - t0) * nslices)))
        slots[j].append(cell_of(sector(e[1])))
    out = []
    for sl in slots:
        if len(sl) < thr:
            out.append(None); continue
        cnt = Counter(sl)
        sh = {c: (cnt[c] / len(sl) if cnt[c] >= FLOW_SUB else month_share[c]) for c in month_share}
        tot = sum(sh.values())
        out.append([[c, round(v / tot, 3)] for c, v in sorted(sh.items())])
    return out if any(out) else None


def streams(usable, span=None, nslices=4):
    """Streams of an epoch: [share, mean, name] per stream and, per stream, its substreams (see substreams()
    : [sector, plays, mean, top albums, member sectors])."""
    if not usable:
        return {}, {}, {}
    lab, cents = stream_groups(usable)
    k = len(cents)
    # stacking order: texture first (synthetic on top, like the bands inside a stream), then valence. Streams of
    # similar valence but different texture (e.g. Triumph vs. Adrenaline) otherwise swap places month to month.
    order = sorted(range(k), key=lambda j: (-round(cents[j][2], 1), -cents[j][0]))
    tot = len(usable)
    arms_out, cells_out, flows_out = {}, {}, {}
    for n, j in enumerate(order):
        mem = [e for e, l in zip(usable, lab) if l == j]
        if not mem:
            continue
        key = f"A{n}"; m = _mean([e[1] for e in mem])
        arms_out[key] = [round(len(mem) / tot, 4), [round(x, 3) for x in m], sector_name(sector(m)) if norm3(m) >= NEUTRAL_R else "N"]
        sw, sv, sa = Counter(), defaultdict(lambda: [0.0, 0.0, 0.0]), defaultdict(Counter)
        for e in mem:
            q = sector(e[1]); sw[q] += 1; sa[q][e[6]] += 1
            for i in range(3): sv[q][i] += e[1][i]
        cells_out[key] = substreams(sw, sv, sa, len(mem))
        if span:
            fl = flow_slices(mem, cells_out[key], sw, span, nslices)
            if fl: flows_out[key] = fl
    return arms_out, cells_out, flows_out


def snapshot(evts, min_usable, span=None, nslices=4):
    n = len(evts)
    usable = [e for e in evts if e[1] is not None]
    lv = Counter(e[2][1] for e in evts)   # energy axis level
    out = {"plays": n, "usable": len(usable),
           "levels": {k: round(v / n, 3) for k, v in lv.most_common()} if n else {}}
    if usable:
        mean = [sum(e[1][i] for e in usable) / len(usable) for i in range(3)]
        sh = [0.0] * 8
        for e in usable:
            for i, x in enumerate(arch_shares(e[1])):
                sh[i] += x
        out["mean"] = [round(x, 3) for x in mean]
        out["r"] = round(norm3(mean), 3)
        out["arch"] = {ARCH[i]: round(x / len(usable), 3) for i, x in enumerate(sh) if x / len(usable) >= 0.005}
        out["arch_n"] = dict(Counter(arch_of(e[1]) for e in usable).most_common())   # plays per archetype (hard)
        # per archetype lane: play-weighted mean vector of its plays (the renderer colours each lane from its position
        # in the cube: corner colour deep inside, blending toward the three neighbouring corners near the walls)
        acc = defaultdict(lambda: [0.0, 0.0, 0.0, 0])
        for e in usable:
            k = arch_of(e[1])
            if k != "N":
                a_ = acc[k]; a_[0] += e[1][0]; a_[1] += e[1][1]; a_[2] += e[1][2]; a_[3] += 1
        out["arch_v"] = {k: [round(a_[i] / a_[3], 3) for i in range(3)] for k, a_ in acc.items()}
        out["arms"], out["cells"], fl = streams(usable, span, nslices)
        if fl: out["flow"] = fl
        ang = [(e[3], e[4]) for e in usable if e[3] is not None]
        wsum = sum(w for _, w in ang)
        out["rms"] = round(math.sqrt(sum(w * a * a for a, w in ang) / wsum), 3) if wsum > EPS else None
        out["angles"] = len(ang)
        st = Counter(e[5] for e in usable)
        out["states"] = {k: round(v / len(usable), 3) for k, v in st.most_common()}
        out["state_end"] = usable[-1][5]
    out["supported"] = len(usable) >= min_usable and out.get("r", 0) >= 0.10
    return out


by_month, by_week = defaultdict(list), defaultdict(list)
for e in events:
    by_month[month_key(e[0])].append(e)
    by_week[week_key(e[0])].append(e)

# continuous calendars: empty epochs stay in the series (gaps are data, §7)
first = datetime.fromtimestamp(events[0][0], timezone.utc); last = datetime.fromtimestamp(events[-1][0], timezone.utc)
months, y, m = [], first.year, first.month
while (y, m) <= (last.year, last.month):
    months.append(f"{y:04d}-{m:02d}"); m += 1
    if m == 13: y, m = y + 1, 1
weeks, d = [], first - timedelta(days=first.weekday())
d = d.replace(hour=0, minute=0, second=0, microsecond=0)
while d <= last:
    y_, w_, _ = d.isocalendar(); weeks.append((f"{y_:04d}-W{w_:02d}", d)); d += timedelta(days=7)

def month_span(k):
    y_, m_ = map(int, k.split("-"))
    return (datetime(y_, m_, 1, tzinfo=timezone.utc).timestamp(),
            datetime(y_ + (m_ == 12), m_ % 12 + 1, 1, tzinfo=timezone.utc).timestamp())


month_out = [{"id": k, **snapshot(by_month.get(k, []), args.min_month, month_span(k), 4)} for k in months]
week_out = []
for k, start in weeks:
    thursday = start + timedelta(days=3)   # an ISO week belongs to the month of its Thursday
    week_out.append({"id": k, "start": start.strftime("%Y-%m-%d"), "month": f"{thursday.year:04d}-{thursday.month:02d}",
                     **snapshot(by_week.get(k, []), args.min_week,
                                ((start.replace(tzinfo=timezone.utc)).timestamp(), (start.replace(tzinfo=timezone.utc) + timedelta(days=7)).timestamp()), 3)})
# ---- splits by distance (rendering-spec §2.6, "Before v2"): for each pair of neighbouring streams of an epoch, on a rolling window around
# it (months: the month plus a week on either side; weeks: four weeks, one before and two after), every play is
# given to the nearest stream centre. "Far apart": share of each stream's plays at least SPLIT_D from the other
# centre (s, the lower of the two) and share within CORE_R of its own centre (c, the lower of the two): s >= 0.8 is
# a clear split; from 0.5 a muddy one, needing a dense core that shrinks from 25 % (at 0.5) to nothing (at 0.8).
# "At the same time": the Kolmogorov-Smirnov distance between the two streams' play times (0 = interleaved,
# 1 = one after the other), full credit up to 0.3, none from 0.6. Strength = far apart x same time.
SPLIT_D, CORE_R, S_CLEAR, S_MIN, CORE_MIN, KS_FULL, KS_NONE = 1.0, 0.25, 0.8, 0.5, 0.25, 0.3, 0.6
U_ = [e for e in events if e[1] is not None]
UT_ = [e[0] for e in U_]


def window(t0, t1):
    return U_[bisect.bisect_left(UT_, t0):bisect.bisect_left(UT_, t1)]


def splits_for(ep, win):
    arms = ep.get("arms") or {}
    keys = sorted(arms)
    if len(keys) < 2 or not win:
        return {}
    cents = [arms[k][1] for k in keys]
    groups = [[] for _ in keys]
    for e in win:
        groups[min(range(len(keys)), key=lambda j: _d2(e[1], cents[j]))].append(e)
    out = {}
    # every pair of streams is tested; streams stacked between the two go to the side whose centre is nearer, and the
    # gap goes at the border where the sides meet (strongest pair per border wins)
    for i in range(len(keys)):
        for j in range(i + 1, len(keys)):
            A, B, ca, cb = groups[i], groups[j], cents[i], cents[j]
            if len(A) < 5 or len(B) < 5:
                continue
            far = lambda G, oc: sum(1 for e in G if _d2(e[1], oc) >= SPLIT_D ** 2) / len(G)
            core = lambda G, own: sum(1 for e in G if _d2(e[1], own) <= CORE_R ** 2) / len(G)
            s_ = min(far(A, cb), far(B, ca)); c_ = min(core(A, ca), core(B, cb))
            if s_ >= S_CLEAR:
                space, mud = 1.0, 0.0
            elif s_ >= S_MIN and c_ >= CORE_MIN * (S_CLEAR - s_) / (S_CLEAR - S_MIN):
                t = (s_ - S_MIN) / (S_CLEAR - S_MIN); space, mud = 0.3 + 0.7 * t, 1 - t
            else:
                continue
            ks = ks_dist([e[0] for e in A], [e[0] for e in B])
            tf = max(0.0, min(1.0, (KS_NONE - ks) / (KS_NONE - KS_FULL)))
            if space * tf <= 0:
                continue
            b = i
            for m in range(i + 1, j):
                if _d2(cents[m], ca) <= _d2(cents[m], cb):
                    b = m
            key = f"{keys[b]}|{keys[b + 1]}"
            v = [round(space * tf, 3), round(math.dist(ca, cb), 3), round(mud, 3), round(s_, 2), round(c_, 2), round(ks, 2)]
            if key not in out or v[0] > out[key][0]:
                out[key] = v
    return out


for mo in month_out:
    y_, m_ = map(int, mo["id"].split("-"))
    t0 = datetime(y_, m_, 1, tzinfo=timezone.utc); t1 = datetime(y_ + (m_ == 12), m_ % 12 + 1, 1, tzinfo=timezone.utc)
    sp = splits_for(mo, window((t0 - timedelta(days=7)).timestamp(), (t1 + timedelta(days=7)).timestamp()))
    if sp: mo["splits"] = sp
for (k, start), wk in zip(weeks, week_out):
    st = start.replace(tzinfo=timezone.utc) if start.tzinfo is None else start
    sp = splits_for(wk, window((st - timedelta(days=7)).timestamp(), (st + timedelta(days=21)).timestamp()))
    if sp: wk["splits"] = sp

# ---- settledness (rendering-spec §2.5): river or pond, measured against the listener's own past. Per play: does the
# track come back within 30 days of its last play (repeat), is it played for the first time ever (new; any artist),
# or does it return after a year or more (back)? Per epoch the three shares are ranked against the same shares of the
# epochs in the SETTLE_WIN epochs BEFORE it (months: 24, weeks: 104; only epochs with enough plays count), so a
# period is never part of its own baseline and its verdict never changes when later data arrives. Score 0..1:
# 0.4 x rank(repeat) + 0.4 x (1 - rank(new)) + 0.2 x (1 - rank(back)). Needs SETTLE_MIN_BASE epochs of baseline
# (12 months / 26 weeks), else the epoch is "still learning" (score null).
SETTLE_DAYS_REP, SETTLE_DAYS_BACK = 30, 365
flags_m, flags_w = defaultdict(Counter), defaultdict(Counter)
_last = {}
for uts, artist, track, alb in plays:
    tk = track_key(artist, track)
    c_m, c_w = flags_m[month_key(uts)], flags_w[week_key(uts)]
    if tk not in _last:
        f = "new"
    elif uts - _last[tk] >= SETTLE_DAYS_BACK * 86400:
        f = "back"
    elif uts - _last[tk] < SETTLE_DAYS_REP * 86400:
        f = "rep"
    else:
        f = None
    for c_ in (c_m, c_w):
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


settle(month_out, flags_m, 24, 100, 12)
settle(week_out, flags_w, 104, 70, 26)

# toggle rule: a month may split into weeks only if all of its weeks are supported
wk_by_month = defaultdict(list)
for w in week_out:
    wk_by_month[w["month"]].append(w)
for mo in month_out:
    ws = wk_by_month.get(mo["id"], [])
    mo["weekly_ok"] = bool(ws) and all(w["supported"] for w in ws)

gacc = defaultdict(lambda: [0.0, 0.0, 0.0, 0])
for e in events:
    if e[1] is not None:
        a_ = gacc[e[6]]; a_[0] += e[1][0]; a_[1] += e[1][1]; a_[2] += e[1][2]; a_[3] += 1
# ================= River v2 (rendering-spec §2, 7 Dec 2026): fine steps, music hills, identities =================
# Every 2 days a 2-week window is read (widened to 21 / 28 days when it has fewer than 140 scored plays; still fewer =
# a pause); the monthly series reads 6 weeks every 7 days (SERIES below). In each window the music is smoothed into a landscape over the cube (each play a small
# Gaussian cloud; width from the window's own spread: mean SD x n^(-1/7)). Every hilltop is a candidate; a hill
# needs HILL_MIN of the window's plays (smaller ones join the neighbour they are best connected to). Hills whose
# valley stays above MERGE of the lower summit belong to one stream; a stream's substreams are its hills, each placed
# at its summit. Between streams: valley below CLEAR = clear split, below MERGE = muddy, if played at the same time.
# Identity: a hill continues if its summit stays within two smoothing widths of last step's summit or it shares at
# least SHARE_MIN of its music (albums) with an earlier hill (asleep up to SLEEP_DAYS); a hill living fewer than
# NEW_MIN_STEPS steps (2 weeks) is folded into its nearest established hill. Streams inherit identity from their
# hills. Order (ranks): a new stream or hill is placed next to its nearest neighbour and keeps its place afterwards.
# Two series are built with the same math: the fine one (a 2-week window every 2 days) and the monthly one (4 weeks
# with a 1-week buffer on either side, so 6 weeks, every 7 days; at least 10 plays a day over the 4 core weeks).
SERIES = {"steps": dict(step_days=2, wins=(14, 21, 28), min_plays=140),
          "steps_m": dict(step_days=7, wins=(42,), min_plays=280)}
HILL_MIN, MERGE, CLEAR, SHARE_MIN, SLEEP_DAYS = 0.10, 0.33, 0.10, 0.50, 365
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
    t = datetime.fromtimestamp(U_[0][0], timezone.utc).replace(hour=0, minute=0, second=0, microsecond=0)
    end = datetime.fromtimestamp(U_[-1][0], timezone.utc)
    while t <= end:
        W, days = [], wins[0]
        for days in wins:
            W = window(t.timestamp(), (t + timedelta(days=days)).timestamp())
            if len(W) >= min_plays:
                break
        yield t, days, (W if len(W) >= min_plays else None)
        t += timedelta(days=step_days)


month_score = {m["id"]: (m.get("settle") or {}).get("score") for m in month_out}
def river_series(step_days, wins, min_plays):
    """One series of readings (rendering-spec §2): hills, identities, streams, splits. Returns (steps, ranks)."""
    new_min = max(2, round(NEW_MIN_DAYS / step_days))
    raw_steps, known, nid = [], {}, 0             # known: hill id -> {summit, albums, last (step index), t}
    for si, (t, days, W) in enumerate(step_windows(step_days, wins, min_plays)):
        if W is None:
            raw_steps.append({"start": t, "days": days, "pause": True}); continue
        h, hills, streams_, valley = landscape(W)
        cand = []
        for m, H in hills.items():
            alb = Counter(e[6] for e in H["ev"])
            for hid, K in known.items():
                if t.timestamp() - K["t"] > SLEEP_DAYS * 86400:
                    continue
                share = sum(c for a_, c in alb.items() if a_ in K["albums"]) / len(H["ev"])
                near = K["last"] == si - 1 and _d2(H["summit"], K["summit"]) <= (2 * h) ** 2
                if near or share >= SHARE_MIN:
                    cand.append((share + (1.0 if near else 0.0), -_d2(H["summit"], K["summit"]), m, hid))
        cand.sort(reverse=True); used_m, used_h, ids = set(), set(), {}
        for sc, nd, m, hid in cand:
            if m in used_m or hid in used_h:
                continue
            ids[m] = hid; used_m.add(m); used_h.add(hid)
        for m in hills:
            if m not in ids:
                ids[m] = nid; nid += 1
            H = hills[m]
            known[ids[m]] = {"summit": H["summit"], "albums": set(e[6] for e in H["ev"]), "last": si, "t": t.timestamp()}
        raw_steps.append({"start": t, "days": days, "n": len(W), "h": h, "hills": {ids[m]: H for m, H in hills.items()},
                          "streams": [[ids[m] for m in grp_] for grp_ in streams_], "valley": valley, "mid": {ids[m]: m for m in hills}})

    # the 2-week rule: hills that live fewer than new_min steps fold into their nearest established hill
    life = Counter(hid for st in raw_steps if not st.get("pause") for hid in st["hills"])
    for st in raw_steps:
        if st.get("pause"):
            continue
        for grp_ in st["streams"]:
            est = [x for x in grp_ if life[x] >= new_min]
            for x in [x for x in grp_ if life[x] < new_min]:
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

    steps_out = []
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
                                [list(a_) for a_ in Counter(e[6] for e in st["hills"][x]["ev"]).most_common(CELL_ALBUMS)]] for x in grp_]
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
    ranks_out = {"h": {str(k): round(v, 6) for k, v in hill_rank.items()}, "s": {k: round(v, 6) for k, v in stream_rank.items()}}
    return steps_out, ranks_out


series_out = {k: river_series(**cfg) for k, cfg in SERIES.items()}
steps_out, ranks_out = series_out["steps"]

used = {al[0] for ep in month_out + week_out for lst in ep.get("cells", {}).values() for c in lst for al in c[3]}
used |= {al[0] for so, _ in series_out.values() for st in so for lst in st.get("hills", {}).values() for c in lst for al in c[3]}
strand_tab = {str(i): [STRANDS[i]] for i in sorted(used)}   # names only: no per-album scores in the page

out = OUTPUT / "river" / f"epochs_{args.baseline}.json"
out.parent.mkdir(parents=True, exist_ok=True)
meta = {"names": NAMES, "baseline": args.baseline, "built": datetime.now(timezone.utc).isoformat(timespec="minutes"), "plays": len(plays),
        "unmatched_plays": missing, "valence_deadzone_interim": args.valence_deadzone,
        "archetype_assignment": "octant (signs)", "min_month": args.min_month, "min_week": args.min_week,
        "archetypes": ARCH, "engine": "parametrics v5.6 §3-§7 (Python replay)"}
out.write_text(json.dumps({"meta": meta, "albums": strand_tab, "months": month_out, "weeks": week_out, "steps": steps_out, "ranks": ranks_out,
                           "steps_m": series_out["steps_m"][0], "ranks_m": series_out["steps_m"][1]}, separators=(",", ":")), encoding="utf-8")
page = OUTPUT / "river" / "river.html"
tpl = (pathlib.Path(__file__).parent / "river.html").read_text(encoding="utf-8")
page.write_text(tpl.replace("/*__DATA__*/null", out.read_text(encoding="utf-8")), encoding="utf-8")

sup_m = sum(m["supported"] for m in month_out)
st = Counter(e[5] for e in events if e[1] is not None)
print(f"{len(plays):,} plays ({missing:,} without a score), {len(month_out)} months ({sup_m} supported, "
      f"{sum(m['weekly_ok'] for m in month_out)} can split into weeks), {len(week_out)} weeks "
      f"({sum(w['supported'] for w in week_out)} supported)")
print("states (share of usable plays):", {k: round(v / sum(st.values()), 3) for k, v in st.most_common()})
print(f"-> {out}\n-> {page}")
