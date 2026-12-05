"""Publish the rating page to GitHub Pages: commits it straight onto the gh-pages branch, no extra folder.

  python3 scripts/rating/build_rating_page.py
  python3 scripts/rating/publish_rating.py            # commit onto gh-pages and push
  python3 scripts/rating/publish_rating.py --no-push  # commit only

Git writes the commit in the background (plumbing: hash-object, a temporary index, commit-tree, update-ref), so the
Moodwave checkout stays on main and its files are never touched. The page goes to <random>/Rating/index.html on
gh-pages (served at https://<user>.github.io/Moodwave/<random>/Rating/); the random part is kept in
Output/rating/publish_path.txt, so the link stays the same. gh-pages holds only the page, never the code history.
Pages setting: Deploy from a branch, gh-pages, / (root).

What the page contains: your albums with >= 20 plays and their play counts, the engine's album scores and your ear
values (anchors, exceptions, placements); no lexicon, lanes, offsets or fitted parameters. Answers stay in the
browser (Export / Import to move between devices).
"""
import argparse, sys, pathlib
sys.path[:0] = [str(p) for p in pathlib.Path(__file__).resolve().parents[1].iterdir() if p.is_dir()]  # scripts/*
from moodwave_paths import CODE_ROOT, RATING_OUT
from pages_publish import publish, scramble_path

ap = argparse.ArgumentParser()
ap.add_argument("--repo", type=pathlib.Path, default=CODE_ROOT, help="the public Moodwave repo (default: the code repo)")
ap.add_argument("--branch", default="gh-pages")
ap.add_argument("--no-push", action="store_true")
args = ap.parse_args()

page = RATING_OUT / "rating_page.html"
if not page.exists():
    sys.exit("No page yet: run scripts/rating/build_rating_page.py first.")
rnd = scramble_path(RATING_OUT / "publish_path.txt")
publish(args.repo, {f"{rnd}/Rating/index.html": page.read_bytes()}, "Rating page", args.branch, not args.no_push)
print(f"https://<user>.github.io/Moodwave/{rnd}/Rating/  (live a minute or two after the push)")
