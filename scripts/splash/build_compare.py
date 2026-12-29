"""One page with the Splash approaches still in the running for one or more listeners, side by side (run splash.py first).

  python3 scripts/splash/build_compare.py [--user NAME ...]   ->  Output/splash/compare.html
The page holds pictures of listening histories: personal, git-ignored, not for publishing as it is. Uses macOS sips."""
import argparse, base64, html, json, pathlib, subprocess, sys, tempfile
sys.path[:0] = [str(p) for p in pathlib.Path(__file__).resolve().parents[1].iterdir() if p.is_dir()]
from moodwave_paths import CODE_ROOT, OUTPUT, library
from concurrent.futures import ThreadPoolExecutor

STYLES = [
    ("burst", "Burst", "One explosion of wet paint, caught in mid-air",
     "Every slice of time throws one sheet of paint per mood family out of the middle. The sheets tear at the rim into webs, threads and beads. Families with many plays throw a second, shorter sheet to the front.",
     "Clock: time runs clockwise from 12, in slices of about six weeks (1 year), half a year (5 years) or a tenth of the dial (full history). Longer and wider = more plays. Wide sheets reach into the slices next to them, so short pauses fill up.",
     "Webs are arcs hanging between threads, threads are chains of circles that thin out and end in a bead. A soft maximum melts them into one liquid shape, lit like a studio photo."),
    ("paintball", "Paintball", "110 shots at a canvas",
     "The gun is loaded with about 110 balls, dealt out to your mood families by their share of plays. They differ slightly in size and are fired in shuffled order. Later hits cover earlier ones, and the paint flies away from the middle.",
     "Number of balls of a colour = its share of plays. There is no time in this one, so pauses do not show.",
     "Place, size, shape and order of a ball come from a hash of listener, period, family and ball number. New listening only adds or removes single balls."),
    ("oil", "Oil", "Crown's order, Bloom's wildness, in thick oil paint",
     "Every slice of time (4 weeks, a quarter or a year) lands one daub of paint per mood family at its place on the clock. The daubs burst outward and throw spatter. A brush then follows the paint and leaves bristle ridges.",
     "Clock: time runs clockwise from 12. Size of a daub = plays. Bare canvas = a pause, or years still to come. How far a daub sits from the middle has no meaning.",
     "All daubs form one sheet: a point belongs to the daub it lies deepest in, so nothing lies on top of anything else. Bristles are noise averaged along the direction of the paint. They carry streaks of pure colour over a border, never a mix."),
    ("crown", "Crown", "The instant after the drop hits, in 3D",
     "The famous high-speed photo of a milk drop. The wall rises with your plays, its spikes throw off beads, and the pool inside swirls in the same colours.",
     "Clock: time runs clockwise from the back. Height = plays, width of a colour = its share. A clear wall = a pause, or years still to come.",
     "A curved wall r(angle, height) with a ballistic path for every spike and bead, drawn with a depth buffer and studio light."),
]
PERIODS = [("all", "Full history"), ("5y", "Last 5 years"), ("1y", "Last year")]
ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter); ap.add_argument("--user", nargs="*", default=[]); a = ap.parse_args()
me = json.loads((CODE_ROOT / "config.json").read_text(encoding="utf-8"))["ListenBrainz"]["User"].strip()
who = [(me, OUTPUT)] + [(u, library(u)) for u in a.user]
with tempfile.TemporaryDirectory() as tmp:
    def jpg(job):
        name, home, s, p = job; f = pathlib.Path(tmp) / f"{name}_{s}_{p}.jpg"
        subprocess.run(["sips", "-s", "format", "jpeg", "-s", "formatOptions", "86", str(home / "splash" / f"{s}_{p}.png"), "--out", str(f)], check=True, capture_output=True)
        return (name, s, p), "data:image/jpeg;base64," + base64.b64encode(f.read_bytes()).decode()
    with ThreadPoolExecutor(6) as ex: pic = dict(ex.map(jpg, [(n, h, s[0], p) for n, h in who for s in STYLES for p, _ in PERIODS]))
