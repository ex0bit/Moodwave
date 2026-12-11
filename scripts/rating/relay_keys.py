"""Print the RATER_KEYS secret for the ratings relay (cloud/ratings-relay): {"<key>": "<rater>", ...}.

Each rater's key is made by build_rating_page.py (once a RelayUrl is set in config.json, section "Ratings"):
yours in Output/rating/rater_key.txt (rater "jay"), another listener's in Output/users/<user>/rater_key.txt.
Paste the output into the worker's RATER_KEYS secret whenever a rater is added. The keys are secrets in the sense
that they let someone send answers in that rater's name; they can do nothing else.

  python3 scripts/rating/relay_keys.py
"""
import json, sys, pathlib
sys.path[:0] = [str(p) for p in pathlib.Path(__file__).resolve().parents[1].iterdir() if p.is_dir()]  # scripts/*
from moodwave_paths import OUTPUT, RATING_OUT

keys = {}
own = RATING_OUT / "rater_key.txt"
if own.exists():
    keys[own.read_text().strip()] = "jay"
for f in sorted((OUTPUT / "users").glob("*/rater_key.txt")):
    keys[f.read_text().strip()] = f.parent.name
if not keys:
    sys.exit("No rater keys yet: set Ratings.RelayUrl in config.json and run build_rating_page.py first.")
print(json.dumps(keys))
