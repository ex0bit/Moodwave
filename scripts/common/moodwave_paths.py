"""Paths for the public scripts (scripts/<topic>/*.py).

Two repos side by side:
  Moodwave/       this repo (public): scripts, Output/ (git-ignored: scrobbles, baselines, the built rating page)
  Moodwave-data/  private: lexicon/ (exceptions), research/proposals/ (anchors), ratings/ (your placements)
Moodwave-data is found as the sibling folder, or via $MOODWAVE_DATA. The scripts only *read* private files and write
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


def _data_root() -> Path:
    env = os.environ.get("MOODWAVE_DATA")
    return Path(env).expanduser() if env else CODE_ROOT.parent / "Moodwave-data"


DATA_ROOT = _data_root()
LEXICON = DATA_ROOT / "lexicon"
PROPOSALS = DATA_ROOT / "research" / "proposals"
RATINGS = DATA_ROOT / "ratings"                     # placements.csv, events.jsonl, raters/, incoming/ (private, versioned)


def require_data():
    if not LEXICON.is_dir():
        raise SystemExit(f"Moodwave-data not found at {DATA_ROOT} (set MOODWAVE_DATA to its folder).")