e = html.escape
rows = "".join(f'''<section id="{k}"><div class="text"><h2>{i}. {t}</h2><p class="lead">{e(sub)}</p><p>{e(how)}</p><p><b>What you see.</b> {e(see)}</p><p class="math"><b>Maths.</b> {e(maths)}</p></div>
<div class="grid"><i></i>{"".join(f"<h3>{l}</h3>" for _, l in PERIODS)}{"".join(f'<h4>{e(n)}</h4>' + "".join(f'<button><img src="{pic[n, k, p]}" alt="{t}, {e(n)}, {l}"></button>' for p, l in PERIODS) for n, _ in who)}</div></section>''' for i, (k, t, sub, how, see, maths) in enumerate(STYLES, 1))
legend = "".join(f'<span><i style="background:{c}"></i>{n}</span>' for n, c in [("Triumph", "#9c98fe"), ("Adrenaline", "#fe670a"), ("Euphoria", "#9203fb"), ("Serenity", "#f9b934"), ("Nostalgia", "#02258d"), ("Void", "#373c46"), ("Catharsis", "#dd0023"), ("Friction", "#01e816")])
out = OUTPUT / "splash" / "compare.html"
out.write_text(f'''<!doctype html><html lang="en"><head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Moodwave · Splash</title><style>
:root{{--bg:#efe2c4;--ink:#2b241a;--mute:#6d604a;--line:#d6c49c}}*{{box-sizing:border-box}}body{{margin:0;background:var(--bg);color:var(--ink);font:16px/1.5 -apple-system,BlinkMacSystemFont,"Segoe UI",Inter,sans-serif}}
main{{max-width:1500px;margin:0 auto;padding:36px 20px 80px}}h1{{font-size:28px;margin:0 0 6px}}h2{{font-size:24px;margin:0}}h3,h4{{font-size:14px;margin:0;font-weight:600;color:var(--mute)}}p{{margin:8px 0;max-width:72ch}}.lead{{font-size:18px;color:var(--mute);margin-top:2px}}.math{{color:var(--mute);font-size:14px}}
nav{{display:flex;flex-wrap:wrap;gap:8px 18px;margin:14px 0}}nav a{{color:inherit}}.legend{{display:flex;flex-wrap:wrap;gap:6px 16px;font-size:14px;color:var(--mute)}}.legend i{{display:inline-block;width:11px;height:11px;border-radius:3px;margin-right:6px}}
section{{border-top:1px solid var(--line);margin-top:36px;padding-top:28px}}.grid{{display:grid;grid-template-columns:70px repeat(3,minmax(0,1fr));gap:10px;align-items:center;margin-top:16px}}.grid h3{{text-align:center}}
button{{padding:0;border:0;background:none;cursor:zoom-in;display:block;width:100%}}img{{width:100%;display:block;border-radius:10px;outline:1px solid var(--line)}}button:focus-visible img{{outline:3px solid var(--ink)}}
dialog{{border:0;padding:0;background:none;max-width:none;max-height:none}}dialog img{{width:min(96vw,96vh);cursor:zoom-out}}dialog::backdrop{{background:rgba(43,36,26,.8)}}
@media(max-width:700px){{.grid{{grid-template-columns:repeat(3,minmax(0,1fr));gap:6px}}.grid>i{{display:none}}.grid h4{{grid-column:1/-1;margin-top:8px}}}}</style></head><body><main>
<h1>The Splash: four approaches</h1><p>The same listening, drawn four ways. Every picture is fixed by the data: same plays, same picture. Click one to enlarge it.</p>
<nav>{"".join(f'<a href="#{k}">{t}</a>' for k, t, *_ in STYLES)}</nav><div class="legend">{legend}</div>{rows}</main><dialog><img alt=""></dialog>
<script>const d=document.querySelector("dialog"),g=d.querySelector("img");document.querySelectorAll(".grid button").forEach(b=>b.onclick=()=>{{const i=b.querySelector("img");g.src=i.src;g.alt=i.alt;d.showModal()}});d.onclick=()=>d.close()</script></body></html>''', encoding="utf-8")
print(f"{out}  ({out.stat().st_size / 1e6:.1f} MB)")
