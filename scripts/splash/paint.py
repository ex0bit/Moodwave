"""Splash prototypes: listening data per epoch, colours, and a small paint engine (numpy only).

Everything is deterministic. Where a splash needs irregularity (a droplet's distance, a rough edge), it comes from a
hash of the calendar date and the family, never from a running random state: new listening leaves older parts alone."""
import binascii, collections, csv, datetime as dt, hashlib, math, pathlib, re, sqlite3, struct, sys, zlib
import numpy as np
sys.path[:0] = [str(p) for p in pathlib.Path(__file__).resolve().parents[1].iterdir() if p.is_dir()]  # scripts/*
from moodwave_paths import library, newest_baseline
from norm_v1 import track_key

F32 = np.float32
SEP = re.compile(r",\s+|\s+&\s+|\s+x\s+|\s+(?:feat\.?|ft\.?|featuring|with|vs\.?)\s+", re.I)   # as build_epochs.py
DAY = 86400


# ---- colour: gravity wells in OKLab (rendering-spec §1)
def srgb(h): return np.array([int(h[i:i + 2], 16) for i in (1, 3, 5)]) / 255
def lin(c): return np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
def unlin(c): c = np.clip(c, 0, 1); return np.where(c <= .0031308, c * 12.92, 1.055 * c ** (1 / 2.4) - .055)
M1 = np.array([[.4122214708, .5363325363, .0514459929], [.2119034982, .6806995451, .1073969566], [.0883024619, .2817188376, .6299787005]])
M2 = np.array([[.2104542553, .7936177850, -.0040720468], [1.9779984951, -2.4285922050, .4505937099], [.0259040371, .7827717662, -.8086757660]])
def oklab(l): return M2 @ np.cbrt(M1 @ l)
def unlab(o): return np.clip(np.linalg.inv(M1) @ (np.linalg.inv(M2) @ o) ** 3, 0, 1)
#            ---        --+        -+-        -++        +--        +-+        ++-        +++
CORNERS = ["#02258d", "#373c46", "#dd0023", "#01e816", "#f9b934", "#9203fb", "#fe670a", "#9c98fe"]
NAMES = ["Nostalgia", "Void", "Catharsis", "Friction", "Serenity", "Euphoria", "Adrenaline", "Triumph"]
LABS = [oklab(lin(srgb(c))) for c in CORNERS]
BROWN, PAPER = oklab(lin(srgb("#6b4a2b"))), lin(srgb("#efe2c4"))
# order round the splash: families that differ in one sign sit next to each other
RING = {f: i for i, f in enumerate([0, 1, 5, 4, 6, 7, 3, 2])}


def colour(v, hold=.42):
    """Linear RGB of a point in the cube. hold < 1 moves it towards its corner (the River's 'corner to centre')."""
    v = np.asarray(v, float); m = np.abs(v).max()
    if m > 0: v = v * m ** hold / m
    p = (v + 1) / 2
    for _ in range(2): p = p * p * (3 - 2 * p)
    lab = sum(LABS[i] * (p[0] if i & 4 else 1 - p[0]) * (p[1] if i & 2 else 1 - p[1]) * (p[2] if i & 1 else 1 - p[2]) for i in range(8))
    w = math.exp(-(v @ v) / .22 ** 2)
    return unlab(lab * (1 - w) + BROWN * w)


def family(v): return (v[0] >= 0) * 4 + (v[1] >= 0) * 2 + (v[2] >= 0)


def rnd(*key):
    """A number in 0..1 that depends on the key alone."""
    return int.from_bytes(hashlib.sha256("|".join(map(str, key)).encode()).digest()[:6], "big") / 2 ** 48


# ---- data
Part = collections.namedtuple("Part", "fam share plays vec rgb")
class Epoch:
    def __init__(s, key, turn, plays, vecs, order):
        s.key, s.turn, s.plays, s.order = key, turn, plays, order     # turn: 0..1 clockwise from 12
        groups = collections.defaultdict(list)
        for v in vecs: groups[family(v)].append(v)
        n = max(1, len(vecs))
        s.parts = sorted((Part(f, len(g) / n, plays * len(g) / n, np.mean(g, 0), colour(np.mean(g, 0))) for f, g in groups.items()), key=lambda p: (-p.share, p.fam))
        s.mean = np.mean(vecs, 0) if vecs else None
        s.vol = s.move = 0.


