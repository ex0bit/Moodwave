"""The Splash: nine ways to draw a listening history as a splash (prototypes, rendering-spec §3).

  python3 scripts/splash/splash.py [--user NAME] [--style burst,paintball,oil,oilball,crown,bloom,throw,marble,spray] [--period all,5y,1y] [--size 1000]
  -> Output/splash/<style>_<period>.png   (Output/users/NAME/splash/ for another listener)

burst   wet, glossy paint exploding from the middle (burst.py). Clock: one sheet per slice of time and family, size = plays.
paintball  the same paint, no clock: 110 balls dealt out by share of plays, fired in shuffled order (burst.py).
oil     thick oil paint in one sheet. Clock: one daub per slice of time and family, size = plays.
oilball the same paint, no clock: 120 balls dealt out by share of plays.
throw   thick paint. Clock: one jet per epoch, length = plays, strands = families.
crown   a frozen liquid crown in 3D. Clock: wall and spikes per epoch, height = plays.
marble  floating ink. Order of drops = time, area = plays exactly, place = mood.
bloom   watercolour. Place = mood, size = plays, later washes on top.
spray   flat colours. Clock of the year: one drop per listening day and family, area = plays.
Same data, same picture, byte for byte."""
import argparse, math, pathlib, sys
import numpy as np
sys.path.insert(0, str(pathlib.Path(__file__).parent))
from paint import *
from burst import burst, paintball

TAU = math.tau
def polar(turn, r): a = TAU * turn; return r * math.sin(a), r * math.cos(a)      # clockwise from 12
def ordered(e, least=.05):
    """An epoch's families side by side; every other epoch mirrored, so equal colours meet and form larger fields."""
    p = sorted((p for p in e.parts if p.share >= least), key=lambda p: RING[p.fam]); s = sum(p.share for p in p)
    p = p[::-1] if e.order % 2 else p; at, out = 0, []
    for q in p: out.append((at / s, (at + q.share) / s, q)); at += q.share
    return out
def coarse(E, groups):
    """Neighbouring epochs taken together, for large colour fields: shares of the same plays, over a longer stretch."""
    out, size = [], len(E) / groups
    for g in range(groups):
        es = [e for i, e in enumerate(E) if int(i / size) == g]; fams = collections.defaultdict(list)
        for e in es:
            if e.vol:
                for p in e.parts: fams[p.fam].append(p)
        n = sum(p.plays for ps in fams.values() for p in ps) or 1; parts = []
        for f, ps in fams.items():
            w = sum(p.plays for p in ps); v = sum(p.vec * p.plays for p in ps) / w; parts.append(Part(f, w / n, w, v, colour(v)))
        c = object.__new__(Epoch); c.key, c.turn, c.order, c.parts = es[0].key, es[0].turn, g, sorted(parts, key=lambda p: -p.share); c.vol = float(np.mean([e.vol for e in es])); c.width = len(es) / len(E); out.append(c)
    return out
def compass(v):
    """Place of a mood in the picture: valence to the right, energy up, texture slightly up and to the left."""
    v = np.asarray(v); m = np.abs(v).max(); v = v * m ** .5 / m if m else v
    return np.array([v[0] - .42 * v[2], v[1] + .34 * v[2]]) / 1.45


