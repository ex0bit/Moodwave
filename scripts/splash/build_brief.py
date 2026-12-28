"""Package for image models: text prompts that carry the colours and the data (brief_text.py), scores by week without any
music names, and flat blueprints for later.
Writes Output/splash/brief/ (personal data, git-ignored). Covers the last 60 calendar months in 12 slices of 5.

.venv/bin/python scripts/splash/build_brief.py        (needs Google Chrome to turn the SVGs into PNGs)"""
import subprocess, tempfile
from paint import *
import brief_text

OUT = pathlib.Path(__file__).resolve().parents[2] / "Output/splash/brief"
CHROME = "/Applications/Google Chrome.app/Contents/MacOS/Google Chrome"
TIERS = ["Inner", "Core", "Outer"]
NAME25 = {"Nostalgia": ["Hazy", "Melancholic", "Sorrowful"], "Void": ["Enter The", "The Deep", "Beyond The"], "Catharsis": ["Calm", "Defiant", "Relentless"],
          "Friction": ["Mellow", "Anxious", "Frantic"], "Serenity": ["Vivid", "Cozy", "Velvet"], "Euphoria": ["Bittersweet", "Dreamy", "Hypnotic"],
          "Adrenaline": ["Cautious", "Candid", "Pure"], "Triumph": ["Reluctant", "Resonant", "Anthemic"]}
CENTRE = (-1, 0)
DEPTH = [.36, .6, 1]              # where each tier's colour is taken: a little further out than its middle, so paint stays rich
SIZE = 1600


def hexa(rgb): return "#" + "".join(f"{int(round(float(c) * 255)):02x}" for c in unlin(np.asarray(rgb)))
def sign(f): return np.array([1 if f & b else -1 for b in (4, 2, 1)])
def tint(v): return hexa(colour(v, 1))                                      # rendering-spec §1, sliders at 50
def sub(v):
    if math.sqrt(sum(a * a for a in v)) < .183: return CENTRE               # brown is the strongest pull here
    s = sum(min(4, int(abs(a) / .25) + 1) for a in v)
    return family(v), 0 if s <= 4 else 2 if s >= 11 else 1
def label(k): return "Centre" if k == CENTRE else f"{NAME25[NAMES[k[0]]][k[1]]} {NAMES[k[0]]}"
def swatch(k): return tint((0, 0, 0)) if k == CENTRE else tint(sign(k[0]) * DEPTH[k[1]])
ORDER = [(f, t) for f in sorted(range(8), key=RING.get) for t in (0, 1, 2)] + [CENTRE]


def save(name, body, ground, w=SIZE, h=SIZE):
    svg = f'<svg xmlns="http://www.w3.org/2000/svg" width="{w}" height="{h}" viewBox="0 0 {w} {h}" font-family="Helvetica" ><rect width="{w}" height="{h}" fill="{ground}"/>{body}</svg>'
    with tempfile.TemporaryDirectory() as t:
        page = pathlib.Path(t) / "p.html"; page.write_text(f'<body style="margin:0">{svg}</body>')
        subprocess.run([CHROME, "--headless=new", "--disable-gpu", "--no-first-run", "--hide-scrollbars", f"--user-data-dir={t}/c", f"--window-size={w},{h}",
                        f"--screenshot={OUT / 'blueprints' / name}", page.as_uri()], check=True, capture_output=True, timeout=60)


def clock(counts, least, thick):
    """12 slices of 30 degrees; one stroke per colour, square root of its plays long."""
    top = max(n for c in counts for n in c.values()); out = []; c0 = SIZE / 2; r0, r1 = 34, SIZE * .47
    for i, c in enumerate(counts):
        tot = sum(c.values()); ks = [k for k in ORDER if c[k] >= least * tot]; w = 30 * .93 / len(ks)
        for j, k in enumerate(ks):
            a = math.radians(i * 30 + 1.05 + (j + .5) * w); r = r0 + (r1 - r0) * math.sqrt(c[k] / top); b = math.radians(w * thick / 2)
            p = lambda q, s: f"{c0 + q * math.sin(a + s * b):.1f},{c0 - q * math.cos(a + s * b):.1f}"
            e = r * math.sin(b); q = r - e
            out.append(f'<path d="M{p(r0, -1)}L{p(q, -1)}A{e:.1f},{e:.1f} 0 0 1 {p(q, 1)}L{p(r0, 1)}Z" fill="{swatch(k)}"/>')
    return "".join(out)


def deal(shares, n):
    """n balls by share, largest remainders first."""
    got = {k: int(s * n) for k, s in shares.items()}
    for k in sorted(shares, key=lambda k: (got[k] - shares[k] * n, ORDER.index(k)))[:n - sum(got.values())]: got[k] += 1
    return got


