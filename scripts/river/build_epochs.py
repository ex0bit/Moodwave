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
ap.add_argument("--min-week", type=int, default=10, help="usable plays a week needs to count as supported")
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
plays = con.execute("SELECT uts, artist, track, album FROM scrobbles ORDER BY uts").fetchall()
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
# ---- the 64 grid: each axis in four bins (edges at -0.5, 0, +0.5), cell g = 16·iV + 4·iE + iT (i = 0..3, low to
# high). A play counts softly for the two nearest bins per axis (linear between bin centres -0.75, -0.25, 0.25,
# 0.75), so a play near a border is shared instead of flipping. Arms: watershed on the lightly smoothed cell
# landscape (every cell joins its highest higher neighbour, a cell without one starts a new arm); arms below
# ARM_MIN of the plays, and any beyond ARM_MAX, merge into the nearest kept arm. Kept arms are named after the
# nearest archetype centre and ordered by valence (A0 = brightest).
ARM_MIN, ARM_MAX, CELL_MIN, CELL_MAX = 0.10, 3, 0.01, 6


def soft_bins(x):
    u = max(0.0, min(3.0, (x + 1.0) / 0.5 - 0.5))
    lo = min(2, int(u)); f = u - lo
    return ((lo, 1 - f), (lo + 1, f))


NB = {}
for _g in range(64):
    _i, _j, _k = _g // 16, _g // 4 % 4, _g % 4
    NB[_g] = [(a * 16 + b * 4 + c) for a in range(_i - 1, _i + 2) for b in range(_j - 1, _j + 2) for c in range(_k - 1, _k + 2)
              if 0 <= a < 4 and 0 <= b < 4 and 0 <= c < 4 and (a, b, c) != (_i, _j, _k)]


def hard64(s_):
    b = [min(3, max(0, int((x + 1.0) / 0.5))) for x in s_]
    return b[0] * 16 + b[1] * 4 + b[2]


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