def throw(E, plays, n):
    N, B, k = len(E), [], .008; E = sorted(E, key=lambda e: e.turn)
    wob = lambda x, y, r: (r * .10 * math.sin(3.1 * y + 1.7 * x + 1) + r * .05 * math.sin(7.3 * x - 4 * y), r * .10 * math.sin(2.7 * x - 1.9 * y + 2) + r * .05 * math.sin(6.1 * y + 5 * x))
    for c in coarse(E, 9):                                                  # the body: thick paint in large fields
        for a, b, p in ordered(c, .09) if c.vol else []:
            r, turn = .004, c.turn + (a + b) / 2 * c.width - .5 / N; end = (.15 + .19 * c.vol) * (.72 + .5 * rnd(c.key, p.fam, "body"))
            while r < end:
                w = max(.006, r * TAU * (b - a) * c.width * .56); x, y = polar(turn + (rnd(c.key, "lean") - .5) * .5 * r + .05 * math.sin(r * 14 + 6 * rnd(c.key, "sway")), r); dx, dy = wob(x, y, r); B.append((x + dx, y + dy, w * min(1, .35 + (end - r) / .05), p.rgb, .012)); r += max(.003, .09 * w)
    for e in E:
        if not e.vol: continue
        parts = ordered(e); top = max(p.share for _, _, p in parts); R0 = .17 + .17 * e.vol
        bend = (1 if rnd(e.key, "bend") < .5 else -1) * min(.10, e.move * .16)
        for a, b, p in parts:
            q = math.sqrt(p.share / top); reach = R0 + (.10 + .52 * e.vol) * q ** 1.4 - .05
            width, turn = (b - a) / N, e.turn + ((a + b) / 2 - .5) / N; neck = .0045 + .0125 * q * math.sqrt(e.vol) * min(1, 60 / N) ** .5
            r = .55 * R0
            while r < reach:
                full = r * TAU * width * .56; past = max(0, r - R0 * (.8 + .2 * q)) / (reach - R0 + .1)
                w = full if past == 0 else max(neck * (1 - .55 * past), full * math.exp(-past * 9) + neck * (1 - .55 * past) * (1 - math.exp(-past * 9)))
                x, y = polar(turn + bend * r * r, r); dx, dy = wob(x, y, r); B.append((x + dx, y + dy, w, p.rgb, 0)); r += max(.0022, .4 * w)
            tip = neck * (1.25 + .8 * rnd(e.key, p.fam, "tip")); x, y = polar(turn + bend * r * r, r); dx, dy = wob(x, y, r); B.append((x + dx, y + dy, tip, p.rgb, .001))
            for i in range(int(1 + 3.2 * q * e.vol)):                        # beads that broke off the jet
                r += tip * 2.2 + .012 + .05 * rnd(e.key, p.fam, "gap", i) * (1 + i); s = tip * (.85 - .18 * i) * (.5 + .6 * rnd(e.key, p.fam, "bead", i))
                x, y = polar(turn + bend * r * r + (rnd(e.key, p.fam, "side", i) - .5) * .01, r); dx, dy = wob(x, y, min(r, .8)); B.append((x + dx, y + dy, max(.0022, s), p.rgb, .001))
        for p in e.parts:                                                    # the rare families: fine spatter
            if p.share < .05:
                for i in range(1 + int(p.share * 60)):
                    x, y = polar(e.turn + (rnd(e.key, p.fam, "t", i) - .5) * 2.4 / N, R0 + .08 + .62 * rnd(e.key, p.fam, "r", i)); B.append((x, y, .0028 + .02 * math.sqrt(p.share) * rnd(e.key, p.fam, "s", i), p.rgb, .002))
    whole = coarse(E, 1)[0]                                                  # where it hit: the period's families as one puddle
    for p in whole.parts:
        if p.share < .12: continue
        c = compass(p.vec) * .09
        for i in range(4):
            a = TAU * rnd(p.fam, "puddle", i); w = .115 * math.sqrt(p.share); B.append((c[0] + w * .7 * math.cos(a), c[1] + w * .7 * math.sin(a), w * (.45 + .5 * rnd(p.fam, "puddle size", i)), p.rgb, .02))
    def fit(d): return .87 * d if d < .72 else .626 + .30 * math.tanh((d - .72) * 2.9)      # far jets slow down before the edge
    B = [(x * fit(q) / q, y * fit(q) / q, r * .9, c, z) for x, y, r, c, z in B for q in [math.hypot(x, y) + 1e-9]]
    D, best, col = liquid(B, n, k); x, y = grid(n); a = step(0, 2.5 / n, D)
    w = .021; t = 1 - np.clip(D / w, 0, 1); h = w * np.sqrt(np.clip(1 - t * t, 0, 1)) + .30 * np.clip(best, 0, .05) + .006 * noise(x, y, 7, 11) * step(0, .05, D)
    d, s = light(h, n, soft=3); img = shadow(paper(n), D > 0, n)
    return over(img, col * d[..., None] + s[..., None], a)


