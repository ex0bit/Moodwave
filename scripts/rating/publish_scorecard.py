"""Publish a blind valence score card for another listener on GitHub Pages (gh-pages, no checkout).

  python3 scripts/rating/publish_scorecard.py --user mmarx            # build + commit onto gh-pages + push
  python3 scripts/rating/publish_scorecard.py --user mmarx --no-push  # commit only
  python3 scripts/rating/publish_scorecard.py --user mmarx --dry-run  # only build the blind copy locally

Reads the newest research/proposals/valence_anchors_<user>_v*.csv from the private Moodwave-data repo and writes a
BLIND copy: id, artist, album, the listener's own plays, an empty v_<user> column and notes. No engine values, no
Claude guesses, no other listener's values or plays, so the rater isn't anchored and nothing private goes public.
Published as <user>/<random>/scorecard.csv plus a short index.html explaining the scale; the random part is kept in
Output/users/<user>/publish_path.txt, so the link stays the same. Pages is read-only: the rater fills the CSV in a
spreadsheet and sends it back; merge it into the full card in Moodwave-data.
"""
import argparse, csv, io, html, secrets, sys, pathlib
sys.path[:0] = [str(p) for p in pathlib.Path(__file__).resolve().parents[1].iterdir() if p.is_dir()]  # scripts/*
from moodwave_paths import CODE_ROOT, OUTPUT, PROPOSALS, require_data
from pages_publish import publish

require_data()
ap = argparse.ArgumentParser()
ap.add_argument("--user", required=True, help="the listener (ListenBrainz name, as in Output/users/<user>/)")
ap.add_argument("--card", type=pathlib.Path, help="full score card (default: newest valence_anchors_<user>_v*.csv)")
ap.add_argument("--repo", type=pathlib.Path, default=CODE_ROOT)
ap.add_argument("--branch", default="gh-pages")
ap.add_argument("--no-push", action="store_true")
ap.add_argument("--dry-run", action="store_true", help="build the blind copy only, publish nothing")
args = ap.parse_args()

u = args.user
card = args.card or max(PROPOSALS.glob(f"valence_anchors_{u}_v*.csv"), default=None, key=lambda p: p.stat().st_mtime)
if not card or not card.exists():
    sys.exit(f"No score card for {u} in {PROPOSALS}.")
rows = list(csv.DictReader(open(card, encoding="utf-8-sig")))
col = f"v_{u}"
buf = io.StringIO()
w = csv.writer(buf)
w.writerow(["id", "artist", "album", "plays", col, "notes"])
for r in rows:
    w.writerow([r["id"], r["artist"], r["album"], r[f"plays_{u}"], r.get(col, ""), ""])
data = ("﻿" + buf.getvalue()).encode("utf-8")   # BOM: Excel/Numbers open umlauts correctly

home = OUTPUT / "users" / u
home.mkdir(parents=True, exist_ok=True)
(home / f"scorecard_{u}.csv").write_bytes(data)
print(f"Blind copy: {len(rows)} albums -> {home / f'scorecard_{u}.csv'} (from {card.name})")
if args.dry_run:
    sys.exit(0)

keep = home / "publish_path.txt"
if not keep.exists():
    keep.write_text(secrets.token_urlsafe(8) + "\n")
rnd = keep.read_text().strip()
page = f"""<!doctype html><meta charset=utf-8><meta name=robots content=noindex><meta name=viewport content="width=device-width,initial-scale=1">
<title>Moodwave score card</title><body style="font:16px/1.5 system-ui,sans-serif;max-width:40rem;margin:2rem auto;padding:0 1rem">
<h1>Valence score card</h1>
<p>{len(rows)} albums from your own listening history. For each one, put a number in the <b>{html.escape(col)}</b> column:
how light or heavy the music feels at heart.</p>
<ul><li><b>+1</b>: bright, warm, happy</li><li><b>0</b>: neither</li><li><b>-1</b>: dark, bitter, sad</li></ul>
<p>Steps of 0.05 or 0.1 are plenty. Go by how it sounds and feels, not by what the lyrics say; if those pull apart,
say so in <b>notes</b>. Leave a row empty if you don't know the album well enough.</p>
<p><a href="scorecard.csv" download>Download scorecard.csv</a>, fill it in (any spreadsheet), and send it back.</p>
"""
publish(args.repo, {f"{u}/{rnd}/scorecard.csv": data, f"{u}/{rnd}/index.html": page.encode("utf-8")},
        f"Score card {u}", args.branch, not args.no_push)
print(f"https://<user>.github.io/Moodwave/{u}/{rnd}/  (live a minute or two after the push)")
