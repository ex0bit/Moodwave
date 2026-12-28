"""Text-only prompts for image models: the colour cube in hex codes, the listening data, and an open question about style."""
CUBE = """THE COLOUR CUBE
Every piece of music sits somewhere in a cube with three axes, each from -1 to +1:
V = valence (dark to bright), E = energy (gentle to intense), T = texture (tactile, played by hand, to ethereal, electronic, floating).
Each of the 8 corners is a kind of music with its own colour. Three shades each: near the middle of the cube / halfway out / at the corner.
{corners}
The exact middle of the cube ("Centre") is earth brown {centre}. Between corners the colours cross over quickly, so each keeps its own territory."""

DATA = """THE DATA: FIVE YEARS OF ONE PERSON'S LISTENING ({first} to {last})
Overall mix: {mix}.
On {silent} % of all days there was no music at all.

The same five years in 12 equal parts of five months, in order. "Volume" is how much was played, 100 = the fullest part. "Silent" is the share of days without music. Then the colours, in % of that part (under 2 % left out):
{parts}"""

RULES = """WHAT MATTERS
- This is a portrait of a person through their music, not a chart. Feel the data, don't plot it: what dominates, what cuts in, what is rare, when it was loud, when it went quiet. Exact numbers don't matter, the character does.
- In the first second it should say "this is one particular person", not "nice colours". Somebody with other data must get a clearly different picture.
- Use the hex colours as they are: full, rich, opaque. Don't fade them to pastel, don't stir them into mud, don't add colours that neither the data nor the idea asks for. Background: pure white or pure black, whichever makes the picture stronger.
- Nothing recognisable: no faces, notes, instruments, headphones, sound waves, flowers, planets. No text, numbers, legend, frame or signature. Square."""

HOW = """HOW WE WORK
I'm looking for a style, not a finished piece. {ask}
Before each picture, say in two sentences what the style is and how this person's data shaped it. Make one picture at a time. When I say "next", make one that differs from all earlier ones in material, composition and mood, not just in details."""

STYLES = {
    "0_open": ("Invent the style", """THE QUESTION
What does this person look like as abstract art? The style is entirely yours. Think of materials, tools, forces, scale and light. Think of what great abstract painters, printmakers, sculptors or photographers might do with it, but don't copy anyone. Surprise me.
Things I already know I like: thick, rich paint; bursts of energy; one bold gesture rather than many fussy ones. Things I don't: pale watercolour, neat stacked strips, smooth digital gradients, plastic-looking 3D. Go beyond this list.""",
               "First name eight very different styles in one line each, the last three of them ones I'd never expect. Then paint the one you believe in most."),
    "1_strokes": ("Strokes from the centre", """THE IDEA
Strokes of paint shoot out from one centre. The circle is the five years: each twelfth of it is one of the 12 parts, clockwise from the top. Within a twelfth, each colour is its own stroke, and the more it was played, the further it reaches. So loud times burst outwards and quiet times stay close to the centre.
OPEN: what a "stroke" is. Thrown, poured, brushed, dragged, sprayed, blown, torn? How liquid, how wide, how wild? How do neighbours meet? What happens in the centre? I picture liquid paint in full, rich colour, maybe a little gloss, without spider-web threads or clouds of droplets. Convince me of something better if you can.""",
                  "Paint your strongest answer first."),
    "2_paintball": ("Paintball", """THE IDEA
Somebody loads a paintball gun with this person's colours, in the amounts they were played, and fires about a hundred balls at a canvas at random. Balls differ a little in size. Silence is loaded too: for the days without music there are grey balls. Time plays no role here.
OPEN: everything about the impact. How hard do they hit, from how far, from which angle? Do they burst, run, crater, pile up, or scrape across? How much overlaps, how much canvas stays bare? Photograph, painting, or something in between? Only avoid neat dots, confetti and cartoon splats.""",
                    "Paint your strongest answer first."),
    "3_plaster": ("Thick as plaster", """THE IDEA
Abstract modern art in oil paint as thick as plaster, standing off the canvas. The colours take up about as much room as they were played, the rare ones are accents you discover late, and silence is allowed to be empty canvas. Time may play a role or not.
OPEN: the composition and the hand behind it. Calm masses or violence, a few huge gestures or many layers, knife, trowel, fingers or something else? Scraped, cracked, piled, carved? Matt or oily? It should look like a confident artist with something to say, not like decoration for a hotel lobby.""",
                  "Paint your strongest answer first."),
    "4_knife_clock": ("Knife clock", """THE IDEA
Oil paint as thick as plaster, pulled outwards from one centre with a wide palette knife. The circle is the five years: each twelfth of it is one of the 12 parts, clockwise from the top. Within a twelfth, each main colour is one single heavy pull, and the more it was played, the further it reaches. Loud times are huge pulls, quiet times short ones, and the uneven outline is part of the portrait.
OPEN: how strict or wild the circle is, how the pulls meet, break up and end, what piles up in the centre, how the light falls. It must never look like a flower, a sun or a pie chart; it should belong on a gallery wall.""",
                      "Paint your strongest answer first."),
}


def write(out, **facts):
    for name, (title, idea, ask) in STYLES.items():
        text = "\n\n".join(["Make abstract art from data. Everything you need is in this message.", idea, CUBE.format(**facts), DATA.format(**facts), RULES, HOW.format(ask=ask)])
        (out / f"{name}.txt").write_text(text + "\n", encoding="utf-8")
