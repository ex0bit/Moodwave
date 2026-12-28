"""Checks that the C# loops, ponds and pond names (Loops/, `dotnet run -- --loops`) match the Python reference.

Runs both on the same history, twice: with an empty list of names, and with a list given on an earlier day (60 % of the
history), so that recognising, keeping and renaming ponds is compared as well. Touches neither pond_names.json nor
loops.json; the C# run writes its own Output/work/loops_csharp.json.

  python3 scripts/loops/compare_csharp.py [--user NAME]
"""
import argparse, copy, json, pathlib, sqlite3, subprocess, sys, tempfile
sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1] / "common"))
import loops as L
import pond_names as P
from moodwave_paths import CODE_ROOT, library

ap = argparse.ArgumentParser()
ap.add_argument("--user")
args = ap.parse_args()
home = library(args.user)
con = sqlite3.connect(f"file:{home / 'scrobbles.db'}?mode=ro", uri=True)
h = L.History(con.execute("SELECT uts, artist, track, album FROM scrobbles ORDER BY uts, artist, track"))
music, found = P.Music(home, args.user), L.find_loops(h, h.song)
ponds = L.merge_ponds(L.learn_ponds(h)[-1][1])
subprocess.run(["dotnet", "build", "-v", "q", "--nologo", str(CODE_ROOT / "Moodwave.csproj")], check=True, stdout=subprocess.DEVNULL)

n = int(0.6 * len(h.song))
past = copy.copy(h)
past.uts, past.song, past.day, past.session = h.uts[:n], h.song[:n], h.day[:n], h.session[:n]
past.start = [x for x in h.start if x < n]
earlier = []
P.give_names(past, L.merge_ponds(L.learn_ponds(past)[-1][1]), earlier, music)
earlier[0]["fun"] = True                                           # one that must get a new name
for e in earlier[1:4]:                                             # and three named for quite different music
    e["named_for"] = earlier[-1]["named_for"]
ok = True
for case, store in (("no names yet", []), ("names from an earlier day", earlier)):
    with tempfile.TemporaryDirectory() as tmp:
        file = pathlib.Path(tmp) / "names.json"
        file.write_text(json.dumps(store), encoding="utf-8")
        subprocess.run(["dotnet", "run", "--no-build", "--project", str(CODE_ROOT / "Moodwave.csproj"), "--", "--loops", *(["--user", args.user] if args.user else []),
                        "--names", str(file)], check=True)
        names = P.give_names(h, ponds, store, music)
        same_store = json.loads(file.read_text(encoding="utf-8")) == json.loads(json.dumps(store))
    named = [(name, songs) for name, (_, songs) in zip(names, ponds)]
    theirs = json.loads((home / "work" / "loops_csharp.json").read_text(encoding="utf-8"))
    mine = L.report(h, found, named)
    same = [mine["loops"] == theirs["loops"], mine["ponds"] == theirs["ponds"], same_store]
    print(f"{case}: loops {'same' if same[0] else 'DIFFERENT'} ({len(found)}), ponds {'same' if same[1] else 'DIFFERENT'} ({len(ponds)}), "
          f"list of names {'same' if same[2] else 'DIFFERENT'} ({sum(len(e['before']) for e in store)} renamed)")
    ok &= all(same)
sys.exit(0 if ok else 1)