def crown(E, plays, n):
    N = len(E); el = math.radians(33); se, ce = math.sin(el), math.cos(el); half = n / 2; up = -.17
    zb = np.full((n, n), 9., F32); col = np.zeros((n, n, 3), F32); nor = np.zeros((n, n, 3), F32); nor[..., 2] = 1
    E = sorted(E, key=lambda e: e.turn); vol = np.array([e.vol for e in E])
    def smooth(t, sharp):                                                    # plays round the ring, as a soft curve
        u = (t * N) % N; o = 0; s = 0
        for d in range(-3, 4):
            j = np.floor(u).astype(int) + d; w = np.exp(-((u - j - .5) / sharp) ** 2); o = o + w * vol[j % N]; s = s + w
        return o / s
    fam = np.zeros((N, 256, 3), F32)
    for i, e in enumerate(E):
        fam[i] = PAPER
        for a, b, p in ordered(e, .03): fam[i, int(a * 256):max(int(a * 256) + 1, int(round(b * 256)))] = p.rgb
    big = np.zeros((16, 512, 3), F32); big[:] = PAPER
    for i, c in enumerate(coarse(E, 16)):
        for a, b, p in ordered(c, .05) if c.vol else []: big[i, int(a * 512):int(round(b * 512))] = p.rgb
    def put(P, Nn, C):                                                       # points with normals into the depth buffer
        X, Y, Z = P; sx = ((X + 1) * half).astype(int); sy = ((1 - (Y * se + Z * ce + up)) * half).astype(int); d = (Y * ce - Z * se).astype(F32)
        ok = (sx >= 0) & (sx < n) & (sy >= 0) & (sy < n); sx, sy, d = sx[ok], sy[ok], d[ok]; f = sy * n + sx
        o = np.lexsort((d, f)); f, first = np.unique(f[o], return_index=True); o = o[first]; keep = d[o] < zb.reshape(-1)[f]; f, o = f[keep], o[keep]
        zb.reshape(-1)[f] = d[o]; col.reshape(-1, 3)[f] = C[ok][o]; nor.reshape(-1, 3)[f] = Nn[ok][o]
    def cam(v): return np.stack([v[0], v[1] * se + v[2] * ce, -v[1] * ce + v[2] * se], -1)
    def ring(t, s):                                                          # wall: s 0 (pool) .. 1 (rim)
        v, a = smooth(t, .8), TAU * t
        ripple = .010 * np.sin(a * 23 + 2 * np.sin(a * 5)) + .007 * np.sin(a * 41 + 1)
        r = .43 + .10 * (1 - s) ** 3 + (.17 + .05 * v) * s ** 1.9 + ripple * s; z = (.055 + .33 * v) * s ** .85 * (1 + .05 * np.sin(a * 17 + 1))
        return np.stack([r * np.sin(a), r * np.cos(a), z])
    cols, e1, e2 = np.arange(int(7 * n)) / int(7 * n), 1e-3, 2e-3
    def paint(flow): return big[np.floor(flow * 16).astype(int) % 16, ((flow * 16) % 1 * 512).astype(int)]
    for turns in np.array_split(cols, 48):                                   # slice by slice, to spare the memory
        T, S = [a.ravel() for a in np.meshgrid(turns, np.linspace(0, 1, int(.8 * n)))]
        q = np.cross(ring(T + e1, S) - ring(T - e1, S), ring(T, np.minimum(S + e2, 1)) - ring(T, np.maximum(S - e2, 0)), axis=0); q /= np.linalg.norm(q, axis=0) + 1e-12
        M = cam(q); M[M[:, 2] < 0] *= -1; put(ring(T, S), M, paint(T + .006 * np.sin(S * 5 + TAU * 9 * T)))
        # the pool in the middle, with rings running through it, and the skirt outside
        T, R = [a.ravel() for a in np.meshgrid(turns, np.linspace(0, .56, int(.6 * n)))]; a = TAU * T
        slope = .34 * np.cos(R * 62) * np.exp(-((R - .22) / .16) ** 2); q = np.stack([-slope * np.sin(a), -slope * np.cos(a), np.ones_like(a)]); q /= np.linalg.norm(q, axis=0)
        put(np.stack([R * np.sin(a), R * np.cos(a), np.zeros_like(a)]), cam(q), paint(T + .30 * (1 - R / .56) ** 2 + .006 * np.sin(TAU * 9 * T)))
    def ball(p, r, c):
        X, Y = p[0], p[1] * se + p[2] * ce + up; d = p[1] * ce - p[2] * se; i0, i1 = int((X - r + 1) * half), int((X + r + 1) * half) + 2; j0, j1 = int((1 - Y - r) * half), int((1 - Y + r) * half) + 2
        if i0 < 0 or j0 < 0 or i1 > n or j1 > n: return
        dx, dy = np.meshgrid((np.arange(i0, i1) + .5) / half - 1 - X, 1 - (np.arange(j0, j1) + .5) / half - Y); q = r * r - dx * dx - dy * dy; z = np.sqrt(np.maximum(q, 0))
        w = (q > 0) & (d - z < zb[j0:j1, i0:i1]); zb[j0:j1, i0:i1][w] = (d - z)[w]; col[j0:j1, i0:i1][w] = c; nor[j0:j1, i0:i1][w] = (np.stack([dx, dy, z], -1) / r)[w]
    drops = []
    for i in range(int(TAU * .65 / .0008)):                                  # the thick rim
        t = i / int(TAU * .65 / .0008); p = ring(np.array([t]), np.array([1.]))[:, 0]; ball(p, .0085 + .002 * math.sin(t * 58), big[int((t + .006 * math.sin(5 + TAU * 9 * t)) * 16) % 16, int((t + .006 * math.sin(5 + TAU * 9 * t)) * 16 % 1 * 512)])
    for i, e in enumerate(E):
        if not e.vol: continue
        for a, b, q in ordered(e, .12):
            t = (i + (a + b) / 2) / N; p = ring(np.array([t]), np.array([1.]))[:, 0]; v0 = p - ring(np.array([t]), np.array([.93]))[:, 0]; v0 /= np.linalg.norm(v0); v0[2] += .35; v0 /= np.linalg.norm(v0)
            out = np.array([math.sin(TAU * t), math.cos(TAU * t), 0]); L = (.03 + .20 * e.vol) * q.share ** .5; r0 = .0085 + .008 * q.share * min(1, 60 / N); s = 0
            fly = lambda s: p + v0 * s + out * s * s * .5 - np.array([0, 0, .9 * s * s])
            while s < L: ball(fly(s), r0 * (1.25 - .75 * s / L), q.rgb); s += .0018
            ball(fly(L), r0 * (.95 + .5 * rnd(e.key, q.fam, "tip")), q.rgb)
            for j in range(int(.6 + 3 * q.share * e.vol + rnd(e.key, q.fam, "n"))):
                s = L + .035 + (.05 + .09 * rnd(e.key, q.fam, "gap", j)) * (j + .4); drops.append((fly(s), r0 * (.9 - .17 * j) * (.55 + .7 * rnd(e.key, q.fam, "bead", j)), q.rgb))
        for q in e.parts:                                                    # the rare families: small drops on the floor
            if .012 < q.share < .12:
                rr = .72 + .24 * rnd(e.key, q.fam, "floor"); a = TAU * (i + rnd(e.key, q.fam, "a")) / N; drops.append((np.array([rr * math.sin(a), rr * math.cos(a), .006]), .004 + .03 * q.share ** .6, q.rgb))
    for d in drops: ball(*d)
    x, y = grid(n); fy = (y - up) / se; R = np.sqrt(x * x + fy * fy)             # contact shadow on the paper
    img = paper(n) * (1 - .5 * np.exp(-np.clip(R - .5, 0, 9) / .10))[..., None] ** np.array([.8, 1, 1.25], F32)
    for p, r, c in drops:
        X, Y = p[0] + .3 * p[2], (p[1] - .3 * p[2]) * se + up; m = r * 3; i0, i1, j0, j1 = [min(n, max(0, int(v))) for v in ((X - m + 1) * half, (X + m + 1) * half, (1 - Y - m) * half, (1 - Y + m) * half)]
        g = np.exp(-(((x[j0:j1, i0:i1] - X) / r) ** 2 + ((y[j0:j1, i0:i1] - Y) / r / .6) ** 2) / 1.6); img[j0:j1, i0:i1] *= (1 - .32 * g)[..., None]
    d, s = shade(nor[..., 0], nor[..., 1], nor[..., 2]); hit = zb < 9
    return np.where(hit[..., None], col * d[..., None] + s[..., None], img)


