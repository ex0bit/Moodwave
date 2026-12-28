"""Golden check of the C# River (River/, `dotnet run -- --river`) against the Python build (build_epochs.py).

Both read the same scrobbles and baseline; every reading, hill id, stream id, split and rank must match exactly
(numbers as written, after the same rounding).

  python3 scripts/river/build_epochs.py && dotnet run -- --river && python3 scripts/river/compare_csharp.py
"""
import argparse, json, sys, pathlib
sys.path[:0] = [str(p) for p in pathlib.Path(__file__).resolve().parents[1].iterdir() if p.is_dir()]  # scripts/*
from moodwave_paths import OUTPUT, newest_baseline

ap = argparse.ArgumentParser()
ap.add_argument("--baseline", default=newest_baseline(OUTPUT))
args = ap.parse_args()
files = {"Python": OUTPUT / "river" / f"epochs_{args.baseline}.json", "C#": OUTPUT / "river" / "river_csharp.json"}
for name, f in files.items():
    if not f.exists():
        sys.exit(f"No {name} build at {f}: run " + ("scripts/river/build_epochs.py" if name == "Python" else "dotnet run -- --river") + " first.")
py = json.load(open(files["Python"], encoding="utf-8"))
cs = json.load(open(files["C#"], encoding="utf-8"))


def diff(x, y, path, out):
    if len(out) >= 5:
        return
    if isinstance(x, dict) and isinstance(y, dict):
        if list(x) != list(y):
            out.append(f"{path}: keys {list(x)[:6]} vs {list(y)[:6]}"); return
        for k in x:
            diff(x[k], y[k], f"{path}/{k}", out)
    elif isinstance(x, list) and isinstance(y, list):
        if len(x) != len(y):
            out.append(f"{path}: {len(x)} vs {len(y)} items"); return
        for i, (p, q) in enumerate(zip(x, y)):
            diff(p, q, f"{path}[{i}]", out)
    elif x != y or isinstance(x, bool) != isinstance(y, bool):
        out.append(f"{path}: {x!r} vs {y!r}")


ok = True
for k in ("steps", "ranks", "steps_m", "ranks_m"):
    out = []
    diff(py.get(k), cs.get(k), k, out)
    print(f"{k:8} {'identical' if not out else 'DIFFERENT'}")
    for line in out:
        print("   ", line)
    ok &= not out
for k in ("songs", "song_ponds", "ponds", "loops", "currents"):   # the step down and the hashes
    out = []
    diff(py.get(k), cs.get(k), k, out)
    print(f"{k:10} {'identical' if not out else 'DIFFERENT'} ({len(py.get(k) or [])})")
    for line in out:
        print("   ", line)
    ok &= not out
named = [i for i in cs["albums"] if py["albums"].get(i) != cs["albums"][i]]
print(f"albums   {len(cs['albums'])} named, {len(named)} differ")
ok &= not named
sys.exit(0 if ok else 1)
