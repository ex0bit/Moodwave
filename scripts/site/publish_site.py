"""Publish one listener's pages to GitHub Pages: https://<owner>.github.io/Moodwave/<name>/

  python3 scripts/site/publish_site.py                # yours (the ListenBrainz user in config.json)
  python3 scripts/site/publish_site.py --user NAME    # another listener's (Output/users/NAME/)
      --no-push    commit onto the local gh-pages only
      --out DIR    write the files to a folder and touch no branch (for a look on localhost)

  <name>/                       landing page: asks for the passphrase once, then links to
  <name>/river|sphere/          the pages; whichever have been built. They open with what the landing page keeps.
  <name>/<folder>/              any other folder of the library that holds a page.json ({html, lang, label}) and an encrypted
                                data.json: a page that isn't public itself, so its HTML goes online encrypted too.

Build them first: scripts/river/build_epochs.py and scripts/sphere/build_sphere.py (both take --user).

The templates go online in clear and hold no data. Everything about the listener (history, scores) is in the
encrypted *.json files next to them, all with the listener's one passphrase: Output/passphrase.txt or
Output/users/NAME/passphrase.txt, made on the first run. Whoever has it can read all of it.
Only your own River and Sphere show the controls that change the drawing ("master"); others view and step through.
That is a matter of what the page offers, not of protection. Encrypting uses Node."""
import argparse, json, re, secrets, subprocess, sys, pathlib, unicodedata
sys.path[:0] = [str(p) for p in pathlib.Path(__file__).resolve().parents[1].iterdir() if p.is_dir()]  # scripts/*
from moodwave_paths import CODE_ROOT, OUTPUT
from pages_publish import pages_url, publish

SCRIPTS = pathlib.Path(__file__).resolve().parents[1]
ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
ap.add_argument("--user", help="another listener (Output/users/NAME/)")
ap.add_argument("--repo", type=pathlib.Path, default=CODE_ROOT)
ap.add_argument("--branch", default="gh-pages")
ap.add_argument("--no-push", action="store_true")
ap.add_argument("--out", type=pathlib.Path)
args = ap.parse_args()

owner = json.loads((CODE_ROOT / "config.json").read_text(encoding="utf-8"))["ListenBrainz"]["User"].strip()
master = args.user in (None, owner)
name = owner if master else args.user
if not re.fullmatch(r"[A-Za-z0-9_-]+", name):
    sys.exit(f"{name!r} can't be a page address (letters, digits, - and _ only).")
HOME = OUTPUT if master else OUTPUT / "users" / name
if not HOME.is_dir():
    sys.exit(f"No library for {name}: run `dotnet run -- --user {name}` first.")

CRYPT = """
const c = require("crypto"), {pw, seal, check} = JSON.parse(require("fs").readFileSync(0, "utf8")), iter = 600000, b = x => x.toString("base64");
const out = seal.map(text => { const salt = c.randomBytes(16), iv = c.randomBytes(12), a = c.createCipheriv("aes-256-gcm", c.pbkdf2Sync(pw, salt, iter, 32, "sha256"), iv);
  const ct = Buffer.concat([a.update(text, "utf8"), a.final(), a.getAuthTag()]); return {enc: "moodwave-aesgcm-v1", iter, salt: b(salt), iv: b(iv), ct: b(ct)}; });
const fits = check.map(e => { try { const ct = Buffer.from(e.ct, "base64"), d = c.createDecipheriv("aes-256-gcm", c.pbkdf2Sync(pw, Buffer.from(e.salt, "base64"), e.iter, 32, "sha256"), Buffer.from(e.iv, "base64"));
  d.setAuthTag(ct.subarray(-16)); d.update(ct.subarray(0, -16)); d.final(); return true; } catch { return false; } });
process.stdout.write(JSON.stringify({out, fits}));
"""


def crypt(pw, seal, check):
    r = subprocess.run(["node", "-e", CRYPT], input=json.dumps({"pw": pw, "seal": seal, "check": check}), capture_output=True, text=True, encoding="utf-8")
    if r.returncode:
        sys.exit(f"Encrypting failed (needs Node): {r.stderr.strip()}")
    return json.loads(r.stdout)