def marble(E, plays, n):
    x, y = grid(n); total = sum(e.plays for e in E if e.vol); x, y = x.copy(), y.copy()
    # the pull at the end: jets outward, back between them. The flow has no divergence, so it keeps every area.
    jets = [(e.turn, e.vol, e.key) for e in E if e.vol]; m = 1024; th = (np.arange(m) + .5) / m; g = np.zeros(m)
    for t, v, key in jets:
        d = (th - t - .3 / len(E) * rnd(key, "jet") + .5) % 1 - .5; g += v * (.10 + rnd(key, "jet2") ** 3) * np.exp(-(d / .011) ** 2)
    g -= g.mean(); g /= np.abs(g).max(); psi = np.cumsum(g) / m * TAU; psi -= psi.mean()
    def look(tab, t): u = (t % 1) * m - .5; i = np.floor(u).astype(np.int32); f = u - i; return (tab[i % m] * (1 - f) + tab[(i + 1) % m] * f).astype(F32)
    steps = 40
    for _ in range(steps):                                                   # stream function r^p * psi(angle)
        r = np.sqrt(x * x + y * y) + 1e-5; t = np.arctan2(x, y) / TAU; z = (r / .80) ** 8; q = 1.25 * r ** 2.2 / (1 + z); dq = 1.25 * r ** 1.2 * (2.2 / (1 + z) - 8 * z / (1 + z) ** 2)
        vr, vt = q / r * look(g, t), -dq * look(psi, t); ux, uy = x / r, y / r
        wx = .20 * (noise(x, y + .01, 1.7, 21, 2) - noise(x, y - .01, 1.7, 21, 2)) / .02 * .10; wy = -.20 * (noise(x + .01, y, 1.7, 21, 2) - noise(x - .01, y, 1.7, 21, 2)) / .02 * .10
        x = x - (vr * ux + vt * uy + wx) / steps; y = y - (vr * uy - vt * ux + wy) / steps
    drops, flung = [], []
    for e in E:
        if e.future: continue
        if not e.vol: drops.append((0., 0., .030, None)); continue           # a pause: a drop of clear water
        for p in sorted(e.parts, key=lambda p: RING[p.fam]):
            r = .54 * math.sqrt(p.plays / total)
            if r < .004: continue
            for i in range(3 if p is e.parts[0] else 0):                     # some of its ink flies off, and is missing here
                q = r * (.08 + .22 * rnd(e.key, "flung", i) ** 2); f = .60 + .36 * rnd(e.key, "far", i); a = polar(e.turn + (rnd(e.key, "aim", i) - .5) * .05, f)
                if q > .002: flung.append((*a, q, p.rgb)); r = math.sqrt(r * r - q * q)
            c = compass(p.vec) * .13; drops.append((c[0] + .20 * (rnd(e.key, p.fam, "x") - .5), c[1] + .20 * (rnd(e.key, p.fam, "y") - .5), r, p.rgb))
    col = np.zeros((n * n, 3), F32); hit = np.zeros(n * n, bool); live = np.arange(n * n); x, y = x.ravel(), y.ravel()
    for cx, cy, r, c in reversed(drops):                                     # each drop pushed all earlier ink aside
        dx, dy = x - F32(cx), y - F32(cy); d2 = dx * dx + dy * dy; inn = d2 < r * r
        if c is not None: col[live[inn]] = c * (1 - .30 * step(.86, 1, np.sqrt(d2[inn]) / r))[:, None].astype(F32); hit[live[inn]] = True
        o = ~inn; f = np.sqrt(1 - F32(r * r) / d2[o]); live = live[o]; x, y = F32(cx) + dx[o] * f, F32(cy) + dy[o] * f
    col, hit = col.reshape(n, n, 3), hit.reshape(n, n); X, Y = grid(n); base = paper(n)
    for cx, cy, r, c in flung:
        w = np.hypot(X - cx, Y - cy) < r; w &= ~hit; col[w] = c; hit |= w
    grain = 1 + .05 * noise(X, Y, 60, 31, 3) + .05 * noise(X, Y, 5, 32, 2); edge = blur(hit.astype(F32), .004 * n)
    ink = col * grain[..., None] * (1 - .25 * (1 - step(.5, 1, edge)))[..., None]
    return np.where(hit[..., None], ink * .97 + base * .03, base)


