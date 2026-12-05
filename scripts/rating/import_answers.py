"""Import exported answers from the rating page (build_rating_page.py) into the private Moodwave-data repo (ratings/).

  python3 scripts/rating/import_answers.py ~/Downloads/moodwave-answers-*.json
  python3 scripts/rating/import_answers.py --rater anna Moodwave-data/ratings/incoming/anna-*.json

Each rater gets their own files; your own (no --rater, or exports without a rater name) go to Moodwave-data/ratings/,
another rater's to Moodwave-data/ratings/raters/<rater>/. Only your own placements feed the page's references.

Writes (private repo Moodwave-data, versioned):
  Moodwave-data/ratings/placements.csv   key, axis, value, at, questions, artist, album   (latest export wins per album/axis)
  Moodwave-data/ratings/events.jsonl     every answer, deduplicated by (at, target, axis, q)
Then rebuild the page: build_rating_page.py picks up the placements as references. Placements become benchmarks
or exceptions only after review (crowd-rating.md §5); this script doesn't touch the lexicon.
"""
import argparse, csv, json, re, sys, pathlib
sys.path[:0] = [str(p) for p in pathlib.Path(__file__).resolve().parents[1].iterdir() if p.is_dir()]  # scripts/*
from moodwave_paths import RATINGS, require_data

require_data()

ap = argparse.ArgumentParser()
ap.add_argument("files", nargs="+")
ap.add_argument("--rater", help="import another rater's exports (only files with this rater name)")
args = ap.parse_args()
norm = lambda n: re.sub(r"[^a-z0-9_-]+", "-", (n or "").lower()).strip("-")
D = RATINGS / ("raters/" + norm(args.rater) if args.rater else "")
D.mkdir(parents=True, exist_ok=True)
pl_path, ev_path = D / "placements.csv", D / "events.jsonl"
placements = {}
if pl_path.exists():
    for r in csv.DictReader(open(pl_path, encoding="utf-8")):
        placements[(r["key"], r["axis"])] = r
events, seen = [], set()
if ev_path.exists():
    for line in open(ev_path, encoding="utf-8"):
        e = json.loads(line); events.append(e); seen.add((e["at"], e["target"], e["axis"], e["q"]))
new_p = new_e = 0
for f in sorted(args.files):
    d = json.load(open(f, encoding="utf-8"))
    assert d.get("format") == "moodwave-rating-v0", f"{f}: not a rating export"
    if args.rater and norm(d.get("rater")) != norm(args.rater):
        print(f"skipped {f}: rater {d.get('rater')!r}, not {args.rater!r}"); continue
    for ax, items in d["placements"].items():
        for k, p in items.items():
            old = placements.get((k, ax))
            if not old or old["at"] < p["at"]:
                a, _, al = k.partition(":::")
                placements[(k, ax)] = {"key": k, "axis": ax, "value": p["value"], "at": p["at"], "questions": p["questions"],
                                       "artist": a, "album": al}
                new_p += 1
    for e in d["events"]:
        if (e["at"], e["target"], e["axis"], e["q"]) not in seen:
            seen.add((e["at"], e["target"], e["axis"], e["q"])); events.append(e); new_e += 1
with open(pl_path, "w", newline="", encoding="utf-8") as fh:
    w = csv.DictWriter(fh, fieldnames=["key", "axis", "value", "at", "questions", "artist", "album"])
    w.writeheader(); w.writerows(sorted(placements.values(), key=lambda r: (r["axis"], r["key"])))
with open(ev_path, "w", encoding="utf-8") as fh:
    for e in sorted(events, key=lambda e: e["at"]):
        fh.write(json.dumps(e, ensure_ascii=False) + "\n")
per = {ax: sum(1 for (_, a) in placements if a == ax) for ax in "vet"}
print(f"{new_p} placements and {new_e} answers new; total placements V {per['v']} / E {per['e']} / T {per['t']}, answers {len(events)}")
print(f"-> {pl_path}\n-> {ev_path}\nRebuild the page: python3 scripts/rating/build_rating_page.py")
