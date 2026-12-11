"""Publish the rating page to GitHub Pages: commits it straight onto the gh-pages branch, no extra folder.

  python3 scripts/rating/build_rating_page.py
  python3 scripts/rating/publish_rating.py            # commit onto gh-pages and push
  python3 scripts/rating/publish_rating.py --no-push  # commit only
  python3 scripts/rating/publish_rating.py --user mmarx   # another listener's page (build_rating_page.py --user)

Another listener's page goes to <user>/<random>/Rating/, with the same random part as their score card
(Output/users/<user>/publish_path.txt).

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
from moodwave_paths import CODE_ROOT, OUTPUT, RATING_OUT
from pages_publish import publish, scramble_path

ap = argparse.ArgumentParser()
ap.add_argument("--repo", type=pathlib.Path, default=CODE_ROOT, help="the public Moodwave repo (default: the code repo)")
ap.add_argument("--branch", default="gh-pages")
ap.add_argument("--no-push", action="store_true")
ap.add_argument("--user", help="another listener's page (Output/users/<user>/rating/)")
args = ap.parse_args()
# published: the bare template as index.html plus the listener's data.json (from build_rating_page.py). A change to
# the template only needs publishing again, no rebuild.
TEMPLATE = pathlib.Path(__file__).parent / "rating_page.html"

if args.user:
    home = OUTPUT / "users" / args.user
    page = home / "rating" / "data.json"
    if not page.exists():
        sys.exit(f"No page yet: run scripts/rating/build_rating_page.py --user {args.user} first.")
    keep = home / "publish_path.txt"
    if not keep.exists():
        import secrets
        keep.write_text(secrets.token_urlsafe(8) + "\n")
    path = f"{args.user}/{keep.read_text().strip()}/Rating/"
    publish(args.repo, {path + "index.html": TEMPLATE.read_bytes(), path + "data.json": page.read_bytes()},
            f"Rating page {args.user}", args.branch, not args.no_push)
    print(f"https://<user>.github.io/Moodwave/{path}  (live a minute or two after the push)")
    sys.exit(0)

page = RATING_OUT / "data.json"
if not page.exists():
    sys.exit("No page yet: run scripts/rating/build_rating_page.py first.")
rnd = scramble_path(RATING_OUT / "publish_path.txt")
publish(args.repo, {f"{rnd}/Rating/index.html": TEMPLATE.read_bytes(), f"{rnd}/Rating/data.json": page.read_bytes()},
        "Rating page", args.branch, not args.no_push)
print(f"https://<user>.github.io/Moodwave/{rnd}/Rating/  (live a minute or two after the push)")
