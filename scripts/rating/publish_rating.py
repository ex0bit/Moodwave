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
import argparse, os, secrets, subprocess, sys, tempfile, pathlib
sys.path[:0] = [str(p) for p in pathlib.Path(__file__).resolve().parents[1].iterdir() if p.is_dir()]  # scripts/*
from moodwave_paths import CODE_ROOT, RATING_OUT

ap = argparse.ArgumentParser()
ap.add_argument("--repo", type=pathlib.Path, default=CODE_ROOT, help="the public Moodwave repo (default: the code repo)")
ap.add_argument("--branch", default="gh-pages")
ap.add_argument("--no-push", action="store_true")
args = ap.parse_args()


def git(*a, input=None, env=None):
    r = subprocess.run(["git", *a], cwd=args.repo, input=input, capture_output=True, env=env)
    if r.returncode:
        sys.exit(f"git {' '.join(a)} failed: {r.stderr.decode(errors='replace').strip()}")
    return r.stdout.decode().strip()


page = RATING_OUT / "rating_page.html"
if not page.exists():
    sys.exit("No page yet: run scripts/rating/build_rating_page.py first.")
keep = RATING_OUT / "publish_path.txt"
rel = keep.read_text().strip().removeprefix("Moodwave/") if keep.exists() else f"{secrets.token_hex(6)}/Rating"
keep.write_text(rel + "\n")

ref = f"refs/heads/{args.branch}"
parent = subprocess.run(["git", "rev-parse", "--verify", "-q", ref], cwd=args.repo, capture_output=True, text=True).stdout.strip()
if not parent:   # no local branch yet: start from the remote one if it exists
    parent = subprocess.run(["git", "rev-parse", "--verify", "-q", f"refs/remotes/origin/{args.branch}"],
                            cwd=args.repo, capture_output=True, text=True).stdout.strip()

files = {
    f"{rel}/index.html": page.read_bytes(),
    "index.html": b"<!doctype html><meta name=robots content=noindex><title>Moodwave</title>",
    ".nojekyll": b"",
}
with tempfile.TemporaryDirectory() as tmp:
    env = dict(os.environ, GIT_INDEX_FILE=os.path.join(tmp, "index"))
    if parent:
        git("read-tree", parent, env=env)
    for path, data in files.items():
        blob = git("hash-object", "-w", "--stdin", input=data)
        git("update-index", "--add", "--cacheinfo", f"100644,{blob},{path}", env=env)
    tree = git("write-tree", env=env)

if parent and tree == git("rev-parse", f"{parent}^{{tree}}"):
    print("Page unchanged, nothing to commit.")
else:
    commit = git("commit-tree", tree, *(["-p", parent] if parent else []), "-m", "Rating page")
    git("update-ref", ref, commit, *([parent] if parent else []))
    print(f"Committed {commit[:7]} on {args.branch}")
if not args.no_push:
    git("push", "origin", f"{ref}:{ref}")
    print("Pushed.")
print(f"https://<user>.github.io/Moodwave/{rel}/  (live a minute or two after the push)")
