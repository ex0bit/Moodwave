"""Python port of Norm v1 (Tools/Normalizer.cs; rules in docs/cloud-middle-layer.md §5.5).

Research scripts must use this, not str.lower()/casefold(): the C# app stores tags and entity keys
under Norm v1 keys, and Python's own casing differs (final sigma, Turkish İ, ß).

Self-test against the shared vectors:  python3 scripts/common/norm_v1.py
(Single source: the private research pipeline loads this file from here.)
"""
import hashlib
import json
import re
import unicodedata

NORM_VERSION = 1
_I = re.I
_SINGLE_QUOTES = re.compile(r"[’‘‚‛`´]")
_DOUBLE_QUOTES = re.compile(r"[“”„‟«»]")
_DASHES = re.compile("[\u2010\u2011\u2012\u2013\u2014\u2015\u2212\uFE63\uFF0D]")
_WHITESPACE = re.compile(r"\s+")
_INVISIBLE = re.compile("[​‌‍⁠﻿­]")
_ARTIST_FEAT = re.compile(r"\s+(?:feat\.?|ft\.?|featuring)\s+.+$", _I)
_TRACK_FEAT = _ARTIST_FEAT
_BRACKETS = re.compile(r"([\(\[])([^\)\]]+)([\)\]])")
_DASH_TAIL = re.compile(r"\s+-\s+([^-]+)$")
_PACKAGING = re.compile(r"\b(?:remaster(?:ed)?|reissue|deluxe|anniversary|edition|bonus\s+track|bonus\s+version|\d{4})\b", _I)
_STRUCTURAL = re.compile(r"\b(?:live|acoustic|unplugged|remix|edit|demo|instrumental|orchestral)\b", _I)
_FEAT_MARKER = re.compile(r"\b(?:feat\.?|ft\.?|featuring)\b", _I)
_FEAT_LEADING = re.compile(r"^(?:feat\.?|ft\.?|featuring)\b", _I)
_FEAT_TAIL_IN_BRACKET = re.compile(r"[\s,/–-]+(?:feat\.?|ft\.?|featuring)\b.*$", _I)


def _lower(s: str) -> str:
    """Per-character, context-free lowercase (like .NET ToLowerInvariant); İ -> i."""
    s = s.replace("İ", "i")
    out = []
    for ch in s:
        low = ch.lower()
        out.append(low if len(low) == 1 else ch)
    return "".join(out)


def normalize(text) -> str:
    if text is None or not str(text).strip():
        return ""
    s = unicodedata.normalize("NFKC", str(text))
    s = _INVISIBLE.sub("", s)
    s = _lower(s)
    s = _SINGLE_QUOTES.sub("'", s)
    s = _DOUBLE_QUOTES.sub('"', s)
    s = _DASHES.sub("-", s)
    return _WHITESPACE.sub(" ", s).strip()


def _clean_feat_in_brackets(t: str) -> str:
    def repl(m):
        open_b, content, close_b = m.group(1), m.group(2).strip(), m.group(3)
        if _FEAT_MARKER.search(content):
            if _FEAT_LEADING.search(content):
                return ""
            cleaned = _FEAT_TAIL_IN_BRACKET.sub("", content).strip()
            return f"{open_b}{cleaned}{close_b}" if cleaned else ""
        return m.group(0)
    return _BRACKETS.sub(repl, t)


def _strip_noise(m, group):
    part = m.group(group).strip()
    if _STRUCTURAL.search(part):
        return m.group(0)
    return "" if _PACKAGING.search(part) else m.group(0)


def normalize_alias(text, is_artist: bool = False) -> str:
    r = normalize(text)
    if not r:
        return r
    if is_artist:
        r = _ARTIST_FEAT.sub("", r)
    else:
        r = _clean_feat_in_brackets(r)
        r = _TRACK_FEAT.sub("", r)
        r = _BRACKETS.sub(lambda m: _strip_noise(m, 2), r)
        r = _DASH_TAIL.sub(lambda m: _strip_noise(m, 1), r)
    return _WHITESPACE.sub(" ", r).strip()


def artist_key(artist) -> str:
    return normalize(artist)


def album_key(artist, album) -> str:
    return f"{normalize(artist)}:::{normalize(album)}"


def track_key(artist, track) -> str:
    return f"{normalize(artist)}:::{normalize(track)}"


def track_alias_key(artist, track):
    primary = track_key(artist, track)
    alias = f"{normalize_alias(artist, True)}:::{normalize_alias(track, False)}"
    return None if alias == primary else alias


def hash64(key: str) -> int:
    return int.from_bytes(hashlib.sha256(key.encode("utf-8")).digest()[:8], "big")


if __name__ == "__main__":
    from pathlib import Path
    data = json.loads((Path(__file__).resolve().parents[2] / "data" / "normalization" / "norm_v1_vectors.json").read_text(encoding="utf-8"))
    failed = 0
    for v in data["vectors"]:
        pk = track_key(v["raw_artist"], v["raw_track"])
        ok = (pk == v["expected_primary_key"]
              and f"{hash64(pk):d}" == v["expected_primary_hash_uint64"]
              and track_alias_key(v["raw_artist"], v["raw_track"]) == v["expected_alias_key"])
        if not ok:
            failed += 1
            print("FAIL", v["id"], repr(pk))
    print(f"{len(data['vectors']) - failed}/{len(data['vectors'])} Norm v1 vectors pass")