def passphrase():
    f = HOME / "passphrase.txt"
    if not f.exists():
        words = [w for w in (SCRIPTS / "site" / "eff_large_wordlist.txt").read_text(encoding="utf-8").split() if w.isalpha()]
        f.parent.mkdir(parents=True, exist_ok=True)
        f.write_text("-".join(secrets.choice(words) for _ in range(4)) + "\n", encoding="utf-8")
        print(f"New passphrase for {name}: {f}")
    raw = unicodedata.normalize("NFC", f.read_text(encoding="utf-8")).strip().lower()      # as the page reads it
    pw = "-".join(w for w in re.split(r"[\s,;_\-]+", raw) if w)
    return pw if len(pw) >= 12 else sys.exit(f"{f} is empty or too short.")


def river():
    f = max((HOME / "river").glob("epochs_*.json"), default=None, key=lambda p: p.stat().st_mtime)
    if not f:
        return None
    d = json.loads(f.read_text(encoding="utf-8"))
    d = {k: d[k] for k in ("meta", "albums", "steps", "ranks", "steps_m", "ranks_m", "songs", "song_ponds", "ponds", "loops", "currents") if k in d}       # all the page reads
    d["meta"] = {"names": d["meta"]["names"], "plays": d["meta"]["plays"], "master": master}
    return d


def sphere():
    f = HOME / "sphere" / "data.json"
    return {**json.loads(f.read_text(encoding="utf-8")), "master": master} if f.exists() else None


UNLOCK = (SCRIPTS / "site" / "unlock.js").read_text(encoding="utf-8")


def page(template):
    s = (SCRIPTS / template).read_text(encoding="utf-8")
    if s.count("/*__UNLOCK__*/") != 1:
        sys.exit(f"{template} has no UNLOCK marker.")
    return s.replace("/*__UNLOCK__*/", UNLOCK).encode("utf-8")


pw = passphrase()
clear = {k: v for k, v in (("river", river()), ("sphere", sphere())) if v}
locked = {p.parent.name: json.loads(p.read_text(encoding="utf-8")) for p in sorted(HOME.glob("*/page.json"))}
data = {k: json.loads((HOME / k / "data.json").read_text(encoding="utf-8")) for k in locked}                        # already encrypted by its builder
if any(d.get("enc") != "moodwave-aesgcm-v1" for d in data.values()):
    sys.exit("The data.json next to a page.json is not encrypted: build that page again.")
pages = [*clear, *locked]
if not pages:
    sys.exit(f"Nothing built yet for {name}.")
dump = lambda d: json.dumps(d, ensure_ascii=False, separators=(",", ":"))
me = {"user": name, "pages": pages, "labels": {k: v["label"] for k, v in locked.items()}}
r = crypt(pw, [dump(me), *(dump(v) for v in clear.values()), *(dump(v["html"].replace("/*__UNLOCK__*/", UNLOCK)) for v in locked.values())], list(data.values()))
if not all(r["fits"]):
    sys.exit("A page was built with another passphrase: build it again.")
sealed = dict(zip([*clear, *locked], r["out"][1:]))
lang = next((v["lang"] for v in locked.values()), "en")

TEMPLATE = {"river": "river/river.html", "sphere": "sphere/sphere.html"}
files = {f"{name}/index.html": page("site/landing.html"), f"{name}/me.json": dump({**r["out"][0], "lang": lang}).encode()}
for p in clear:
    files |= {f"{name}/{p}/index.html": page(TEMPLATE[p]), f"{name}/{p}/data.json": dump(sealed[p]).encode()}
for p in locked:
    files |= {f"{name}/{p}/index.html": page("site/locked.html"), f"{name}/{p}/page.json": dump(sealed[p]).encode(), f"{name}/{p}/data.json": dump(data[p]).encode()}

# addresses from before the landing pages (old_paths.txt, one per line, below <name>/) forward to the landing page
old = HOME / "old_paths.txt"
for path in old.read_text(encoding="utf-8").split() if old.exists() else []:
    up = "../" * (path.count("/") + 1)
    files[f"{name}/{path}/index.html"] = f'<!doctype html><meta name=robots content=noindex><meta http-equiv="refresh" content="0;url={up}"><title>Moodwave</title><a href="{up}">Moodwave</a>'.encode()

if args.out:
    for path, data in files.items():
        f = args.out / path; f.parent.mkdir(parents=True, exist_ok=True); f.write_bytes(data)
    print(f"{', '.join(pages)} -> {args.out / name}")
else:
    publish(args.repo, files, "Pages", args.branch, not args.no_push, [f"{name}/"])
    print(f"{pages_url(args.repo, name + '/')}  ({', '.join(pages)}; live a minute or two after the push)")