def bloom(E, plays, n):
    x, y = grid(n); h = n / 2; total = sum(e.plays for e in E if e.vol); dens = np.zeros((n, n, 3), F32); gran = 1 + .22 * noise(x, y, 90, 41, 3) + .16 * noise(x, y, 14, 42, 2)
    wx, wy = .055 * noise(x, y, 3.2, 43, 4), .055 * noise(x, y, 3.2, 44, 4)
    def wash(cx, cy, r, rgb, key, rays, wet, strength):
        m = r * 2.7 + .1; i0, i1, j0, j1 = [min(n, max(0, int(v))) for v in ((cx - m + 1) * h, (cx + m + 1) * h, (1 - cy - m) * h, (1 - cy + m) * h)]
        if i0 >= i1 or j0 >= j1: return
        b = np.s_[j0:j1, i0:i1]; w = min(1, r / .10); dx, dy = x[b] + wx[b] * w - cx, y[b] + wy[b] * w - cy; d = np.sqrt(dx * dx + dy * dy); t = np.arctan2(dx, dy); R = np.full_like(d, r)
        for i in range(rays):                                                # fingers, longer away from the middle of the picture
            a = TAU * rnd(key, "a", i); away = math.cos(a - math.atan2(cx, cy)); q = np.abs((t - a + math.pi) % TAU - math.pi)
            R += r * (.10 + 1.5 * rnd(key, "l", i) ** 3 * (1 + .8 * away)) * np.exp(-(q / (.035 + .10 * rnd(key, "w", i))) ** 1.5)
        s = (R - d) / r; a = step(0, .02 + .25 * wet, s); rim = np.exp(-(np.clip(s, 0, 9) / .05) ** 1.2) * a * (1 - wet)
        p = -np.log(np.clip(rgb / PAPER, .012, 1)) * strength                        # pigment as absorption
        A = (a * (.42 + .75 * rim + .35 * np.clip(s, 0, 1)) * gran[b])[..., None]; dens[b] = dens[b] * (1 - .72 * a[..., None]) + p * A + .0
    for e in E:
        if not e.vol: continue
        for p in reversed(e.parts):
            if p.plays / total < .0004: continue
            key = f"{e.key}|{p.fam}"; r = .90 * math.sqrt(p.plays / total); c = compass(p.vec); out = c / (np.linalg.norm(c) + 1e-6)
            c = c * (.25 + .75 * rnd(key, "far")) + (rnd(key, "x") - .5) * .42 * np.array([out[1], -out[0]])
            wash(c[0], c[1], r, p.rgb, key, 9, .55 * rnd(key, "wet") ** 2, 1.12)
            for i in range(int(2 + 60 * r)):                                 # spatter flies on, away from the middle
                f = .06 + .5 * rnd(key, "fly", i) ** 1.6; z = (rnd(key, "z", i) - .5) * .9; dirx, diry = out[0] * math.cos(z) + out[1] * math.sin(z), out[1] * math.cos(z) - out[0] * math.sin(z)
                wash(c[0] + dirx * (r + f), c[1] + diry * (r + f), r * (.03 + .13 * rnd(key, "size", i) ** 3) + .0015, p.rgb, f"{key}{i}", 0, 0, .95)
    return paper(n) * np.exp(-dens)