def grid_arms(usable):
    W = defaultdict(float); V = defaultdict(lambda: [0.0, 0.0, 0.0]); ALB = defaultdict(Counter)
    for e in usable:
        s_ = e[1]
        for bi, wi in soft_bins(s_[0]):
            for bj, wj in soft_bins(s_[1]):
                for bk, wk in soft_bins(s_[2]):
                    w = wi * wj * wk
                    if w <= 1e-9:
                        continue
                    g = bi * 16 + bj * 4 + bk
                    W[g] += w; ALB[g][e[6]] += w
                    for i in range(3): V[g][i] += w * s_[i]
    if not W:
        return {}, {}
    S = {g: W[g] + 0.3 * sum(W.get(n, 0.0) for n in NB[g] if abs(n - g) in (1, 4, 16)) for g in W}
    arm_of, peaks = {}, []
    for g in sorted(W, key=lambda g: -S[g]):
        up = [n for n in NB[g] if n in arm_of and S[n] > S[g]]
        if up:
            arm_of[g] = arm_of[max(up, key=lambda n: S[n])]
        else:
            arm_of[g] = len(peaks); peaks.append(g)
    arms = defaultdict(list)
    for g, a in arm_of.items():
        arms[a].append(g)
    tot = sum(W.values())
    def mean_of(cells):
        w = sum(W[g] for g in cells); return [sum(V[g][i] for g in cells) / w for i in range(3)]
    ranked = sorted(arms.values(), key=lambda cs: -sum(W[g] for g in cs))
    keep = [cs for cs in ranked[:ARM_MAX] if sum(W[g] for g in cs) >= ARM_MIN * tot] or ranked[:1]
    keep = [list(cs) for cs in keep]
    for cs in ranked:
        if any(cs is k_ or cs == k_ for k_ in keep):
            continue
        m = mean_of(cs)
        tgt = min(keep, key=lambda k_: sum((m[i] - mean_of(k_)[i]) ** 2 for i in range(3)))
        tgt.extend(cs)
    keep.sort(key=lambda cs: -mean_of(cs)[0])
    # bands: the 512 sectors (8 bins of 0.25 per axis) of each arm's plays, counted hard; a play belongs to the arm
    # of its own 64 cell (nearest arm by mean if that cell went unassigned)
    arm_of64 = {g: n for n, cs in enumerate(keep) for g in cs}
    means = [mean_of(cs) for cs in keep]
    SW = [defaultdict(float) for _ in keep]; SV = [defaultdict(lambda: [0.0, 0.0, 0.0]) for _ in keep]
    SA = [defaultdict(Counter) for _ in keep]
    for e in usable:
        s_ = e[1]
        g = hard64(s_)
        n = arm_of64.get(g)
        if n is None:
            n = min(range(len(keep)), key=lambda q: sum((s_[i] - means[q][i]) ** 2 for i in range(3)))
        sc = sector(s_)
        SW[n][sc] += 1; SA[n][sc][e[6]] += 1
        for i in range(3): SV[n][sc][i] += s_[i]
    arms_out, cells_out = {}, {}
    for n, cs in enumerate(keep):
        k = f"A{n}"; w = sum(W[g] for g in cs); m = means[n]
        arms_out[k] = [round(w / tot, 4), [round(x, 3) for x in m], sector_name(sector(m)) if norm3(m) >= NEUTRAL_R else "N"]
        sw, sv, sa = SW[n], SV[n], SA[n]
        if not sw:
            continue
        sw_tot = sum(sw.values())
        big = sorted([q for q in sw if sw[q] >= CELL_MIN * sw_tot], key=lambda q: -sw[q])[:CELL_MAX] or [max(sw, key=sw.get)]
        for q in list(sw):                 # small sectors fold into the nearest kept sector of the same arm
            if q in big:
                continue
            qi = sector_idx(q)
            t = min(big, key=lambda h: sum((qi[i] - sector_idx(h)[i]) ** 2 for i in range(3)))
            sw[t] += sw[q]; sa[t].update(sa[q])
            for i in range(3): sv[t][i] += sv[q][i]
        cells_out[k] = [[q, int(sw[q]), [round(sv[q][i] / sw[q], 3) for i in range(3)],
                         [list(x) for x in sa[q].most_common(CELL_ALBUMS)]] for q in sorted(big)]
    return arms_out, cells_out


def snapshot(evts, min_usable):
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
        out["arms"], out["cells"] = grid_arms(usable)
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

month_out = [{"id": k, **snapshot(by_month.get(k, []), args.min_month)} for k in months]
week_out = []
for k, start in weeks:
    thursday = start + timedelta(days=3)   # an ISO week belongs to the month of its Thursday
    week_out.append({"id": k, "start": start.strftime("%Y-%m-%d"), "month": f"{thursday.year:04d}-{thursday.month:02d}",
                     **snapshot(by_week.get(k, []), args.min_week)})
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
used = {al[0] for ep in month_out + week_out for lst in ep.get("cells", {}).values() for c in lst for al in c[3]}
strand_tab = {str(i): [STRANDS[i]] for i in sorted(used)}   # names only: no per-album scores in the page

out = OUTPUT / "river" / f"epochs_{args.baseline}.json"
out.parent.mkdir(parents=True, exist_ok=True)
meta = {"names": NAMES, "baseline": args.baseline, "built": datetime.now(timezone.utc).isoformat(timespec="minutes"), "plays": len(plays),
        "unmatched_plays": missing, "valence_deadzone_interim": args.valence_deadzone,
        "archetype_assignment": "octant (signs)", "min_month": args.min_month, "min_week": args.min_week,
        "archetypes": ARCH, "engine": "parametrics v5.6 §3-§7 (Python replay)"}
out.write_text(json.dumps({"meta": meta, "albums": strand_tab, "months": month_out, "weeks": week_out}, separators=(",", ":")), encoding="utf-8")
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