def load(user=None, until=None):
    home = library(user)
    base = newest_baseline(home)
    with open(home / "baselines" / base / "track_vectors_merged.csv", encoding="utf-8") as f:
        scores = {r["track_key"]: tuple(float(r[a]) for a in "vet") for r in csv.DictReader(f)}
    con = sqlite3.connect(f"file:{home / 'scrobbles.db'}?mode=ro", uri=True)
    rows = con.execute("SELECT uts, artist, track FROM scrobbles ORDER BY uts, artist, track").fetchall(); con.close()
    seen, out = {}, []
    for u, a, t in rows:
        if until and u > until: break
        if (a, t) not in seen:
            s = scores.get(track_key(a, t)) or scores.get(track_key(SEP.split(a)[0], t))
            seen[a, t] = s if s and any(s) else None          # 0/0/0 = no score: unknown, not neutral
        out.append((u, seen[a, t]))
    return out


def day(u): return dt.datetime.fromtimestamp(u, dt.timezone.utc).date()


def epochs(plays, period):
    """1y: weeks on a year clock (January at 12). 5y: months on a five-year clock. Both are fixed dials: a new week
    takes the place of the one a full turn earlier, nothing else moves. all: quarters from the first one on, on a dial of
    whole five-year blocks, so new quarters grow into the open wedge before 12."""
    last = day(plays[-1][0]); first = day(plays[0][0])
    if period == "1y": key, dial = lambda d: d.year * 52 + min(51, (d.timetuple().tm_yday - 1) // 7), 52     # the last week is longer
    elif period == "5y": key, dial = lambda d: d.year * 12 + d.month - 1, 60
    else: key, dial = lambda d: d.year * 4 + (d.month - 1) // 3, 0
    start = key(last) - dial + 1 if dial else key(first); n = key(last) - start + 1
    if not dial: n = -(-n // 20) * 20                           # whole five-year blocks: the rest of the dial is still to come
    bins = [start + i for i in range(n)]
    got = {b: [0, []] for b in bins}
    for u, v in plays:
        k = key(day(u))
        if k in got:
            got[k][0] += 1
            if v: got[k][1].append(v)
    # numbered by the calendar, not from the start of the window: that is what keeps the older parts in place
    E = [Epoch(f"{period}{b}", b % dial / dial if dial else (b - start) / n, *got[b], b) for b in bins]
    for e in E: e.start = dt.date(e.order // 52, 1, 1) + dt.timedelta(7 * (e.order % 52)) if period == "1y" else dt.date(e.order // 12, e.order % 12 + 1, 1) if period == "5y" else dt.date(e.order // 4, e.order % 4 * 3 + 1, 1)
    for e in E: e.future = e.start > last
    counts = sorted(e.plays for e in E if e.plays); top = counts[int(.95 * (len(counts) - 1))]
    prev = None
    for e in E:
        e.vol = min(1.25, (e.plays / top) ** .6) if e.parts and e.plays >= 8 else 0.
        e.move = float(np.linalg.norm(e.mean - prev)) if prev is not None and e.mean is not None else 0.
        prev = e.mean if e.mean is not None else prev
    return E


# ---- picture helpers: arrays are n x n, coordinates -1..1, y up
def grid(n):
    a = ((np.arange(n) + .5) / n * 2 - 1).astype(F32)
    return np.meshgrid(a, -a)


def noise(x, y, scale, seed, octaves=3):
    """Smooth value noise, about -1..1."""
    out, amp, tot = 0, 1., 0
    for o in range(octaves):
        T = np.random.RandomState(seed * 101 + o).rand(256, 256).astype(F32) * 2 - 1      # RandomState: a frozen stream
        u, v = x * scale * 2 ** o + 91.7, y * scale * 2 ** o + 47.3
        i, j = np.floor(u).astype(np.int32), np.floor(v).astype(np.int32); f, g = u - i, v - j
        f, g = f * f * (3 - 2 * f), g * g * (3 - 2 * g); i &= 255; j &= 255; i1, j1 = (i + 1) & 255, (j + 1) & 255
        out = out + amp * ((T[j, i] * (1 - f) + T[j, i1] * f) * (1 - g) + (T[j1, i] * (1 - f) + T[j1, i1] * f) * g); tot += amp; amp *= .5
    return out / tot * 1.5


def blur(a, r):
    """Three box blurs, close to a Gaussian; r in pixels."""
    r = max(1, int(round(r)))
    for ax in (0, 1) * 3:
        p = [(0, 0)] * a.ndim; p[ax] = (r + 1, r)
        c = np.cumsum(np.pad(a, p, mode="edge"), ax, dtype=np.float64); m = c.shape[ax]
        a = ((np.take(c, range(2 * r + 1, m), ax) - np.take(c, range(0, m - 2 * r - 1), ax)) / (2 * r + 1)).astype(F32)
    return a


def step(a, b, x): t = np.clip((x - a) / (b - a), 0, 1); return t * t * (3 - 2 * t)


def paper(n):
    x, y = grid(n)
    return PAPER.astype(F32) * (1 + .012 * noise(x, y, 160, 5, 2) + .012 * noise(x, y, 3, 6, 2))[..., None]


def liquid(blobs, n, k):
    """Circles (x, y, r, rgb, layer) that flow into each other like liquid. Returns the depth below the surface
    (> 0 inside), how far inside its own circle each pixel is, and its colour: the nearest circle's, cleanly cut."""
    F, best = np.zeros((n, n), F32), np.full((n, n), -9, F32); col = np.zeros((n, n, 3), F32); h = n / 2
    for x, y, r, c, z in blobs:
        m = r + 5 * k; i0, i1 = max(0, int((x - m + 1) * h)), min(n, int((x + m + 1) * h) + 2); j0, j1 = max(0, int((1 - y - m) * h)), min(n, int((1 - y + m) * h) + 2)
        if i0 >= i1 or j0 >= j1: continue
        dx = (np.arange(i0, i1, dtype=F32) + .5) / h - 1 - x; dy = 1 - (np.arange(j0, j1, dtype=F32) + .5) / h - y
        s = r - np.sqrt(dx * dx + (dy * dy)[:, None])
        F[j0:j1, i0:i1] += np.exp(np.minimum(s / k, 30))
        b = best[j0:j1, i0:i1]; w = s + z > b; b[w] = s[w] + z; col[j0:j1, i0:i1][w] = c
    return k * np.log(F + 1e-12), best, col


def drag(a, ux, uy, length, steps=22):
    """Average of a along the flow (ux, uy), both ways: what a brush does to paint. length in pixels, one way."""
    n = a.shape[0]; j, i = np.mgrid[0:n, 0:n].astype(F32); out = a.astype(F32).copy(); st = F32(length / steps)
    for sign in (1, -1):
        x, y = i.copy(), j.copy()
        for _ in range(steps):
            k = np.clip(y + .5, 0, n - 1).astype(np.int32) * n + np.clip(x + .5, 0, n - 1).astype(np.int32)
            x += sign * st * ux.reshape(-1)[k]; y -= sign * st * uy.reshape(-1)[k]
            out += a.reshape(-1)[np.clip(y + .5, 0, n - 1).astype(np.int32) * n + np.clip(x + .5, 0, n - 1).astype(np.int32)]
    return out / (2 * steps + 1)


def light(h, n, gloss=1., soft=1.4):
    """Studio light from the top left on a height field: shading, highlight, window reflection."""
    h = blur(h, soft * n / 2000) if soft else h
    gy, gx = np.gradient(h, 2 / n); nx, ny = -gx, gy; l = np.sqrt(nx * nx + ny * ny + 1); nx, ny, nz = nx / l, ny / l, 1 / l
    return shade(nx, ny, nz, gloss)


def shade(nx, ny, nz, gloss=1.):
    L = np.array([-.48, .62, .62]); L = L / np.linalg.norm(L)
    d = np.clip(nx * L[0] + ny * L[1] + nz * L[2], 0, 1)
    H = L + [0, 0, 1]; H = H / np.linalg.norm(H); s = np.clip(nx * H[0] + ny * H[1] + nz * H[2], 0, 1)
    rx, ry = 2 * nz * nx, 2 * nz * ny                                         # reflected view ray: a soft window
    win = step(-.75, -.68, rx) * (1 - step(-.36, -.29, rx)) * step(.36, .43, ry) * (1 - step(.74, .81, ry))
    rim = np.clip(1 - nz, 0, 1) ** 3
    return .42 + .76 * d, gloss * (.75 * s ** 90 + .10 * s ** 14 + .30 * win + .12 * rim)


def shadow(img, mask, n, off=.012, size=.012, dark=.42):
    o = int(off * n / 2); s = blur(np.pad(mask.astype(F32), ((o, 0), (o, 0)))[:n, :n], size * n / 2)
    return img * (1 - dark * s)[..., None] ** np.array([.8, 1, 1.25], F32)


def over(img, rgb, a): return img + (rgb - img) * a[..., None]


def png(path, img, ss):
    """Linear RGB, averaged down by ss, to an 8-bit PNG."""
    n = img.shape[0] // ss; a = img.reshape(n, ss, n, ss, 3).mean((1, 3)); a = (unlin(a) * 255 + .5).astype(np.uint8)
    raw = np.concatenate([np.zeros((n, 1), np.uint8), a.reshape(n, -1)], 1).tobytes()
    ch = lambda t, d: struct.pack(">I", len(d)) + t + d + struct.pack(">I", binascii.crc32(t + d))
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_bytes(b"\x89PNG\r\n\x1a\n" + ch(b"IHDR", struct.pack(">2I5B", n, n, 8, 2, 0, 0, 0)) + ch(b"IDAT", zlib.compress(raw, 6)) + ch(b"IEND", b""))
