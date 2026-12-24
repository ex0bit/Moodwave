"""The Sphere (prototype): the colour cube's surface as a ball, turned so the music playing now faces you.

Input:  Output/scrobbles.db and a scored baseline (track_vectors_merged.csv).
Output: Output/sphere/sphere.html, built from scripts/sphere/sphere.html with the plays embedded.
        Output/sphere/data.json, the same data alone (scripts/site/publish_site.py encrypts it).
Both hold a listening history AND its scores in clear: personal, git-ignored, never publish them as they are.

  python3 scripts/sphere/build_sphere.py [--baseline product_v0.6d_ov] [--days 365] [--user NAME]     (--days 0 = everything)
"""
import argparse, csv, json, pathlib, re, sqlite3, sys
sys.path[:0] = [str(p) for p in pathlib.Path(__file__).resolve().parents[1].iterdir() if p.is_dir()]  # scripts/*
from moodwave_paths import library, newest_baseline
from norm_v1 import track_key

ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
ap.add_argument("--baseline", help="default: product_v0.6d_ov; with --user their newest")
ap.add_argument("--user", help="another listener's library (Output/users/NAME/)")
ap.add_argument("--days", type=int, default=365, help="how far back from the newest play (0 = everything)")
args = ap.parse_args()
HOME = library(args.user)
args.baseline = args.baseline or (newest_baseline(HOME) if args.user else "product_v0.6d_ov")

SEP = re.compile(r",\s+|\s+&\s+|\s+x\s+|\s+(?:feat\.?|ft\.?|featuring|with|vs\.?)\s+", re.I)   # as build_epochs.py
with open(HOME / "baselines" / args.baseline / "track_vectors_merged.csv", encoding="utf-8") as f:
    scores = {r["track_key"]: [float(r[a]) for a in "vet"] for r in csv.DictReader(f)}


def score(artist, track):
    s = scores.get(track_key(artist, track)) or scores.get(track_key(SEP.split(artist)[0], track))
    return s if s and any(s) else None              # 0/0/0 = no score: unknown, not neutral


con = sqlite3.connect(f"file:{HOME / 'scrobbles.db'}?mode=ro", uri=True)
newest = con.execute("SELECT MAX(uts) FROM scrobbles").fetchone()[0]
since = newest - args.days * 86400 if args.days else 0
rows = con.execute("SELECT uts, artist, track, album FROM scrobbles WHERE uts >= ? ORDER BY uts, artist, track", (since,)).fetchall()
con.close()

tracks, index, plays = [], {}, []
for uts, artist, track, album in rows:
    k = (artist, track, album)
    if k not in index:
        index[k] = len(tracks)
        tracks.append([artist, track, album or "", score(artist, track)])
    plays.append([uts, index[k]])

data = json.dumps({"baseline": args.baseline, "tracks": tracks, "plays": plays}, ensure_ascii=False, separators=(",", ":"))
(HOME / "sphere").mkdir(parents=True, exist_ok=True)
(HOME / "sphere" / "data.json").write_text(data, encoding="utf-8")
data = data.replace("</", "<\\/")                   # a title must not be able to close the script element
out = HOME / "sphere" / "sphere.html"
tpl = (pathlib.Path(__file__).parent / "sphere.html").read_text(encoding="utf-8")
out.write_text(tpl.replace("/*__DATA__*/null", data), encoding="utf-8")
print(f"{len(plays):,} plays, {len(tracks):,} tracks ({sum(t[3] is None for t in tracks):,} without a score)\n-> {out}")