def spray(E, plays, n):
    start = E[0].start; days = collections.defaultdict(list)
    span = {52: 1, 60: 7}.get(len(E), 28)                                    # days per throw
    for u, v in plays:
        if v and day(u) >= start: days[day(u) - dt.timedelta(day(u).toordinal() % span)].append(v)
    total = sum(map(len, days.values())); unit = .48 / math.sqrt(total); B = []
    for d in sorted(days):
        g = collections.defaultdict(list)
        for v in days[d]: g[family(v)].append(v)
        turn = (d.timetuple().tm_yday - 1) / 366
        for f, vs in sorted(g.items()):
            r = max(.0016, unit * math.sqrt(len(vs)) * 1.25); c = colour(np.mean(vs, 0)); key = f"{d}|{f}"; u = rnd(key, "far")
            small = min(1, (.006 / r) ** .7); far = .07 + (.30 + .60 * small) * u ** (1.7 - .6 * small)      # small drops fly further
            B.append((far, r, turn + (rnd(key, "side") - .5) * max(.012, span / 366), c, key))
    B.sort(key=lambda b: (-b[1], b[4])); img = paper(n); h = n / 2; X, Y = grid(n)
    for far, r, turn, c, key in B:                                           # a drop with a tail back to the middle
        x1, y1 = polar(turn, far); tail = min(far, r * (2 + 7 * rnd(key, "tail") ** 2) + .55 * far * (rnd(key, "ray") > .93)); x0, y0 = polar(turn, far - tail); m = r + .002
        i0, i1, j0, j1 = [min(n, max(0, int(v))) for v in ((min(x0, x1) - m + 1) * h, (max(x0, x1) + m + 1) * h + 2, (1 - max(y0, y1) - m) * h, (1 - min(y0, y1) + m) * h + 2)]
        dx, dy = X[j0:j1, i0:i1] - x0, Y[j0:j1, i0:i1] - y0; ux, uy = (x1 - x0) / tail, (y1 - y0) / tail; t = np.clip((dx * ux + dy * uy) / tail, 0, 1); d = np.hypot(dx - ux * t * tail, dy - uy * t * tail)
        img[j0:j1, i0:i1][d < r * (.08 + .92 * t ** 1.6)] = c
    return img


def rich(c):
    """The same hue as oil paint: deeper and fuller."""
    l = oklab(np.asarray(c, float)); l[0] = l[0] * .96 - .01; k = 1.30
    while k > .5:                                                            # as full as the screen allows without turning orange into red
        q = np.linalg.inv(M1) @ (np.linalg.inv(M2) @ (l * [1, k, k])) ** 3
        if q.min() >= -.002 and q.max() <= 1.002: break
        k -= .02
    return np.clip(q, 0, 1)


