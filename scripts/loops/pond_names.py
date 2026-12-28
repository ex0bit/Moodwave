"""Names for the song ponds, from their music (docs/loops-and-ponds.md). Used by loops.py; reference for Loops/PondNames.cs.

  name     adjective of the pond's mean V-E-T + its most common style: "Pure Polka"
  Swirl    instead of the adjective if the typical (median) song is more than FAR from that mean
  twins    ponds that would get the same name add their most played song, or the next one if that is taken
           (a song names only one pond, as long as there is another):
           "Pure Polka (Some Song)"
  fun name if the style or the V-E-T is unknown: three words, worked out from the pond's first song
Who chooses first: most visits (sessions with at least VISIT percent of its songs), then fewer songs, then more
artists, then the pond that appeared first.

A name stays. It is kept in pond_names.json in the listener's library, together with the songs it was given for. A pond
is recognised by its songs (at least half shared with the last known list). It gets a new name only if its V-E-T is more
than FAR from that of the songs it was named for (both measured with today's scores), or if it had a fun name and its
music is known by now. The old name stays linked. pond_names.json can't be worked out again: never delete it in a rebuild.
"""
import csv, hashlib, json, math, os, re
from collections import Counter, defaultdict
from datetime import date
from statistics import median
from norm_v1 import artist_key, normalize, track_key
from moodwave_paths import newest_baseline

FAR = 0.5
VISIT = 25
KNOWN = 0.5                     # part of all songs of both lists that must be shared to be the same pond

# adjectives of the sector names (NAMES in scripts/river/build_epochs.py): octant V, E, T: inner, core, outer.
# 001 is "The Void" there, without adjectives, so it has its own here
MOOD = {"000": ("Hazy", "Melancholic", "Sorrowful"), "001": ("Fading", "Deep", "Bottomless"),
        "010": ("Calm", "Defiant", "Relentless"), "011": ("Mellow", "Anxious", "Frantic"),
        "100": ("Vivid", "Cozy", "Velvet"), "101": ("Bittersweet", "Dreamy", "Hypnotic"),
        "110": ("Cautious", "Candid", "Pure"), "111": ("Reluctant", "Resonant", "Anthemic")}
WORDS = ("velvet tilted cozy grumpy midnight wobbly electric sleepy golden crooked silent spicy dusty random white perhaps".split(),
         "swinging jiffy shiny whispering barefoot tipsy dancing drowsy rusty humming flying stubborn purple aunty jabber lucky".split(),
         "comet otter teapot lantern badger trombone puddle walrus pickle heron moustache accordion knight jab wook kettle".split())
SEVERAL = re.compile(r",\s+|\s+&\s+|\s+x\s+|\s+(?:feat\.?|ft\.?|featuring|with|vs\.?)\s+", re.I)


def mood(vet):
    """The adjective of the sector (cube of 8 x 8 x 8) this V-E-T lies in."""
    cell = [min(7, max(0, int((x + 1.0) / 0.25))) for x in vet]
    steps = sum(i - 3 if i >= 4 else 4 - i for i in cell)
    return MOOD["".join("1" if i >= 4 else "0" for i in cell)][0 if steps <= 4 else 2 if steps >= 11 else 1]


def read_vet(home, user):
    """{track key: V-E-T} from the baseline the River uses; {} if nothing is scored yet."""
    if not any((home / "baselines").glob("*/track_vectors_merged.csv")):
        return {}
    file = home / "baselines" / newest_baseline(home) / "track_vectors_merged.csv"
    if not file.exists():
        return {}
    with open(file, encoding="utf-8") as f:
        return {r["track_key"]: tuple(float(r[a]) for a in "vet") for r in csv.DictReader(f)}


class Music:
    """V-E-T and styles of a song (artist, track, album)."""

    def __init__(self, home, user=None):
        self.vectors, self.albums, self.artists = read_vet(home, user), {}, defaultdict(lambda: (Counter(), Counter()))
        path = home / "styles.csv"
        if path.exists():
            with open(path, encoding="utf-8") as f:
                for r in csv.DictReader(f):
                    both = (r["genres"].split("|"), [x for x in r["styles"].split("|") if x])
                    self.albums[artist_key(r["artist"]), normalize(r["album"])] = both
                    for labels, count in zip(both, self.artists[artist_key(r["artist"])]):
                        count.update(labels)

    def vet(self, artist, track):
        v = self.vectors.get(track_key(artist, track)) or self.vectors.get(track_key(SEVERAL.split(artist)[0], track))
        return v if v and any(v) else None

    def labels(self, artist, album):
        """(genres, styles) of the album, else the most common ones of the artist."""
        if (artist_key(artist), album) in self.albums:
            return self.albums[artist_key(artist), album]
        for a in (artist, SEVERAL.split(artist)[0]):
            if artist_key(a) in self.artists:
                genres, styles = self.artists[artist_key(a)]
                return [x for x, _ in genres.most_common(2)], [x for x, _ in styles.most_common(3)]
        return [], []


def short(title):
    """A song title without its guests: "Tuesday (feat. Danelle Sandoval)" -> "Tuesday"."""
    return re.sub(r"\s*[(\[](?:feat|ft|with)\b[^)\]]*[)\]]", "", title, flags=re.I).strip() or title


