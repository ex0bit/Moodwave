# Normalization

How artist, album and track names become keys, so every platform finds the same scores. Implemented in
`Core/Tools/Normalizer.cs` (C#) and `scripts/common/norm_v1.py` (Python); `data/normalization/norm_v1_vectors.json` is the
authority and runs as a unit test (`tests/Moodwave.Tests`).

## 1. Norm v1 (must be bit-identical everywhere)
If two platforms normalize "Beyoncé", "Sigur Rós", full-width characters or "feat." slightly differently, they compute different hashes and silently miss each other's scores. Normalization is therefore a **versioned spec with test vectors**, stored with every score table (`norm_version`).

Rules for `norm_version = 1` (implemented in `Core/Tools/Normalizer.cs`; the vectors in `data/normalization/norm_v1_vectors.json` are the authority):
1. Unicode **NFKC**.
2. **Remove invisible format characters** entirely: zero-width space, zero-width (non-)joiner, word joiner, BOM, soft hyphen (U+200B, U+200C, U+200D, U+2060, U+FEFF, U+00AD).
3. **Lowercase per character, context-free** (invariant culture), with U+0130 `İ` mapped to plain `i` first. No final-sigma rule (`ΟΔΟΣ` → `οδοσ`), no expansions (`ß` stays `ß`). This is deliberately *not* full case folding: Python's `str.lower()`, for example, applies context rules and must not be used in ports.
4. Unify punctuation variants: curly quotes, backtick and acute to `'`, curly and angle double quotes to `"`, all hyphens and dashes (U+2010 hyphen and U+2011 non-breaking hyphen, as used by MusicBrainz, plus figure, en and em dash, horizontal bar, minus, small and full-width hyphen-minus) to `-`.
5. Trim; collapse all whitespace runs (including non-breaking spaces) to one ASCII space.
6. **Alias key** for packaging noise only: a second key strips remaster / reissue / deluxe / anniversary markers, bare years, "bonus track", and featured-artist credits ("feat.", "ft.", "featuring", in the title *and* the artist field). Lookups try the primary key first, then the alias key.
7. **Never strip structural variants:** "live", "acoustic", "unplugged", "remix", "edit", "demo", "instrumental", "orchestral" stay in both keys. They are different recordings with different V-E-T (a live or acoustic version often differs sharply in energy and texture).
8. No transliteration and no accent stripping in v1 ("Sigur Rós" ≠ "Sigur Ros"); known variants are mapped by an alias table. NFKC (not NFKD) is deliberate: it keeps accented characters as single code points.

`data/normalization/norm_v1_vectors.json` (37 vectors: accents, NFKC, punctuation, whitespace and invisible characters, packaging aliases, structural variants, featured artists, Cyrillic, Japanese, German, Greek final sigma, Turkish dotted I, capital ß, decomposed accents, emoji) runs as a unit test on every platform build (`tests/Moodwave.Tests`). A change to any rule bumps `norm_version` and requires rebuilding every score table.