def oil_sheet(n, shoot, hits=False):
    """Thick oil paint in one sheet. shoot(daub, spatter) places the paint; every point ends up with one owner.
    hits: the paint bursts from the middle of each daub and leaves a rim, instead of following one big stroke."""
    x, y = grid(n); h = n / 2
    wx, wy = .060 * noise(x, y, 2.6, 61, 4), .060 * noise(x, y, 2.6, 62, 4); qx, qy = x + wx, y + wy
    l = np.sqrt(qx * qx + qy * qy) + 1e-6; f = np.where(l > .62, .62 + .33 * np.arctanh(np.clip((l - .62) / .33, 0, .995)), l) / l; qx, qy = qx * f, qy * f      # far fingers slow down before the edge
    best = np.zeros((n, n), F32); own = np.full((n, n), -1, np.int32); C = []; at = []
    def daub(cx, cy, r, rgb, key, rays=11, stretch=(0, 0, 1), cover=False, wild=1.):   # Bloom's blot. A point belongs to the daub it is deepest in, or with cover to the latest
        m = r * (4.6 if rays else 1.05 * stretch[2]) + .07; i0, i1, j0, j1 = [min(n, max(0, int(v))) for v in ((cx - m + 1) * h, (cx + m + 1) * h + 1, (1 - cy - m) * h, (1 - cy + m) * h + 1)]
        if i0 >= i1 or j0 >= j1: return
        b = np.s_[j0:j1, i0:i1]
        if rays:
            dx, dy = qx[b] - cx, qy[b] - cy; d = np.sqrt(dx * dx + dy * dy); t = np.arctan2(dx, dy); R = np.full_like(d, r * .9)
            for i in range(rays):
                a = TAU * rnd(key, "a", i); away = math.cos(a - math.atan2(cx, cy)); w = .035 + .13 * rnd(key, "w", i); z = np.abs((t - a + math.pi) % TAU - math.pi)
                R += r * wild * (.12 + 2.1 * rnd(key, "l", i) ** 3 * (1 + .8 * away)) * np.exp(-(z / w) ** 1.5)
            s = (R - d) / r ** .45                                           # large daubs hold their ground: large colour fields
        else:
            u, v, l = stretch; dx, dy = x[b] + .3 * wx[b] - cx, y[b] + .3 * wy[b] - cy; p, q = dx * u + dy * v, dy * u - dx * v; f = np.where(p < 0, l, 1); s = (r - np.sqrt((p / f) ** 2 + (q * (1 + .5 * np.clip(-p / (l * r), 0, 1))) ** 2)) / r ** .45
        w = s > (0 if cover else best[b]); best[b][w] = s[w]; own[b][w] = len(C); C.append(rich(rgb)); at.append((cx, cy, r))
    fly = []; shoot(daub, lambda *a: fly.append(a)); big = len(C)
    for a in fly: daub(*a)                                                   # spatter after the daubs, so the index tells them apart
    C, at = np.array(C, F32), np.array(at, F32); hit = own >= 0; o = np.where(hit, own, 0)
    # the brush: outward from the middle inside a daub, towards its own fingers near its edge
    dx, dy, r = qx - at[o, 0], qy - at[o, 1], at[o, 2]; R = np.sqrt(qx * qx + qy * qy) + .05; turnby = (.5 if hits else 1.1) * noise(x, y, 2.1, 63, 2)
    out = .12 if hits else .8; ux, uy = 1.3 * dx / r + out * qx / R, 1.3 * dy / r + out * qy / R; ux, uy = ux * np.cos(turnby) - uy * np.sin(turnby), ux * np.sin(turnby) + uy * np.cos(turnby)
    ux, uy = blur(ux, n / 160), blur(uy, n / 160); l = np.sqrt(ux * ux + uy * uy) + 1e-6; ux, uy = ux / l, uy / l
    def bristle(seed, size, length): a = drag(blur(np.random.RandomState(seed).rand(n, n).astype(F32) - .5, n * size), ux, uy, length * n); return a / a.std()
    hair, tuft = bristle(71, .0009, .03), bristle(72, .0040, .055)
    # wet in wet: bristles carry whole streaks of a colour over the border, nothing is mixed
    shift = np.clip(.0055 * tuft + .0035 * hair, -.018, .018) * n * (.45 if hits else 1); jj, ii = np.mgrid[0:n, 0:n]
    a, b = np.clip(jj - (shift * uy).astype(int), 0, n - 1), np.clip(ii + (shift * ux).astype(int), 0, n - 1); o2 = np.where(own[a, b] >= 0, own[a, b], o)
    cover = blur(hit.astype(F32), .0035 * n); lone = own >= big; a = np.where(lone, 1, step(.42, .58, cover + .05 * hair * (cover > .25)))       # edges fray along the bristles
    border = np.zeros((n, n), F32); border[1:, 1:] = (own[1:, 1:] != own[:-1, 1:]) | (own[1:, 1:] != own[1:, :-1]); border = np.minimum(1, blur(border, .0035 * n) * .0035 * n * 2)
    deep = np.clip(2 * blur(hit.astype(F32), .006 * n) - 1, 0, 1); body = np.sqrt(np.clip(2 * cover - 1, 0, 1)); body = np.where(lone, np.maximum(body, 1.1 * np.sqrt(np.clip(best / np.maximum(at[o, 2], 1e-4) ** .55, 0, 1)) * np.minimum(1, at[o, 2] / .012)), body)
    z = .012 * body + (.35 + .65 * deep) * (.0044 * tuft + .0014 * hair) + .006 * border * deep + .010 * noise(x, y, 11, 64, 2) * deep
    if hits: d = np.sqrt(dx * dx + dy * dy) / r; z = z + (.010 * np.exp(-((d - .86) / .16) ** 2) - .006 * np.exp(-(d / .5) ** 2)) * deep * ~lone
    gy, gx = np.gradient(blur(z, .0006 * n), 2 / n); nz = 1 / np.sqrt(gx * gx + gy * gy + 1); L = np.array([-.52, .60, .60]) / np.linalg.norm([-.52, .60, .60]); H = L + [0, 0, 1]; H /= np.linalg.norm(H)
    diff = np.clip((-gx * L[0] + gy * L[1] + L[2]) * nz, 0, 1); spec = np.clip((-gx * H[0] + gy * H[1] + H[2]) * nz, 0, 1)
    pig = C[np.where(hit, o2, 0)] * (1 + np.clip(.10 * tuft + .06 * hair, -.35, .35))[..., None]
    img = pig * (.22 + 1.22 * diff)[..., None] + (.34 * spec ** 70 + .015 * spec ** 10)[..., None]
    return over(shadow(paper(n), hit, n, .009, .007, .5), img, a)