def balls(got, grey, n=100):
    todo = sorted([k for k, m in got.items() for _ in range(m)] + [None] * grey, key=lambda k: 0 if k is None else 1)
    bag = sorted(range(n), key=lambda i: rnd("brief", "order", i)); spots = []
    for i in range(n):                                                      # each ball takes the emptiest of 30 random places
        best = max(((rnd(i, t, "x"), rnd(i, t, "y")) for t in range(30)), key=lambda p: min([math.dist(p, q) for q in spots] + [9]))
        spots.append(best)
    out = []
    for i in bag:
        k = todo[i]; x, y = (120 + s * (SIZE - 240) for s in spots[(i * 37) % n]); r = 62 * (.78 + .44 * rnd("r", i))
        out.append(f'<circle cx="{x:.0f}" cy="{y:.0f}" r="{r:.0f}" fill="{swatch(k) if k else "#8c8c8c"}"/>')
    return "".join(out)


def cube():
    """The cube from two opposite corners, and the 25 colours."""
    out = []; n = 16; s = 250
    def face(cx, cy, d):
        ex, ey, ez = (np.array(a) * s for a in ((.866, .5), (-.866, .5), (0, -1)))       # V to the right, T to the left, E up
        for ax in range(3):
            for i in range(n):
                for j in range(n):
                    def at(u, w):
                        v = np.full(3, d, float); o = [a for a in range(3) if a != ax]; v[o[0]], v[o[1]] = u, w; return v
                    g = [2 * a / n - 1 for a in (i, i + 1, j, j + 1)]; q = []
                    for u, w in ((g[0], g[2]), (g[1], g[2]), (g[1], g[3]), (g[0], g[3])):
                        v = at(u, w); p = v[0] * ex / 2 + v[2] * ey / 2 + v[1] * ez / 2; q.append(f"{cx + d * p[0]:.1f},{cy + p[1]:.1f}")
                    col = tint(at((g[0] + g[1]) / 2, (g[2] + g[3]) / 2)); out.append(f'<polygon points="{" ".join(q)}" fill="{col}" stroke="{col}"/>')
    T = lambda x, y, t, z=26, a="start", w="400": out.append(f'<text x="{x}" y="{y}" font-size="{z}" text-anchor="{a}" font-weight="{w}" fill="#222">{t}</text>')
    face(420, 380, 1); face(1180, 380, -1)
    T(420, 60, "seen from the + + + corner", a="middle"); T(1180, 60, "seen from the - - - corner", a="middle")
    T(800, 700, "V = valence (dark to bright mood), E = energy, T = texture (tactile to ethereal), each -1 to +1", 24, "middle")
    for t in range(3): T(610 + t * 330, 770, ["inner (near the middle)", "core", "outer (the corner)"][t], 24, "middle", "700")
    for r, f in enumerate(sorted(range(8), key=RING.get)):
        y = 790 + r * 92; sg = " ".join(f"{a}{'+' if b > 0 else '-'}" for a, b in zip("VET", sign(f)))
        T(60, y + 40, NAMES[f], 30, w="700"); T(60, y + 70, sg, 22)
        for t in range(3):
            c = swatch((f, t)); dark = np.dot(lin(srgb(c)), [.21, .72, .07]) < .3
            out.append(f'<rect x="{450 + t * 330}" y="{y}" width="320" height="84" fill="{c}"/><text x="{610 + t * 330}" y="{y + 38}" font-size="23" text-anchor="middle" fill="{"#fff" if dark else "#111"}">{label((f, t))}<tspan x="{610 + t * 330}" dy="28">{c}</tspan></text>')
    out.append(f'<rect x="450" y="1530" width="980" height="54" fill="{swatch(CENTRE)}"/><text x="940" y="1565" font-size="23" text-anchor="middle" fill="#fff">Centre {swatch(CENTRE)}</text>')
    return "".join(out)


