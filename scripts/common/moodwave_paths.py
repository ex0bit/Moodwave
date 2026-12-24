"""Paths for the public scripts (scripts/<topic>/*.py).

Two repos side by side:
  Moodwave/       this repo (public): scripts, Output/ (git-ignored: scrobbles, baselines, the built rating page)
  Moodwave-data/  private; the public scripts only use ratings/ (your placements and collected answers)
Moodwave-data is found as the sibling folder, or via $MOODWAVE_DATA. The scripts write
their results to Output/ or to Moodwave-data; nothing private is written into this repo.
"""
import os
from pathlib import Path

CODE_ROOT = Path(__file__).resolve().parents[2]
OUTPUT = CODE_ROOT / "Output"
BASELINES = OUTPUT / "baselines"
SCROBBLES_DB = OUTPUT / "scrobbles.db"
RATING_OUT = OUTPUT / "rating"                      # built page, publish path (personal, git-ignored)
NORMALIZATION = CODE_ROOT / "data" / "normalization"


def library(user=None):
    """The folder of one library: yours (Output/) or another listener's (Output/users/NAME/)."""
    home = OUTPUT / "users" / user if user else OUTPUT
    if not (home / "scrobbles.db").exists():
        raise SystemExit(f"No library at {home}: run `dotnet run --{f' --user {user}' if user else ''}` first.")
    return home


def newest_baseline(home):
    scored = [d for d in (home / "baselines").glob("*") if (d / "track_vectors_merged.csv").exists()]
    if not scored:
        raise SystemExit(f"No scored baseline in {home / 'baselines'} yet.")
    return max(scored, key=lambda d: d.stat().st_mtime).name


def _data_root() -> Path:
    env = os.environ.get("MOODWAVE_DATA")
    return Path(env).expanduser() if env else CODE_ROOT.parent / "Moodwave-data"


DATA_ROOT = _data_root()
RATINGS = DATA_ROOT / "ratings"                     # placements.csv, events.jsonl, raters/, incoming/ (private, versioned)


def require_data():
    if not DATA_ROOT.is_dir():
        raise SystemExit(f"Moodwave-data not found at {DATA_ROOT} (set MOODWAVE_DATA to its folder).")
