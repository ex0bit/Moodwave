# Loops and song ponds

What keeps coming round in a listening history, and which songs belong together. Both only count plays; they describe the listening, never the listener. Everything is deterministic: counting and fixed limits, no randomness, no model, no network. The same history always gives the same result.

Built in Python (`scripts/loops/`, the reference) and C# (`Loops/`, run by the app after every sync, or `dotnet run -- --loops`). Both must match exactly: `python3 scripts/loops/compare_csharp.py [--user NAME]`.

## Loops

The definition is the detector:

- **Seed:** any block of 25 to 100 plays.
- **Lap:** at least 50 % of the seed's plays come back in a later block of at most 1.5 times its length. Counted play for play: a song played ten times in the seed must come back ten times to count for ten.
- **Pace:** every two laps in a row fit into ten times the seed's length.
- **Loop:** four laps, without a silence longer than five times the usual gap between two laps (the median, at least a day).
- **Passing the torch:** every later block is a seed again. Streaks that overlap and share at least half of the smaller one's songs are one loop, so a loop can change its songs, and it ends when no block finds four laps any more.

A loop is noticed the moment its fourth lap is complete; nothing after that play is needed. Songs that merely run alongside other music are no loop: in every lap, at least a third of the plays are the loop's own.

In reshuffled histories (same sessions, songs swapped) some loops remain by chance, so some real-looking ones may be chance too, and nothing shows which. A loop can also be over by the day it is noticed. **Loops are therefore shown as a look back, not as a live alert.**

Each loop gets a label: *album* (80 % of its songs from one album), *playlist* (90 % of the songs are followed by their usual next one) or *pool*.

## Song ponds

Two songs are together on a day if they are played in one session, at most 20 plays apart. A song belongs to another one's pond if they were together on at least 2 days, and on more days than chance explains, given how often each is played (Poisson, false discovery rate 1 %). A pond has at least 10 songs. Ponds need a year of history and are learned again every half year.

Every song starts with its own group. From the largest down, groups that share half of their songs with a pond's first group join it. Then the ponds themselves are compared: as long as two share at least half of the smaller one's songs, the most similar two become one. A song stays in a pond if it is in at least 20 % of the groups joined there. A song can be in several ponds, or in none: those played too rarely, or never regularly with the same songs.

Ponds say which familiar group a loop belongs to. They don't influence what is found.

## Names

- **Adjective + style:** the adjective of the sector where the pond's mean V-E-T lies (rendering-spec §1) and its most common music style, e.g. *Pure Polka*. The Void has no adjectives there, so ponds use *Fading*, *Deep* and *Bottomless*.
- ***Swirl*** instead of the adjective if the typical song is more than 0.5 from that mean: the pond has no corner.
- **Twins** add their most played song in brackets, or the next one if that is taken. A song names only one pond, as long as another is free.
- **Fun names** (three words) if the style or the V-E-T isn't known yet; replaced once it is.
- **Who chooses first:** most visits (sessions with at least 25 % of the pond's songs), then fewer songs, then more artists, then the one that appeared first.
- **A name stays.** A pond is recognised by its songs (at least half shared) and renamed only if its V-E-T moves by more than 0.5. The old name stays linked, and no name is ever given to a second pond.

`Output/pond_names.json` keeps the names. It can't be worked out again from the plays: **never delete it.** `Output/work/loops.json` is rebuilt every time; the River reads the ponds from it (rendering-spec §2.11). Both are personal data.
