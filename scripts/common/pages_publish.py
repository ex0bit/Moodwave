"""Commit pages straight onto the gh-pages branch of the public repo, without a checkout (git plumbing:
hash-object, a temporary index, commit-tree, update-ref), so the working tree stays on main and is never touched.
gh-pages holds only the published pages, never the code history. Used by scripts/rating/publish_rating.py and
scripts/river/publish_river.py. Pages setting: Deploy from a branch, gh-pages, / (root).

Note: the repo is public, so anything on gh-pages can be browsed on GitHub; the random path only keeps the pages
out of search engines and casual guessing, it is not access control."""
import os, secrets, subprocess, sys, tempfile, pathlib

INDEX = b"<!doctype html><meta name=robots content=noindex><title>Moodwave</title>"


def scramble_path(keep: pathlib.Path) -> str:
    """The random path segment shared by all published pages (kept in Output/rating/publish_path.txt)."""
    if keep.exists():
        return keep.read_text().strip().removeprefix("Moodwave/").split("/")[0]
    rnd = secrets.token_hex(6)
    keep.parent.mkdir(parents=True, exist_ok=True)
    keep.write_text(f"{rnd}/Rating\n")
    return rnd


def publish(repo: pathlib.Path, files: dict, message: str, branch="gh-pages", push=True):
    def git(*a, input=None, env=None):
        r = subprocess.run(["git", *a], cwd=repo, input=input, capture_output=True, env=env)
        if r.returncode:
            sys.exit(f"git {' '.join(a)} failed: {r.stderr.decode(errors='replace').strip()}")
        return r.stdout.decode().strip()

    def rev(ref):
        return subprocess.run(["git", "rev-parse", "--verify", "-q", ref], cwd=repo, capture_output=True, text=True).stdout.strip()

    ref = f"refs/heads/{branch}"
    parent = rev(ref) or rev(f"refs/remotes/origin/{branch}")
    files = {"index.html": INDEX, ".nojekyll": b"", **files}
    with tempfile.TemporaryDirectory() as tmp:
        env = dict(os.environ, GIT_INDEX_FILE=os.path.join(tmp, "index"))
        if parent:
            git("read-tree", parent, env=env)
        for path, data in files.items():
            blob = git("hash-object", "-w", "--stdin", input=data)
            git("update-index", "--add", "--cacheinfo", f"100644,{blob},{path}", env=env)
        tree = git("write-tree", env=env)
    if parent and tree == git("rev-parse", f"{parent}^{{tree}}"):
        print("Pages unchanged, nothing to commit.")
    else:
        commit = git("commit-tree", tree, *(["-p", parent] if parent else []), "-m", message)
        git("update-ref", ref, commit, *([parent] if parent else []))
        print(f"Committed {commit[:7]} on {branch}")
    if push:
        git("push", "origin", f"{ref}:{ref}")
        print("Pushed.")
