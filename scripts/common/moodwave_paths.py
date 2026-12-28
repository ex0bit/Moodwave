"""Paths for the scripts (scripts/<topic>/*.py). They read and write Output/ (git-ignored, personal: scrobbles, baselines, built
pages) and need nothing outside this repo."""
from pathlib import Path

CODE_ROOT = Path(__file__).resolve().parents[2]
OUTPUT = CODE_ROOT / "Output"
BASELINES = OUTPUT / "baselines"
SCROBBLES_DB = OUTPUT / "scrobbles.db"
NORMALIZATION = CODE_ROOT / "data" / "normalization"


def library(user=None):
    """The folder of one library: yours (Output/) or another listener's (Output/users/NAME/)."""
    home = OUTPUT / "users" / user if user else OUTPUT
    if not (home / "scrobbles.db").exists():
        raise SystemExit(f"No library at {home}: run `dotnet run --{f' --user {user}' if user else ''}` first.")
    return home


def newest_baseline(home):
    """The scored baseline to draw: the one named in baselines/current.txt, else the newest."""
    named = home / "baselines" / "current.txt"
    if named.exists():
        return named.read_text(encoding="utf-8").strip()
    scored = [d for d in (home / "baselines").glob("*") if (d / "track_vectors_merged.csv").exists()]
    if not scored:
        raise SystemExit(f"No scored baseline in {home / 'baselines'} yet.")
    return max(scored, key=lambda d: d.stat().st_mtime).name

