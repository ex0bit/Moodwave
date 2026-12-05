"""Build the one-rater crowd-rating prototype (crowd-rating.md v0.x, ROADMAP v0.7) as a local HTML page.

Data embedded in the page (it contains your library, so it goes to the git-ignored Output/rating/); reads the
anchors, exceptions and your placements from the private Moodwave-data repo next to this one:
  albums with >= --min-plays plays: key, artist, album, plays, engine V/E/T (album level, product chain, no exceptions)
  ear values (references): valence anchors (v_jens, else v_claude), energy anchors in the library (lanes proposal),
  the exceptions table (data/lexicon/album_overrides_v1.csv), and every placement you've made before
  (--answers: Moodwave-data/ratings/placements.csv, from import_answers.py)
The page asks A-B-C placement questions (crowd-rating.md §3.2): window around the current estimate, random shift
(±0.2 / ±0.1 / none), spacing 0.2 / 0.1 / 0.05, finer near the edges; references from your own library (A and C by
plays, B nearest their midpoint); option D: none of these (pick one of your placed albums, or "much lower / higher").
Answers stay in the browser (localStorage) until you press Export, which downloads a JSON for import_answers.py.

  python3 scripts/rating/build_rating_page.py [--baseline product_v0.6c] [--min-plays 20]
"""
import argparse, csv, json, re, sys, pathlib
from collections import defaultdict
sys.path[:0] = [str(p) for p in pathlib.Path(__file__).resolve().parents[1].iterdir() if p.is_dir()]  # scripts/*
from norm_v1 import normalize, track_key
from moodwave_paths import BASELINES, LEXICON, PROPOSALS, RATING_OUT, RATINGS, SCROBBLES_DB, require_data

require_data()

ap = argparse.ArgumentParser()
ap.add_argument("--baseline", default="product_v0.6c")
ap.add_argument("--min-plays", type=int, default=20)
ap.add_argument("--answers", default=str(RATINGS / "placements.csv"), help="earlier placements (import_answers.py)")
args = ap.parse_args()

acc = defaultdict(lambda: [0.0, 0.0, 0.0, 0])
spell = defaultdict(lambda: defaultdict(int))
for r in csv.DictReader(open(BASELINES / args.baseline / "track_vectors_merged.csv", encoding="utf-8")):
    n = int(r["plays"]); x = acc[r["dominant_album"]]
    for i, a in enumerate("vet"):
        x[i] += n * float(r[a])
    x[3] += n
ref_names = {}
for r in csv.DictReader(open(PROPOSALS / "valence_anchors_v1.1.csv", encoding="utf-8-sig")):
    ref_names[track_key(r["artist"], r["album"])] = (r["artist"], r["album"])

# display names: the album key is "artist:::album" normalized; take the anchors' spelling where known, else title-case
def display(k):
    if k in ref_names:
        return ref_names[k]
    a, _, al = k.partition(":::")
    return a.title(), al.title()

albums = {}
for k, (v, e, t, n) in acc.items():
    if n >= args.min_plays and k:
        ar, al = display(k)
        albums[k] = {"k": k, "a": ar, "t": al, "p": n, "eng": {"v": round(v / n, 3), "e": round(e / n, 3), "t": round(t / n, 3)}}

# better spellings from the scrobbles (most played spelling per album key)
try:
    import sqlite3
    cnt = defaultdict(lambda: defaultdict(int))
    con = sqlite3.connect(f"file:{SCROBBLES_DB}?mode=ro", uri=True)
    for a, al in con.execute("SELECT artist, album FROM scrobbles"):
        if al:
            k = track_key(a, al)
            if k in albums:
                cnt[k][(a, al)] += 1
    for k, c in cnt.items():
        if k not in ref_names:
            albums[k]["a"], albums[k]["t"] = max(c, key=c.get)
except Exception as ex:   # names are cosmetic
    print("spellings from scrobbles skipped:", ex)

ear = {"v": {}, "e": {}, "t": {}}   # key -> (value, source)
for r in csv.DictReader(open(PROPOSALS / "valence_anchors_v1.1.csv", encoding="utf-8-sig")):
    t = r["v_jens"].strip() or r["v_claude"].strip()
    k = track_key(r["artist"], r["album"])
    if t and k in albums:
        ear["v"][k] = (float(t), "anchor")
by_artist = defaultdict(list)
for k in albums:
    a, _, al = k.partition(":::")
    by_artist[a].append((al, k))
for r in csv.DictReader(open(PROPOSALS / "energy_lanes_v3.csv", encoding="utf-8-sig")):
    for c in ("x1_lower_out", "x2_lower_in", "x3_mid", "x4_upper_in", "x5_upper_out"):
        m = re.match(r"(.+?) - (.+) \(=([-+]?[\d.]+)\)\s*$", (r.get(c) or "").strip())
        if m:
            lt = normalize(m.group(2))
            for al, k in by_artist.get(normalize(m.group(1)), []):
                if al == lt or (lt and al and (al.startswith(lt) or lt.startswith(al))):
                    ear["e"][k] = (float(m.group(3)), "anchor"); break
for r in csv.DictReader(open(LEXICON / "album_overrides_v1.csv", encoding="utf-8-sig")):   # exceptions count as ear values
    for ax in "vet":
        if (r.get(ax) or "").strip() and r["album_key"] in albums:
            ear[ax][r["album_key"]] = (float(r[ax]), "exception")
ap_ = pathlib.Path(args.answers)
if ap_.exists():
    for r in csv.DictReader(open(ap_, encoding="utf-8")):
        if r["key"] in albums:
            ear[r["axis"]][r["key"]] = (float(r["value"]), "placed")

data = {"albums": list(albums.values()),
        "ear": {ax: {k: v for k, (v, _) in d.items()} for ax, d in ear.items()},
        "built": __import__("datetime").datetime.now().isoformat(timespec="minutes"), "baseline": args.baseline}
tpl = (pathlib.Path(__file__).parent / "rating_page.html").read_text(encoding="utf-8")
out = RATING_OUT / "rating_page.html"
out.parent.mkdir(parents=True, exist_ok=True)
out.write_text(tpl.replace("/*__DATA__*/null", json.dumps(data, ensure_ascii=False)), encoding="utf-8")
print(f"{len(albums)} albums, ear values V {len(ear['v'])} / E {len(ear['e'])} / T {len(ear['t'])} -> {out}")
