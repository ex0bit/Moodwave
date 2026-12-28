"""Hashes for the River's currents (docs/rendering-spec.md §2.3): #K7M2QX, given once and kept for life.

A hash is the current's first play: the second it was played, counted from 2002 (6 x 5 bits last 34 years) and scrambled so
that neighbours look different. first_play() turns it back, and the history says which song that was: so anyone who has a
hash can read that date and time. Every current keeps its hash in Output/currents.json. With new plays the same currents
come out again and are found by their birth. When scores change, births move; then a current is recognised by its songs.
"""
LETTERS = "23456789ABCDEFGHJKLMNPQRSTUVWXYZ"        # 32 characters, without 0/O and 1/I
APART = 120                                         # seconds between a birth and the plays around it
SONGS, SHARE = 20, 0.5                              # a current is known by its 20 most played songs; half must be the same


START, BITS, MIX, UNMIX = 1009843200, 2 ** 30, 0x2545F491, 0x1B873593      # 1 Jan 2002; two odd numbers


def too_close(seconds):
    """Of all plays in order: the seconds less than 2 minutes from the play before or after. The song had no time to play
    (skips, imports, batches), so such a play is never a birth."""
    near = [False] + [b - a < APART for a, b in zip(seconds, seconds[1:])] + [False]
    return {uts for i, uts in enumerate(seconds) if near[i] or near[i + 1]}


def hash_of(uts):
    x = (uts - START) * MIX % BITS
    x = (x ^ (x >> 15)) * UNMIX % BITS
    return "".join(LETTERS[x >> shift & 31] for shift in range(25, -1, -5))


def first_play(code):
    """Back from the hash to the second of the first play."""
    x = 0
    for c in code:
        x = x * 32 + LETTERS.index(c)
    x = x * pow(UNMIX, -1, BITS) % BITS
    return (x ^ (x >> 15)) * pow(MIX, -1, BITS) % BITS + START


def make_hash(plays, taken):
    """The first play whose hash is free and doesn't read as a colour (#A3F29C)."""
    for uts in plays:
        h = hash_of(uts)
        if h not in taken and any(c > "F" for c in h):
            return h
    raise ValueError("no free hash")


def name_currents(currents, song_keys, stored):
    """currents: id -> (date of its first reading, summit there, seconds of its plays there, plays per song id). Returns (id -> hash, the new list to store)."""
    out, rows = {}, {}
    for i in sorted(currents):
        born, summit, _, plays = currents[i]
        top = sorted(((-n, song_keys[x]) for x, n in plays.items()))[:SONGS]
        rows[i] = {"born": born, "place": [round(v, 3) + 0.0 for v in summit], "songs": [k for _, k in top]}
    by_birth = {(s["born"], *s["place"]): s["hash"] for s in stored}
    for i, r in rows.items():
        if (r["born"], *r["place"]) in by_birth:
            out[i] = by_birth[(r["born"], *r["place"])]
    free = [s for s in stored if s["hash"] not in out.values()]
    pairs = []
    for i, r in rows.items():
        for s in free if i not in out else ():
            both = len(set(r["songs"]) & set(s["songs"]))
            if both and both >= SHARE * min(len(r["songs"]), len(s["songs"])):
                pairs.append((-both, i, s["hash"]))
    used = set(out.values())
    for _, i, h in sorted(pairs):
        if i not in out and h not in used:
            out[i] = h; used.add(h)
    taken = {s["hash"] for s in stored}
    for i, r in rows.items():
        if i not in out:
            out[i] = make_hash(currents[i][2], taken); taken.add(out[i])
    new = {out[i]: {"hash": out[i], **r} for i, r in rows.items()}
    # a hash that isn't in use now is kept too: its current may come back with the next scores
    return out, [new.pop(s["hash"], s) for s in stored] + [new[out[i]] for i in rows if out[i] in new]