def oil(E, plays, n):
    N = len(E); G = {52: 13, 60: 20}.get(N, N // 4); E = sorted(E, key=lambda e: e.turn)      # slices of 4 weeks, a quarter, a year
    def shoot(daub, spatter):
        total = sum(e.plays for e in E if e.vol); jobs = []
        for g in range(G):
            es = [e for e in E[g * N // G:(g + 1) * N // G] if e.vol]; fams = collections.defaultdict(list)
            for e in es:
                for p in e.parts: fams[p.fam].append(p)
            for f, ps in fams.items():
                w = sum(p.plays for p in ps); jobs.append((w / total, g, f, colour(sum(p.vec * p.plays for p in ps) / w), es[0].key))
        for w, g, f, rgb, k in sorted(jobs, key=lambda j: (-j[0], j[1], j[2])):
            key = f"{k}|{f}"; r = .74 * math.sqrt(w)
            if r < .010: continue
            far = .12 + .36 * rnd(key, "far"); turn = (g + .5 + (rnd(key, "side") - .5) * .8) / G; daub(*polar(turn, far), r, rgb, key)
            for i in range(int(3 + 120 * r)):   # spatter: thrown on, away from the middle
                u = min(1.1, -.21 * math.log(1 - .995 * rnd(key, "fly", i))) * (.55 + .9 * rnd(key, "throw")); z = turn + (rnd(key, "z", i) - .5) * .16; R = far + r * 1.1 + .03 + .75 * u; px, py = polar(z, R)
                spatter(px, py, r * (.025 + .17 * rnd(key, "size", i) ** 4) * (1 - .4 * u) + .0016, rgb, key, 0, (math.sin(TAU * z), math.cos(TAU * z), 1 + 4 * rnd(key, "tail", i) ** 4))
    return oil_sheet(n, shoot)


def oilball(E, plays, n, balls=120):
    """No clock: a fixed number of balls, dealt out by share of plays. Ball number k of a family always hits the same spot,
    so new listening swaps single balls. Every listener and period has a pattern of their own."""
    ps = [p for e in E for p in (e.parts if e.vol else [])]; total = sum(p.plays for p in ps); seed = f"{plays[0][0]}|{len(E) if len(E) in (52, 60) else 'all'}"; shots = []
    for f in range(8):
        g = [p for p in ps if p.fam == f]; w = sum(p.plays for p in g)
        if w: rgb = colour(sum(p.vec * p.plays for p in g) / w); shots += [(rnd(seed, f, k, "order"), f"{seed}|{f}|{k}", rgb) for k in range(int(w / total * balls + .5))]
    def shoot(daub, spatter):
        for _, key, rgb in sorted(shots, key=lambda s: s[:2]):               # loaded and fired in shuffled order
            far, turn = .33 * math.sqrt(-2 * math.log(1 - .955 * rnd(key, "far"))), rnd(key, "turn"); cx, cy = polar(turn, far); r = .076 * (.75 + .5 * rnd(key, "size"))
            daub(cx, cy, r, rgb, key, 13, cover=True, wild=.62)
            for i in range(12):
                z, d = rnd(key, "z", i), r * (1.4 + 2.6 * rnd(key, "fly", i) ** 2); dx, dy = polar(z, d)
                spatter(cx + dx, cy + dy, r * (.03 + .16 * rnd(key, "drop", i) ** 3), rgb, key, 0, (math.sin(TAU * z), math.cos(TAU * z), 1 + 3 * rnd(key, "tail", i) ** 3))
    return oil_sheet(n, shoot, hits=True)


STYLES = dict(burst=burst, paintball=paintball, oil=oil, oilball=oilball, throw=throw, crown=crown, marble=marble, bloom=bloom, spray=spray)


if __name__ == "__main__":
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--user"); ap.add_argument("--style", default=",".join(STYLES)); ap.add_argument("--period", default="all,5y,1y")
    ap.add_argument("--size", type=int, default=1000); ap.add_argument("--until", help="YYYY-MM-DD: as if listening had stopped there"); ap.add_argument("--out", type=pathlib.Path)
    a = ap.parse_args(); out = a.out or library(a.user) / "splash"
    P = load(a.user, dt.datetime.fromisoformat(a.until + "T23:59:59+00:00").timestamp() if a.until else None)
    for period in a.period.split(","):
        E = epochs(P, period)
        for s in a.style.split(","): png(out / f"{s}_{period}.png", STYLES[s](E, P, a.size * 2), 2); print(f"{s} {period} -> {out / f'{s}_{period}.png'}", flush=True)