def main():
    (OUT / 'blueprints').mkdir(parents=True, exist_ok=True)
    plays = load(); last = day(plays[-1][0]); m1 = last.year * 12 + last.month - 1; m0 = m1 - 59
    month = lambda d: d.year * 12 + d.month - 1
    rows = [(day(u), v) for u, v in plays if month(day(u)) >= m0]; scored = [(d, v) for d, v in rows if v]
    counts = [collections.Counter() for _ in range(12)]; lines = []
    for d, v in scored:
        i = (month(d) - m0) // 5; k = sub(v); counts[i][k] += 1; r = [round(a, 1) + 0. for a in v]
        lines.append((i + 1, str(d - dt.timedelta(d.weekday())), *r, "Centre" if k == CENTRE else NAMES[k[0]], label(k), tint(r)))
    with open(OUT / "scores.csv", "w", newline="") as f:
        w = csv.writer(f); w.writerow("slice week_from valence energy texture archetype sub_archetype colour".split()); w.writerows(sorted(lines))
    total = sum(counts, collections.Counter()); n = len(scored)
    span = lambda i: "{}-{:02d} to {}-{:02d}".format((m0 + i * 5) // 12, (m0 + i * 5) % 12 + 1, (m0 + i * 5 + 4) // 12, (m0 + i * 5 + 4) % 12 + 1)
    with open(OUT / "shares.csv", "w", newline="") as f:
        w = csv.writer(f); w.writerow(["sub_archetype", "colour", "share_percent"] + [f"{i + 1}: {span(i)}" for i in range(12)])
        for k in ORDER: w.writerow([label(k), swatch(k), round(100 * total[k] / n, 1)] + [c[k] for c in counts])
    fam = []                                                               # knife: one pull per family, in its heavier shade
    for c in counts:
        g = collections.Counter()
        for f in range(8):
            m = sum(c[f, t] for t in range(3))
            if m: g[f, max(range(3), key=lambda t: c[f, t])] = m
        if c[CENTRE]: g[CENTRE] = c[CENTRE]
        fam.append(g)
    days = (last - dt.date(m0 // 12, m0 % 12 + 1, 1)).days + 1; silent = days - len({d for d, _ in rows}); grey = round(100 * silent / days)
    got = deal({k: m / n for k, m in total.items()}, 100 - grey)
    mix = lambda c, least: ", ".join(f"{label(k)} {swatch(k)} {100 * m / sum(c.values()):.0f} %" for k, m in c.most_common() if m >= least * sum(c.values()))
    MEAN = dict(Nostalgia="sad, gentle, acoustic: quiet songs, bittersweet piano, slow and heavy", Void="dark, slow, spacious: dark ambient, drone, trip-hop", Euphoria="bright, gentle, floating: dream pop, shoegaze, ambient",
                Serenity="warm, gentle, handmade: soft acoustic, soul, warm jazz", Adrenaline="bright, intense, handmade: rock 'n' roll, pop-punk, ska, funk", Triumph="bright, intense, electronic or orchestral: dance, synthwave, epic scores",
                Friction="dark, intense, electronic: industrial, breakbeats, glitch", Catharsis="dark, intense, handmade: punk, metal, grunge")
    corners = "\n".join(f"- {NAMES[f]} ({' '.join(a + '-+'[int(b > 0)] for a, b in zip('VET', sign(f)))}): {' / '.join(label((f, t)) + ' ' + swatch((f, t)) for t in range(3))}. {MEAN[NAMES[f]]}" for f in sorted(range(8), key=RING.get))
    top = max(sum(c.values()) for c in counts); parts = []
    for i, c in enumerate(counts):
        inside = [d for d, _ in rows if (month(d) - m0) // 5 == i]; a, b = (dt.date((m0 + x) // 12, (m0 + x) % 12 + 1, 1) for x in (i * 5, i * 5 + 5)); b = min(b, last + dt.timedelta(1))
        parts.append(f"{i + 1}. {span(i)}: volume {100 * sum(c.values()) / top:.0f}, silent {100 - 100 * len(set(inside)) / (b - a).days:.0f} %. {mix(c, .02)}")
    brief_text.write(OUT, corners=corners, centre=swatch(CENTRE), first=f"{m0 // 12}-{m0 % 12 + 1:02d}", last=f"{last:%Y-%m}", mix=mix(total, .005), silent=grey, parts="\n".join(parts))
    save("palette.png", cube(), "#ffffff")
    for g, c in (("white", "#ffffff"), ("black", "#000000")):
        save(f"1_strokes_{g}.png", clock(counts, .03, .9), c); save(f"2_paintball_{g}.png", balls(got, grey), c); save(f"4_knife_{g}.png", clock(fam, .04, .97), c)
    y, body = 0, ""
    for k in sorted(total, key=lambda k: -total[k]):
        h = SIZE * total[k] / n; body += f'<rect y="{y:.1f}" width="{SIZE}" height="{h + 1:.1f}" fill="{swatch(k)}"/>'; y += h
    save("3_plaster_colours.png", body, "#ffffff")
    print(f"{len(rows)} plays, {n} scored, {m0 // 12}-{m0 % 12 + 1:02d} to {last}; {silent} of {days} days silent; balls: {grey} grey,", {label(k): m for k, m in got.items() if m})
    for i, c in enumerate(counts): print(i + 1, span(i), sum(c.values()), f"shown {sum(m for m in c.values() if m >= .03 * sum(c.values())) / sum(c.values()):.0%}, knife {sum(m for m in fam[i].values() if m >= .04 * sum(c.values())) / sum(c.values()):.0%}")
    print({label(k): (swatch(k), round(100 * m / n, 1)) for k, m in total.most_common()})


main()
