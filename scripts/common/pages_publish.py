"""Commit pages straight onto the gh-pages branch of the public repo, without a checkout (git plumbing:
hash-object, a temporary index, commit-tree, update-ref), so the working tree stays on main and is never touched.
gh-pages holds only the published pages, never the code history, and is always a single commit: every publish replaces
the one before (a force push), so nothing taken off the pages stays readable in the branch's history. (GitHub may still
serve a replaced commit by its id for a while.) Used by scripts/site/publish_site.py.
Pages setting: Deploy from a branch, gh-pages, / (root).

Note: the repo is public, so anything on gh-pages can be read by anyone. Only encrypted files protect their content."""
import os, subprocess, sys, tempfile, pathlib

INDEX = b"<!doctype html><meta name=robots content=noindex><title>Moodwave</title>"


def pages_url(repo: pathlib.Path, path: str) -> str:
    """The public address of a published path, from the repo's origin (git@github.com:owner/name.git or https)."""
    import re
    url = subprocess.run(["git", "remote", "get-url", "origin"], cwd=repo, capture_output=True, text=True).stdout.strip()
    m = re.search(r"github\.com[:/]([^/]+)/([^/]+?)(?:\.git)?$", url)
    owner, name = (m.group(1), m.group(2)) if m else ("<user>", repo.name)
    return f"https://{owner.lower()}.github.io/{name}/{path}"


def publish(repo: pathlib.Path, files: dict, message: str, branch="gh-pages", push=True, drop=()):
    """files: path -> bytes. drop: path prefixes to take off the pages first."""
    def git(*a, input=None, env=None):
        r = subprocess.run(["git", *a], cwd=repo, input=input, capture_output=True, env=env)
        if r.returncode:
            sys.exit(f"git {' '.join(a)} failed: {r.stderr.decode(errors='replace').strip()}")
        return r.stdout.decode().strip()

    def rev(ref):
        return subprocess.run(["git", "rev-parse", "--verify", "-q", ref], cwd=repo, capture_output=True, text=True).stdout.strip()

    ref = f"refs/heads/{branch}"
    remote, known = f"refs/remotes/origin/{branch}", f"moodwave.{branch}-base"
    if push:
        subprocess.run(["git", "fetch", "-q", "origin", f"+{ref}:{remote}"], cwd=repo, capture_output=True)   # none yet: fine
    # without a history git can't tell whether the local pages are ahead or behind, so the remote commit they were
    # made from is noted in the local git config
    base = subprocess.run(["git", "config", "--local", known], cwd=repo, capture_output=True, text=True).stdout.strip()
    if rev(ref) and rev(remote) and rev(ref) != rev(remote) and base != rev(remote):
        sys.exit(f"The pages were published from elsewhere since. Take those over first: git branch -f {branch} origin/{branch}")
    parent = rev(ref) or rev(remote)
    files = {"index.html": INDEX, ".nojekyll": b"", **files}
    with tempfile.TemporaryDirectory() as tmp:
        env = dict(os.environ, GIT_INDEX_FILE=os.path.join(tmp, "index"))
        if parent:
            git("read-tree", parent, env=env)
            for path in git("-c", "core.quotepath=off", "ls-files", env=env).split("\n"):
                if any(path.startswith(d) for d in drop):
                    git("update-index", "--force-remove", path, env=env)
        for path, data in files.items():
            blob = git("hash-object", "-w", "--stdin", input=data)
            git("update-index", "--add", "--cacheinfo", f"100644,{blob},{path}", env=env)
        tree = git("write-tree", env=env)
    if parent and tree == git("rev-parse", f"{parent}^{{tree}}"):
        print("Pages unchanged, nothing to commit.")
    else:
        commit = git("commit-tree", tree, "-m", message)
        git("update-ref", ref, commit, *([parent] if rev(ref) else []))
        git("config", "--local", known, rev(remote) or "none")
        print(f"Committed {commit[:7]} on {branch}")
    if push:
        git("push", f"--force-with-lease={ref}:{rev(remote)}", "origin", f"{ref}:{ref}")
        print("Pushed.")
