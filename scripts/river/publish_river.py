"""Publish the River to GitHub Pages, under the same random path as the rating page:
https://<user>.github.io/Moodwave/<random>/River/

  python3 scripts/river/build_epochs.py
  python3 scripts/river/publish_river.py            # commit onto gh-pages and push
  python3 scripts/river/publish_river.py --no-push  # commit only

What the page contains: your listening history aggregated per month and week (play counts, archetype shares,
mean positions per lane and sub-stream, states) and the names of your top albums per sub-stream with play counts.
No per-album scores, no lexicon, lanes, offsets or fitted parameters. The repo is public: the random path keeps the
page out of search engines, it does not hide it from someone browsing the gh-pages branch."""
import argparse, sys, pathlib
sys.path[:0] = [str(p) for p in pathlib.Path(__file__).resolve().parents[1].iterdir() if p.is_dir()]  # scripts/*
from moodwave_paths import CODE_ROOT, OUTPUT, RATING_OUT
from pages_publish import publish, scramble_path

ap = argparse.ArgumentParser()
ap.add_argument("--repo", type=pathlib.Path, default=CODE_ROOT)
ap.add_argument("--branch", default="gh-pages")
ap.add_argument("--no-push", action="store_true")
args = ap.parse_args()

page = OUTPUT / "river" / "river.html"
if not page.exists():
    sys.exit("No River yet: run scripts/river/build_epochs.py first.")
html = page.read_bytes()
if b'<meta name="robots"' not in html:
    html = html.replace(b"<head>", b'<head><meta name="robots" content="noindex">', 1)
rnd = scramble_path(RATING_OUT / "publish_path.txt")
publish(args.repo, {f"{rnd}/River/index.html": html}, "River", args.branch, not args.no_push)
print(f"https://<user>.github.io/Moodwave/{rnd}/River/  (live a minute or two after the push)")
