"""Wet, glossy paint caught in mid-air: sheets that tear into webs, threads and beads (used by splash.py).

A sheet is a depth field f (> 0 inside, in picture units), painted back to front with its own light and shadow."""
from paint import *

TAU = math.tau


def pure(v):
    """The colour of a mood, close to its family's own, as wet paint: full, never pushed out of its hue."""
    l = oklab(colour(v, .22)); l[0] *= .96; k = 1.25
    while k > .6:
        q = np.linalg.inv(M1) @ (np.linalg.inv(M2) @ (l * [1, k, k])) ** 3
        if q.min() >= -.002 and q.max() <= 1.002: break
        k -= .02
    return np.clip(q, 0, 1)


class Canvas:
    def __init__(s, n): s.n, s.h, s.img = n, n / 2, paper(n).astype(F32); s.x, s.y = grid(n); s.wob = .5 * noise(s.x, s.y, 4, 81, 2), .5 * noise(s.x, s.y, 4, 82, 2)

    def box(s, x0, x1, y0, y1):
        i0, i1, j0, j1 = [min(s.n, max(0, int(v))) for v in ((x0 + 1) * s.h, (x1 + 1) * s.h + 1, (1 - y1) * s.h, (1 - y0) * s.h + 1)]
        return np.s_[j0:j1, i0:i1]

    def threads(s, b, chains):
        """Depth inside chains of circles (x, y, r): threads and beads."""
        T = np.full(s.x[b].shape, -.012, F32); oy, ox = b[0].start, b[1].start; H, W = T.shape
        for x, y, r in chains:
            m = r + .012; i0, i1, j0, j1 = [int(v) for v in ((x - m + 1) * s.h - ox, (x + m + 1) * s.h - ox + 2, (1 - y - m) * s.h - oy, (1 - y + m) * s.h - oy + 2)]
            i0, i1, j0, j1 = max(0, i0), min(W, i1), max(0, j0), min(H, j1)
            if i0 >= i1 or j0 >= j1: continue
            dx = (np.arange(i0, i1, dtype=F32) + ox + .5) / s.h - 1 - x; dy = 1 - (np.arange(j0, j1, dtype=F32) + oy + .5) / s.h - y
            np.maximum(T[j0:j1, i0:i1], r - np.sqrt(dx * dx + (dy * dy)[:, None]), out=T[j0:j1, i0:i1])
        return T

    def paint(s, b, f, rgb, relief=0., lift=.012, rim=.016):
        """One sheet on top of what is there: its shadow, then its colour in studio light."""
        if f.size == 0 or f.max() <= 0: return
        n = s.n; gy, gx = np.gradient(f, 2 / n); f = np.where(f < -.006, f, f / np.maximum(np.sqrt(gx * gx + gy * gy), .6))     # back to true distance near the edge
        a = step(-1.2 / n, 1.2 / n, f); o = max(1, int(lift * s.h)); q = np.pad(a, ((o, 0), (o // 2, 0)))[:a.shape[0], :a.shape[1]]
        s.img[b] *= (1 - .62 * blur(q, .011 * s.h * (lift / .012)) * (1 - a))[..., None] ** np.array([.85, 1, 1.15], F32)
        t = 1 - np.clip(f / rim, 0, 1); z = rim * np.sqrt(np.clip(1 - t * t, 0, 1)) - .35 * rim * step(1.4 * rim, 3.2 * rim, f) + relief * step(.2 * rim, 2 * rim, f)      # a fat rim, a thinner sheet behind it
        z = blur(z, .0016 * n); gy, gx = np.gradient(z, 2 / n); nz = 1 / np.sqrt(gx * gx + gy * gy + 1); nx, ny = -gx * nz, gy * nz
        L = np.array([-.46, .62, .64]); L /= np.linalg.norm(L); H = L + [0, 0, 1]; H /= np.linalg.norm(H)
        d = np.clip(nx * L[0] + ny * L[1] + nz * L[2], 0, 1); k = np.clip(nx * H[0] + ny * H[1] + nz * H[2], 0, 1); back = np.clip(-nx * L[0] - ny * L[1], 0, 1)
        shade = np.clip(d / L[2], 0, 1.35)[..., None]; c = np.asarray(rgb, F32)
        body = c ** (1 + .55 * np.clip(1 - shade, 0, 1)) * (.16 + .84 * shade) + c * (.10 * back ** 2)[..., None]       # shadows get deeper, not greyer
        s.img[b] = over(s.img[b], body + (.85 * k ** 160 + .16 * k ** 24)[..., None], a)


def thread(key, x, y, ang, length, w, bend=.6):
    """A thread of paint: thins out, swells here and there, ends in a bead. Beyond it, drops that broke off."""
    out, s, a = [], 0., ang; curl = (rnd(key, "curl") - .5) * 2 * bend; tip = min(.019, w * (.75 + .9 * rnd(key, "tip"))); swell = .25 + .55 * rnd(key, "swell"); ph = rnd(key, "ph") * TAU
    while s < length:
        u = s / length; r = w * (1.15 * (1 - u) ** 2 + .42 + .22 * math.exp(-((u - swell) / .05) ** 2)); a += curl * .004 / length * (1 + .8 * math.sin(5 * u + ph)); out.append((x, y, r))
        x += .004 * math.sin(a); y += .004 * math.cos(a); s += .004
    out.append((x, y, tip)); d = tip
    for i in range(int(2.6 * rnd(key, "loose"))):
        d += .02 + .07 * rnd(key, "gap", i); out.append((x + d * math.sin(a), y + d * math.cos(a), tip * (.35 + .55 * rnd(key, "drop", i))))
    def fit(x, y): d = math.hypot(x, y); k = 1 if d < .76 else (.76 + .19 * math.tanh((d - .76) / .19)) / d; return x * k, y * k      # slows down before the edge
    return [(*fit(x, y), r) for x, y, r in out]


def tongue(cv, turn, L, half, rgb, key, lift=.012):
    """A sheet thrown outward from the middle: narrow at the start, flaring, its rim torn into webs with threads at the corners."""
    A = TAU * turn; bend = (rnd(key, "bend") - .5) * .6; x0, y0 = polar(rnd(key, "ox"), .055 * rnd(key, "oy")); sa, ca = math.sin(A), math.cos(A)
    K = 3 + int(rnd(key, "k") * 2 + 3.2 * half); vs = np.array([-1 + 2 * (i + .7 * (rnd(key, "v", i) - .5) * (0 < i < K - 1)) / (K - 1) for i in range(K)])
    Hs = np.array([L * (.72 + .34 * rnd(key, "H", i) - .16 * abs(v) ** 2) for i, v in enumerate(vs)])
    width = lambda r: .016 + half * r * (1.15 - .30 * r / L)                          # half the width, in picture units
    def at(r, v): t = v * width(r) / max(r, .02) + bend * (r / L) ** 2; return x0 + r * math.sin(A + t), y0 + r * math.cos(A + t), A + t
    chains = []
    for i, v in enumerate(vs):                                                  # threads at the corners of the rim
        r = Hs[i] - .035 - .05 * L; x, y, _ = at(r, v * .96); x2, y2, _ = at(r + .02, v * .96); w = (.009 + .015 * rnd(key, "w", i)) * min(1.25, .45 + 1.1 * L)
        chains += thread(f"{key}|t{i}", x, y, math.atan2(x2 - x, y2 - y) + v * .12, L * (.16 + .50 * rnd(key, "l", i) ** 2), w)
    for i in range(int(4 * rnd(key, "sides"))):                                 # and a few from its flanks
        v = 1 if rnd(key, "side", i) > .5 else -1; r = L * (.38 + .34 * rnd(key, "sr", i)); x, y, t = at(r, v * .92)
        chains += thread(f"{key}|s{i}", x, y, t + v * (.35 + .5 * rnd(key, "sa", i)), L * (.08 + .24 * rnd(key, "sl", i)), (.005 + .008 * rnd(key, "sw", i)) * min(1.25, .45 + 1.1 * L), 1.)
    xs, ys = [c[0] for c in chains] + [x0], [c[1] for c in chains] + [y0]; m = .05; b = cv.box(min(xs) - m, max(xs) + m, min(ys) - m, max(ys) + m)
    if cv.x[b].size == 0: return
    X, Y = cv.x[b] - x0 + .035 * cv.wob[0][b] * min(1, L * 1.5), cv.y[b] - y0 + .035 * cv.wob[1][b] * min(1, L * 1.5); r = np.sqrt(X * X + Y * Y) + 1e-5
    t = (np.arctan2(X * ca - Y * sa, X * sa + Y * ca) - bend * np.minimum(r / L, 1.3) ** 2); W = np.maximum(.016 + half * r * (1.15 - .30 * np.minimum(r / L, 1.3)), .004); side = t * r; v = np.clip(side / W, -1, 1)
    i = np.clip(np.searchsorted(vs, v) - 1, 0, K - 2); q = (v - vs[i]) / (vs[i + 1] - vs[i]); sag = np.array([.07 + .24 * rnd(key, "sag", j) for j in range(K - 1)]) * L
    reach = Hs[i] * (1 - q) + Hs[i + 1] * q - sag[i] * np.clip(4 * q * (1 - q), 0, 1) ** .9            # webs hang between the threads
    f = np.minimum(W - np.abs(side), (reach - r) * .75); f = np.where(np.abs(t) > 1.5, np.minimum(f, .012 - r), f).astype(F32)
    for j in range(int(rnd(key, "holes") * 14 * half * (L > .4))):                # holes where the sheet is thinnest
        hr, hv = L * (.48 + .22 * rnd(key, "hr", j)), 1.3 * (rnd(key, "hv", j) - .5); hx, hy, ha = at(hr, hv); s = L * (.012 + .030 * rnd(key, "hs", j)); dx, dy = cv.x[b] - hx, cv.y[b] - hy
        f = np.minimum(f, np.sqrt((dx * math.cos(ha) - dy * math.sin(ha)) ** 2 + ((dx * math.sin(ha) + dy * math.cos(ha)) / 2.3) ** 2) - s)
    k = .0065; T = cv.threads(b, chains); f = k * np.logaddexp(f / k, T / k) - k * .4
    seed = int(rnd(key, "folds") * 60); fold = noise(v * 2.2 * (1 + 2 * half) + seed, r * 1.6 + seed, 1.5, 91, 2); fine = noise(v * 6 * (1 + 2 * half) + seed, r * 2.2, 1.7, 92, 2)
    cv.paint(b, f, rgb, (.026 * fold + .0060 * fine) * min(1, .35 + L) * np.clip(r / .12, 0, 1), lift)


def slices(E, G):
    """(share of all plays, slice of the clock, family, mean mood, key) for every slice and family."""
    N = len(E); E = sorted(E, key=lambda e: e.turn); total = sum(e.plays for e in E if e.vol); out = []
    for g in range(G):
        es = [e for e in E[g * N // G:(g + 1) * N // G] if e.vol]; fams = collections.defaultdict(list)
        for e in es:
            for p in e.parts: fams[p.fam].append(p)
        for f, ps in fams.items(): w = sum(p.plays for p in ps); out.append((w / total, g, f, sum(p.vec * p.plays for p in ps) / w, es[0].key))
    return out


def burst(E, plays, n):
    cv = Canvas(n); N = len(E); G = {52: 8}.get(N, 10); long, short, dots = [], [], []      # slices of about six weeks, half a year, or a tenth of the dial
    for w, g, f, v, k in slices(E, G):
        key = f"{k}|{f}"; q = math.sqrt(w); turn = (g + .5 + .62 * ((RING[f] + .5) / 8 - .5) * (-1) ** g + .34 * (rnd(key, "turn") - .5)) / G; c = pure(v)
        if w > .007:
            L = min(.72, .26 + 1.8 * q) * (.84 + .30 * rnd(key, "L")); long.append((-L, key, turn, L, .15 + 1.55 * q, c))
        if w > .018:                                                            # shorter sheets in front, the shortest last
            for j in range(2 if w > .045 else 1): L = (.13 + .80 * q) * (1 - .38 * j) * (.8 + .5 * rnd(key, "Li", j)); short.append((-L, f"{key}|in{j}", turn + (rnd(key, "in", j) - .5) * (1.1 + j) / G, L, .26 + 1.5 * q, c))
        for i in range(int(2 + 90 * q * rnd(key, "dots"))):                    # drops everywhere, most of them tiny
            a, r = turn + (rnd(key, "da", i) - .5) * .13, .22 + 2.0 * q * .5 + .62 * rnd(key, "dr", i) ** 1.2; x, y = polar(a, r); dots.append((rnd(key, "do", i), x, y, .0016 + .017 * rnd(key, "ds", i) ** 7 + .003 * rnd(key, "dt", i), c))
    for i, (_, x, y, r, c) in enumerate(sorted(dots, key=lambda d: d[0])):
        if i % 2: spot(cv, x, y, r, c)
    for _, key, turn, L, half, c in sorted(long, key=lambda j: j[:2]): tongue(cv, turn, L, half, c, key, .016)
    for _, key, turn, L, half, c in sorted(short, key=lambda j: j[:2]): tongue(cv, turn, L, half, c, key, .012)
    for i, (_, x, y, r, c) in enumerate(sorted(dots, key=lambda d: d[0])):
        if not i % 2: spot(cv, x, y, r, c)
    return cv.img


def polar(turn, r): a = TAU * turn; return r * math.sin(a), r * math.cos(a)


def spot(cv, x, y, r, c):
    b = cv.box(x - r - .03, x + r + .03, y - r - .03, y + r + .03)
    if cv.x[b].size: cv.paint(b, r - np.sqrt((cv.x[b] - x) ** 2 + (cv.y[b] - y) ** 2), c, lift=.008, rim=max(.004, r))


def paintball(E, plays, n, balls=110):
    """No clock: a fixed number of balls, dealt out by share of plays. Ball number k of a family always hits the same spot,
    so new listening swaps single balls. Every listener and period has a pattern of their own."""
    ps = [p for e in E for p in (e.parts if e.vol else [])]; total = sum(p.plays for p in ps); seed = f"{plays[0][0]}|{len(E) if len(E) in (52, 60) else 'all'}"; shots = []; cv = Canvas(n)
    for f in range(8):
        g = [p for p in ps if p.fam == f]; w = sum(p.plays for p in g)
        if w: rgb = pure(sum(p.vec * p.plays for p in g) / w); shots += [(rnd(seed, f, k, "order"), f"{seed}|{f}|{k}", rgb) for k in range(int(w / total * balls + .5))]
    for _, key, rgb in sorted(shots, key=lambda s: s[:2]):                       # loaded and fired in shuffled order
        far, turn = .30 * math.sqrt(-2 * math.log(1 - .955 * rnd(key, "far"))), rnd(key, "turn"); cx, cy = polar(turn, far); R = .080 * (.75 + .5 * rnd(key, "size")); out = math.atan2(cx, cy); pull = min(1, far / .30); chains = []
        waves = [(j + 2, .20 / (j + 1.4) * (.4 + rnd(key, "wa", j)), TAU * rnd(key, "wp", j)) for j in range(6)]
        shape = lambda a: 1 + sum(h * np.sin(k * a + p) for k, h, p in waves) + .30 * pull * np.maximum(0, np.cos(a - out)) ** 2      # no two hits alike
        for i in range(24):                                                     # rays: long ones fly away from the middle
            a = TAU * rnd(key, "a", i); away = max(0, math.cos(a - out)) * pull; l = R * (.08 + 1.1 * rnd(key, "l", i) ** 4 + 3.0 * away ** 3 * rnd(key, "m", i) ** 2); w = R * (.05 + .13 * rnd(key, "w", i) ** 1.5); q = R * float(shape(a)) - w * .8
            chains += thread(f"{key}|{i}", cx + q * math.sin(a), cy + q * math.cos(a), a + .4 * pull * math.sin(out - a), l, w, .25)
        m = .05; b = cv.box(min(c[0] for c in chains) - m, max(c[0] for c in chains) + m, min(c[1] for c in chains) - m, max(c[1] for c in chains) + m)
        if cv.x[b].size == 0: continue
        dx, dy = cv.x[b] - cx, cv.y[b] - cy; d = np.sqrt(dx * dx + dy * dy); k = .007; T = cv.threads(b, chains); u = int(rnd(key, "u") * 90)
        f = k * np.logaddexp((R * shape(np.arctan2(dx, dy)) - d) / k, T / k) - .4 * k
        cv.paint(b, f.astype(F32), rgb, .012 * noise(cv.x[b] + u, cv.y[b], 9, 93, 2), .009, .013)
    return cv.img