def title_in(name):
    """The song in the brackets of a pond's name, "" without one."""
    return name.partition(" (")[2][:-1]


def middle(vectors):
    return tuple(math.fsum(v[i] for v in vectors) / len(vectors) for i in range(3)) if vectors else None


def fun_name(founder, taken):
    n = 0
    while True:
        x = hashlib.sha256(f"{track_key(*founder)}|{n}".encode("utf-8")).digest()
        name = "-".join(w[x[i] % len(w)] for i, w in enumerate(WORDS))
        if normalize(name) not in taken:
            return name
        n += 1


def most(count):
    return min(count, key=lambda x: (-count[x], x)) if count else None


def recognise(ponds, store):
    """{pond: entry of the store}: the pairs with the largest shared part of their songs first, each used once."""
    where, pairs = defaultdict(list), []
    for n, entry in enumerate(store):
        for song in entry["songs"]:
            where[tuple(song)].append(n)
    for i, songs in enumerate(ponds):
        for n, common in Counter(n for song in songs for n in where[song]).items():
            share = common / (len(songs) + len(store[n]["songs"]) - common)
            if share >= KNOWN:
                pairs.append((-share, n, i))
    out, used = {}, set()
    for _, n, i in sorted(pairs):
        if i not in out and n not in used:
            out[i] = store[n]
            used.add(n)
    return out


def give_names(h, ponds, store, music):
    """Names for ponds [(founder song, songs)], as numbers of h. Changes and extends the store. Returns [name]."""
    today = date.fromordinal(719163 + h.day[-1]).isoformat()
    plays, first, where = Counter(h.song), {}, defaultdict(list)
    for i, k in enumerate(h.song):
        first.setdefault(k, i)
    for i, (_, songs) in enumerate(ponds):
        for k in songs:
            where[k].append(i)
    visits = Counter()
    for a, b in zip(h.start, h.start[1:] + [len(h.song)]):
        for i, c in Counter(i for k in set(h.song[a:b]) for i in where.get(k, ())).items():
            visits[i] += 100 * c >= VISIT * len(ponds[i][1])

    base = []                                                      # the name without a song; None: fun name
    for _, songs in ponds:
        genres, styles = Counter(), Counter()
        for k in songs:
            g, s = music.labels(h.names[k][0], h.album[k][1])
            genres.update(set(g))
            styles.update(set(s))
        vectors = [v for v in (music.vet(*h.names[k]) for k in sorted(songs)) if v]
        m, style = middle(vectors), most(styles) or most(genres)
        base.append(None if not m or not style else
                    f"{'Swirl' if median(math.dist(v, m) for v in vectors) > FAR else mood(m)} {style}")

    keys = [{h.names[k] for k in songs} for _, songs in ponds]
    known, names, new = recognise(keys, store), [None] * len(ponds), []
    for i, songs in enumerate(keys):
        entry = known.get(i)
        if entry:
            now, then = (middle([v for v in (music.vet(*s) for s in sorted(map(tuple, x))) if v]) for x in (songs, entry["named_for"]))
            moved = now and then and math.dist(now, then) > FAR
            if not moved and not (entry["fun"] and base[i]):
                names[i] = entry["name"]
                entry.update(songs=sorted(songs), seen=today)
                continue
        new.append(i)

    # a name once given is never given to another pond, not even an old one
    taken = {normalize(n) for e in store for n in (e["name"], *(b["name"] for b in e["before"]))}
    used = {normalize(title_in(n)) for e in store for n in (e["name"], *(b["name"] for b in e["before"]))}     # songs in names
    in_use = Counter(e["base"] for e in store) + Counter(base[i] for i in new)
    new.sort(key=lambda i: (-visits[i], len(ponds[i][1]), -len({artist_key(h.names[k][0]) for k in ponds[i][1]}),
                            sorted(first[k] for k in ponds[i][1]), i))
    for i in new:
        name = base[i]
        if not name:
            name = fun_name(h.names[ponds[i][0]], taken)
        elif in_use[name] > 1 or normalize(name) in taken:
            songs = sorted(ponds[i][1], key=lambda k: (normalize(short(h.names[k][1])) in used, -plays[k], h.names[k]))
            name = next((x for k in songs if normalize(x := f"{base[i]} ({short(h.names[k][1])})") not in taken), None) \
                or f"{base[i]} ({fun_name(h.names[ponds[i][0]], taken)})"
        taken.add(normalize(name))
        used.add(normalize(title_in(name)))
        names[i], songs = name, sorted(keys[i])
        given = dict(name=name, base=base[i], fun=not base[i], since=today, seen=today, songs=songs, named_for=songs)
        if i in known:
            old = known[i]
            old["before"].append(dict(name=old["name"], since=old["since"], until=today))
            old.update(given)
        else:
            store.append(dict(given, before=[]))
    return names


def load(home):
    store = home / "pond_names.json"
    return json.loads(store.read_text(encoding="utf-8")) if store.exists() else []


def save(home, store):
    """Writes a new file first, so a crash can't leave half a list."""
    part = home / "pond_names.json.part"
    part.write_text(json.dumps(store, ensure_ascii=False, indent=1), encoding="utf-8")
    os.replace(part, home / "pond_names.json")
