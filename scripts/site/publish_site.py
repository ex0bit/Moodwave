"""Publish one listener's pages to GitHub Pages: https://<owner>.github.io/Moodwave/<name>/

  python3 scripts/site/publish_site.py                # yours (the ListenBrainz user in config.json)
  python3 scripts/site/publish_site.py --user NAME    # another listener's (Output/users/NAME/)
      --no-push    commit onto the local gh-pages only
      --out DIR    write the files to a folder and touch no branch (for a look on localhost)

  <name>/                       landing page: asks for the passphrase once, then links to
  <name>/river|sphere|rating/   the pages; whichever have been built. They open with what the landing page keeps.

Build them first: scripts/river/build_epochs.py and scripts/sphere/build_sphere.py here (both take --user), the rating
page in Moodwave-data.

The templates go online in clear and hold no data. Everything about the listener (history, scores, ear values) is in
the encrypted *.json files next to them, all with the listener's one passphrase: Output/rating/passphrase.txt or
Output/users/NAME/passphrase.txt, made on the first run. Whoever has it can read all of it, and send ratings in that
listener's name.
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
    f = (OUTPUT / "rating" if master else HOME) / "passphrase.txt"
    if not f.exists():
        words = [w for w in (SCRIPTS / "rating" / "eff_large_wordlist.txt").read_text(encoding="utf-8").split() if w.isalpha()]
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
    d = {k: d[k] for k in ("meta", "albums", "steps", "ranks", "steps_m", "ranks_m") if k in d}       # all the page reads
    d["meta"] = {"names": d["meta"]["names"], "plays": d["meta"]["plays"], "master": master}
    return d


def sphere():
    f = HOME / "sphere" / "data.json"
    return {**json.loads(f.read_text(encoding="utf-8")), "master": master} if f.exists() else None


def page(template):
    s = (SCRIPTS / template).read_text(encoding="utf-8")
    if s.count("/*__UNLOCK__*/") != 1:
        sys.exit(f"{template} has no UNLOCK marker.")
    return s.replace("/*__UNLOCK__*/", (SCRIPTS / "site" / "unlock.js").read_text(encoding="utf-8")).encode("utf-8")


pw = passphrase()
clear = {k: v for k, v in (("river", river()), ("sphere", sphere())) if v}
rf = HOME / "rating" / "data.json"
rating = json.loads(rf.read_text(encoding="utf-8")) if rf.exists() else None          # already encrypted by its builder
if rating and rating.get("enc") != "moodwave-aesgcm-v1":
    sys.exit(f"{rf} is not encrypted: build the rating page again.")
pages = [*clear, *(["rating"] if rating else [])]
if not pages:
    sys.exit(f"Nothing built yet for {name}.")
dump = lambda d: json.dumps(d, ensure_ascii=False, separators=(",", ":"))
r = crypt(pw, [dump({"user": name, "pages": pages}), *(dump(v) for v in clear.values())], [rating] if rating else [])
if not all(r["fits"]):
    sys.exit("The rating page was built with another passphrase: build it again.")
sealed = dict(zip(clear, r["out"][1:]), **({"rating": rating} if rating else {}))
me = {**r["out"][0], "lang": (rating or {}).get("lang", "en")}

TEMPLATE = {"river": "river/river.html", "sphere": "sphere/sphere.html", "rating": "rating/rating_page.html"}
files = {f"{name}/index.html": page("site/landing.html"), f"{name}/me.json": dump(me).encode()}
for p in pages:
    files[f"{name}/{p}/index.html"] = page(TEMPLATE[p])
    files[f"{name}/{p}/data.json"] = dump(sealed[p]).encode()

# addresses from before the landing pages (24 Dec 2026): yours go, another listener's forward to their landing page
drop, old = [f"{name}/"], (OUTPUT / "rating" if master else HOME) / "publish_path.txt"
if old.exists():
    rnd = old.read_text().strip().removeprefix("Moodwave/").split("/")[0]
    if master:
        drop.append(f"{rnd}/")
    else:
        hop = lambda up: f'<!doctype html><meta name=robots content=noindex><meta http-equiv="refresh" content="0;url={up}"><title>Moodwave</title><a href="{up}">Moodwave</a>'.encode()
        files |= {f"{name}/{rnd}/index.html": hop("../"), f"{name}/{rnd}/Rating/index.html": hop("../../")}

if args.out:
    for path, data in files.items():
        f = args.out / path; f.parent.mkdir(parents=True, exist_ok=True); f.write_bytes(data)
    print(f"{', '.join(pages)} -> {args.out / name}")
else:
    publish(args.repo, files, "Pages", args.branch, not args.no_push, drop)
    print(f"{pages_url(args.repo, name + '/')}  ({', '.join(pages)}; live a minute or two after the push)")
