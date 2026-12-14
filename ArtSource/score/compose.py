"""Render original Pyramid 3D cues. Times are written in beats unless noted."""
import argparse
import fetch
from sampler import Score

OUT = fetch.ROOT.parents[1] / "Builds" / "Score"

# D, E-flat, F-sharp, G, A, B-flat, C, with occasional F-natural.
# Low bass, open fifth, middle voice, upper colour, high arpeggio.
HARMONY = {
    "D": (38, 45, 50, 54, 57, 62, 69),
    "e": (39, 46, 51, 55, 58, 63, 67),
    "g": (31, 43, 50, 55, 58, 62, 70),
    "c": (36, 43, 48, 51, 55, 63, 67),
    "b": (34, 41, 46, 50, 53, 62, 65),
    "a": (33, 45, 48, 51, 57, 60, 63),
    "d": (38, 45, 50, 53, 57, 62, 69),
    "s": (38, 45, 50, 55, 57, 62, 67),
    "C": (36, 43, 48, 55, 58, 60, 67),
}


def chord(s, pos, beat, name, weight=1, airy=False):
    chord = HARMONY[name]
    s.note("bass", chord[0], pos, 4*beat, .59*weight, .09, release=.61)
    s.note("cello", chord[1], pos+.07, 4.11*beat, .52*weight, .34, attack=.35)
    s.note("viola", chord[3], pos+beat*.35, 3.76*beat, .31*weight, -.26, attack=.61)
    if airy:
        s.note("violin", chord[5]+12, pos+beat*.5, 3.37*beat, .14*weight, -.4, attack=.95)


# Eight-beat phrases. Leave space between woodwind entrances and the answering strings.
CALL = (
    (0, 62, 1.57), (1.59, 63, .29), (2, 66, 1.44), (3.5, 67, .47),
    (4, 69, 1.45), (5.5, 70, .25), (5.82, 69, .48), (6.5, 67, 1.13))
REPLY = (
    (.27, 67, .58), (.99, 66, 1.78), (3, 63, .86), (4, 62, 2.87))
BRIDGE = (
    (.12, 74, 1.77), (2, 72, .55), (2.66, 70, 1.02), (3.85, 69, .42),
    (4.39, 67, 1.43), (6, 63, 1.4))
RETURN = (
    (0, 62, .54), (.62, 63, .42), (1.15, 66, .49), (1.75, 67, .21), (2, 66, 1.45),
    (3.55, 63, .39), (4, 62, 3.14))
LAMENT = (
    (0, 69, 1.32), (1.49, 67, .42), (2, 65, 1.75), (4, 62, 1.43),
    (5.61, 63, .5), (6.25, 62, 1.1))
RISE = (
    (0, 67, 1.47), (1.53, 69, .37), (2, 70, 1.37), (3.53, 72, .38),
    (4, 74, 1.86), (6.03, 75, .24), (6.28, 74, .82))


def melody(s, part, notes, pos, beat, level=1, shift=0, pan=-.06):
    for offset, n, length in notes:
        swell = 1 if length >= 1.15 else .74 if length < .5 else .91
        s.note(part, n+shift, pos+offset*beat, length*beat, level*swell,
               pan, attack=min(.096, length*beat*.25), release=min(.32, length*beat*.32),
               vibrato=True)


def strings(s, pos, beat, harmony, pattern, gain, part="harp", pan=-.44):
    chord = HARMONY[harmony]
    for t, degree, volume in pattern:
        s.note(part, chord[degree], pos + t*beat, 2.43*beat, volume*gain, pan)


def hands(s, pos, beat, number, power):
    soft = number % 2
    s.hit("frame", soft, pos, .79*power, -.15, .90)
    s.hit("dar", 4 + soft, pos + beat * .77, .31*power, .52, 1.06)
    s.hit("frame", 4+soft, pos + beat*1.5, .47*power, -.28)
    s.hit("dar", 8+soft, pos+beat*2, .49*power, .31, .94)
    s.hit("frame", soft, pos + beat*2.49, .55*power, -.15, .9)
    if soft:
        s.hit("dar", 12, pos + beat*3.25, .35*power, .39)
        s.hit("dar", 4, pos + beat*3.52, .31*power, .52)
    for i in range(8):
        gain = (.105 if i % 2 == 0 else .148) * power
        s.hit("shake", (i%2)*2+soft, pos+i*.5*beat, gain, -.56, .8)


RIPPLE = ((0, 1, .93), (.51, 3, .67), (1, 4, .6), (1.56, 5, .83), (2.46, 6, .48), (3, 4, .52))
ANSWER = ((0, 2, .74), (.79, 4, .57), (1.5, 5, .76), (2.25, 4, .48), (3.24, 3, .56), (3.53, 4, .46))
OPEN = ((0, 0, 1), (.021, 1, .85), (.068, 2, .76), (.125, 4, .63),
        (1.5, 5, .73), (2.75, 4, .51), (3.01, 3, .55))


def court():
    """Court of the Sun. Title music, 24 bars, never cuts off a ringing string."""
    beat = 60 / 74
    s = Score(24*4*beat, 301)
    harmony = "Dseg" "DgCD" "gcbc" "ggae" "Dggc" "eDsD"
    s.hit("metal", 0, .075, .212, .41, .702)
    for bar, name in enumerate(harmony):
        pos = bar*beat*4
        chord(s, pos, beat, name, .65 if bar < 4 or bar >= 22 else .93, bar in range(6, 19))
        strings(s, pos, beat, name, (OPEN, ANSWER, RIPPLE, ANSWER)[bar % 4], .88)
        if 3 <= bar < 21:
            hands(s, pos, beat, bar, .67 if bar < 16 else .94)
        if 7 <= bar <= 18:
            strings(s, pos+.027, beat, name, ((.25, 4, .39), (1.75, 5, .5), (2.5, 4, .36)), .67, "zither", .42)
        if bar in (4, 8, 16):
            s.hit("boom", 0, pos, .63, .02, .79)
            s.hit("rise", 0, pos-2, .16, .22, 1.)
        if bar in (0, 14, 21):
            s.hit("finger", 0, pos+.57, .088, .28, .86)
    for bar, phrase, part, gain in (
        (0, CALL, "wood", .73), (2, REPLY, "wood", .7),
        (4, CALL, "flute", .66), (6, REPLY, "flute", .62),
        (8, BRIDGE, "wood", .67), (10, LAMENT, "wood", .66),
        (12, RISE, "flute", .58), (14, BRIDGE, "flute", .58),
        (16, CALL, "wood", .77), (18, BRIDGE, "wood", .68),
        (20, RETURN, "wood", .65)):
        melody(s, part, phrase, bar*4*beat, beat, gain)
    for bar, key in ((4, 50), (6, 48), (8, 43), (10, 46), (16, 50), (18, 43), (20, 51), (21, 50)):
        s.note("horn", key, bar*4*beat+.05, 3.5*beat, .25, .19, shade=1, attack=.53)
    s.write(OUT / "court.ogg", -18.5, .53, 3.75)

# All five arrangements share this 96-second clock and harmonic form. Unity
# can bring in a second arrangement at any sample without a change of key.
FORM = "Dsge" "DgsD" "gcbc" "ggeD" "dcbg" "seCD" "Dgeg" "CgsD"
BEAT = .75


def explore(variant):
    s = Score(96, 407 + variant)
    for bar, name in enumerate(FORM):
        pos = bar * 3.
        root, fifth, mid, colour, high, top, sky = HARMONY[name]
        if variant == 0:
            # In the shadow of the east wall. Long intervals of stillness.
            s.note("bass", root, pos, 3.26, .62, .13, attack=.64)
            s.note("viola", mid, pos+.18, 2.98, .45, -.34, attack=.62)
            if bar % 4 in (0, 1, 3):
                s.note("cello", high, pos+.46, 2.54, .21, .27, attack=.76)
            if bar % 4 in (0, 2):
                strings(s, pos+.14, BEAT, name, OPEN if bar % 8 == 0 else RIPPLE, .42)
            if bar % 4 == 1:
                strings(s, pos+.29, BEAT, name, ((0,4,.61), (1.6,5,.42), (2.4,3,.51)), .41, "zither", .37)
            if bar in (4, 8, 22, 28):
                s.hit("metal", 0, pos, .14, .24, .704)
        if variant == 1:
            # Water in the cistern. A bright, more rhythmical answer.
            s.note("cello", root+12, pos+.16, 3, .45, .26, attack=.46)
            s.note("bass", fifth-12 if fifth >= 43 else root, pos, 3.15, .44, .08, attack=.42)
            strings(s, pos, BEAT, name, ANSWER if bar%3 else RIPPLE, .42)
            if bar % 8 < 5:
                s.note("violin", top+12, pos+.36, 2.75, .135, -.32, attack=.68)
            if bar % 4 == 3:
                strings(s, pos+.1, BEAT, name, ((.5,5,1), (1,4,.71), (2.25,3,.8), (2.75,5,.65)),
                        .25, "zither", .47)
            if 6 <= bar < 15 or 18 <= bar < 24:
                s.hit("frame", bar%2, pos, .35, -.19, .94)
                s.hit("dar", 13+bar%2, pos+1.5, .19, .46, .91)
        if variant == 2:
            # A column of blue light. More air and harmonics than rhythm.
            s.note("bass", root, pos, 3.1, .4, -.09, attack=.68)
            s.note("cello", fifth, pos+.14, 3.15, .36, .33, attack=.48)
            if bar % 4 != 1:
                s.note("violin", high+12, pos+.41, 2.86, .16, -.22, attack=1.)
                s.note("viola", colour, pos+.57, 2.62, .26, -.28, attack=.6)
            if bar % 3 == 1:
                s.note("horn", mid, pos, 3.09, .23, .42, shade=1, attack=.71)
            if bar % 4 == 3:
                s.hit("frame", 0, pos+2.6, .26, -.21, .72)
                s.hit("frame", 1, pos+2.89, .16, .14, .75)
            if bar % 4 == 0:
                s.hit("cym", 0, pos+.04, .067, -.42, .65)
            if bar % 2 == 0:
                strings(s, pos+.15, BEAT, name, ((0,1,1), (.17,2,.68), (.37,4,.54), (2.5,5,.81)),
                        .38, "harp", -.31)
    lines = (
        ((0, "wood", CALL), (6, "wood", REPLY), (12, "flute", BRIDGE), (16, "wood", LAMENT),
         (24, "wood", CALL), (28, "wood", RETURN)),
        ((2, "flute", BRIDGE), (8, "wood", RISE), (10, "flute", LAMENT), (18, "wood", LAMENT),
         (22, "flute", REPLY), (28, "flute", BRIDGE)),
        ((4, "wood", CALL), (9, "tenor", BRIDGE), (16, "flute", LAMENT),
         (20, "wood", RETURN), (26, "wood", RISE), (30, "wood", REPLY))
    )
    for bar, part, phrase in lines[variant]:
        melody(s, part, phrase, 3*bar, BEAT, .35 if part == "wood" else .25, pan=.09)
    s.write(OUT / ("shadow.ogg", "cistern.ogg", "starlight.ogg")[variant], -20., .71, 4.7, 12500)


def pursuit(boss):
    s = Score(96, 552 + boss)
    for bar, name in enumerate(FORM):
        pos, rr = 3.*bar, bar%2
        keys = HARMONY[name]
        # Alternate open and damped heads and the players' two hands.
        s.hit("frame", 2+rr, pos, .78, -.24, .86)
        if 14 <= bar <= 17:
            # Pull back to an unanswered heartbeat before the return.
            s.hit("frame", 5-rr, pos+.24, .43, .17, .92)
            s.hit("skin", rr, pos+2.25, .24, -.39)
        elif 4 <= bar <= 7 or 20 <= bar <= 23:
            for hit, strength in ((.5,.48), (.76,.32), (1.75,.52), (2.5,.69), (3.5,.51)):
                s.hit("dar", 6 + rr if hit < 2 else 13-rr, pos+hit*BEAT, strength, .38)
            s.hit("frame", 3-rr, pos+BEAT*2, .68, -.21, .86)
            s.hit("shake", rr, pos+.99*BEAT, .22, -.57, .84)
        else:
            s.hit("dar", 2+rr, pos, .44, .34)
            s.hit("frame", 5-rr, pos+BEAT*.75, .47, -.14, 1.08)
            s.hit("dar", 16+rr, pos+BEAT*1.25, .43, .45)
            s.hit("frame", 2+rr, pos+BEAT*1.5, .67, -.25, .88)
            s.hit("frame", 6+rr, pos+BEAT*2., .73, .18, .91)
            s.hit("dar", 5-rr, pos+BEAT*2.75, .53, .47)
            s.hit("dar", 12+rr, pos+BEAT*3., .34, .33)
            if bar%4 != 1:
                s.hit("frame", rr, pos+BEAT*3.5, .53, -.24, .91)
            if rr:
                for k in range(3):
                    s.hit("dar", 4 + 5*k, pos+BEAT*(3.25+k*.25), .34, .31)
        s.note("bass", keys[0], pos+.025, 2.88, .48, .04, attack=.13)
        if not boss:
            if 14 <= bar <= 17:
                s.note("viola", keys[4], pos+.28, 2.65, .3, -.31)
                continue
            s.note("viola", keys[3], pos+.19, 2.68, .21, -.3)
            for tick, pitch in ((0, 0), (.75, 2), (1.5, 1), (2.75, 2), (3.5, 1)):
                s.note("spic", keys[pitch], pos + tick*BEAT-.024, .53, .38, .22)
            if bar % 2 == 0:
                s.hit("boom", 0, pos, .55, .05, .81)
            if bar%8 == 3:
                s.hit("cym", 0, pos+1.5, .21, -.4, .81)
            if bar%4 < 2:
                s.note("violin", keys[4]+12, pos+.36, 2.69, .15, -.27, attack=.65)
            continue
        s.hit("boom", 1, pos, .94, .02, .91)
        if bar % 4 == 3:
            s.hit("boom", 0, pos+2.23, .7, .11, .87)
            s.hit("rise", 0, pos+1.17, .24, -.32, 1.07)
        for k, d in enumerate((0, 1, 2, 1, 0, 2, 1, 3)):
            s.note("spic", keys[d], pos+BEAT*k*.5-.026, .48,
                   .61 if k in (0, 3, 5) else .44, .23)
        s.note("horn", keys[2], pos, 1.83 if rr else 2.55, .42, .23,
               attack=.19, shade=2 if bar % 8 < 4 else 1)
        s.note("viola", keys[4], pos+.12, 2.89, .3, -.36, attack=.51)
        if bar % 4 in (1, 2):
            s.note("violin", keys[5]+12, pos+.23, 2.78, .23, -.47, attack=.59)
    if boss:
        for bar, phrase in ((0, CALL), (4, RETURN), (8, RISE), (12, BRIDGE), (16, LAMENT),
                            (20, RETURN), (24, CALL), (28, BRIDGE), (30, REPLY)):
            melody(s, "violin", phrase, bar*3., BEAT, .37, pan=-.26)
            melody(s, "horn", phrase, bar*3., BEAT, .24, -12, pan=.38)
    s.write(OUT / ("guardian.ogg" if boss else "pursuit.ogg"), -18.5, .44, 2.65)

def anthem(s, pos, beat, chords, strength):
    for i, name in enumerate(chords):
        start = pos + i*4*beat
        chord(s, start, beat, name, strength, True)
        strings(s, start, beat, name, OPEN if i%2 == 0 else ANSWER, .82*strength)
        s.note("horn", HARMONY[name][2], start, 3.89*beat, .36*strength, .23,
               shade=2, attack=.3)
        s.hit("boom", 1, start, .86*strength, .05, .86)
        hands(s, start, beat, i, .56*strength)
    for part, gain, shift, pan in (("violin", .64, 0, -.27), ("horn", .46, -12, .21),
                                   ("flute", .32, 12, -.19)):
        melody(s, part, CALL, pos, beat, gain*strength, shift, pan)
        melody(s, part, REPLY, pos+beat*8, beat, gain*strength, shift, pan)


def film(ending=False):
    """Hit the camera cuts at 18, 28, 42 and 54 s or 10, 24, 36 and 51 s."""
    s = Score(61 if ending else 63, 506 + ending, False)
    def scene(start, length, harmony, level, pulse=False, rising=False):
        beat = length / len(harmony) * .25
        for bar, name in enumerate(harmony):
            at = start + beat*4*bar
            chord(s, at, beat, name, level, rising)
            strings(s, at+.07, beat, name, (OPEN, RIPPLE, ANSWER)[bar%3], level*.68)
            if pulse:
                hands(s, at, beat, bar, level*.69)
        return beat

    if not ending:
        # A low desert horizon. A soloist calls from the left before the
        # full ensemble moves into view over the dunes.
        s.hit("boom", 0, .05, .6, .04, .73)
        s.hit("metal", 0, .77, .24, .22, .712)
        u = scene(0, 9, "Dseg", .62)
        melody(s, "wood", CALL, 1.13, u*1.41, .67, pan=-.2)
        melody(s, "wood", REPLY, 8.12, .85, .57, pan=-.2)
        scene(9, 9, "DgeD", .88, False, True)
        melody(s, "horn", REPLY, 12.37, u, .42, -12, .23)
        s.hit("rise", 0, 16.25, .3, -.18, 1.1)
        # The camp and first glimpse of the threshold.
        u = scene(18, 10, "gceD", .74, True)
        melody(s, "flute", BRIDGE, 18.09, u, .5)
        melody(s, "wood", REPLY, 23.06, u, .53)
        s.hit("frame", 2, 18.04, .8, .08, .82)
        s.hit("rise", 1, 24.17, .42, .21, 1.02)
        # Descent. Sharply bowed cellos grow out of a sustained bass.
        s.hit("boom", 1, 28., 1.38, .07, .74)
        s.hit("cym", 0, 28., .42, -.29, .65)
        u = scene(28, 14, "dcbgeD", .91, True)
        for bar, name in enumerate("dcbgeD"):
            at = 28+bar*u*4
            for i in range(8):
                s.note("spic", HARMONY[name][(0,1,2,0,3,2,1,2)[i]], at+u*i*.5, .49,
                       .22+.032*bar, .25)
            s.hit("boom", 0, at, .55, -.05, .85)
        melody(s, "violin", LAMENT, 32.6667, u, .56, 0, -.4)
        melody(s, "oboe", REPLY, 37.3333, u, .36, 0, .2)
        s.hit("rise", 0, 40.0, .34, .22)
        # Gold and faience. Bowed strings give way to a rolled chord.
        u = scene(42, 12, "esgD", .83, False, True)
        s.hit("finger", 0, 42.18, .19, .14, .84)
        s.hit("metal", 0, 42.11, .28, .45, .708)
        for k, note in enumerate((39, 46, 51, 55, 58, 63, 67, 70, 75, 79)):
            s.note("harp", note, 42.05 + k*.094, 3.87, .88 - k*.036, -.43+k*.09)
        melody(s, "flute", BRIDGE, 43, .61, .5)
        melody(s, "violin", RISE, 48, u, .46)
        s.hit("rise", 1, 50.21, .42, -.23, 1.04)
    else:
        u = scene(0, 10, "DsCD", .71, False, True)
        melody(s, "wood", CALL, .5, u, .61)
        melody(s, "flute", REPLY, 5, u, .49)
        u = scene(10, 14, "gbgC", .81, True)
        melody(s, "violin", BRIDGE, 10.5, u, .56)
        melody(s, "wood", LAMENT, 17, u, .61)
        u = scene(24, 12, "dgsD", .64)
        melody(s, "flute", LAMENT, 24.2, u, .45)
        melody(s, "wood", RETURN, 30, u, .57)
        s.hit("rise", 0, 34.1, .32, .22)
        anthem(s, 36, .75, "DggD", .98)
        scene(48, 3, "s", .71)
    title = 51 if ending else 54
    s.hit("cym", 0, title, .3, .25, .87)
    anthem(s, title, .52, "DgsD", 1.18 if not ending else .9)
    s.hit("metal", 0, title+6.28, .3, -.35, .71)
    s.hit("boom", 1, title+6.28, .92, .02, .94)
    s.write(OUT / ("return.ogg" if ending else "threshold.ogg"), -17, .56, 3.9, fade=1.36)


if __name__ == "__main__":
    cues = {
        "court": court,
        "shadow": lambda: explore(0),
        "cistern": lambda: explore(1),
        "starlight": lambda: explore(2),
        "pursuit": lambda: pursuit(False),
        "guardian": lambda: pursuit(True),
        "threshold": film,
        "return": lambda: film(True),
    }
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("cue", nargs="*", help="Render only named cues. Default is the entire score.")
    names = parser.parse_args().cue or list(cues)
    if set(names) - cues.keys():
        parser.error("Available cues: " + ", ".join(cues))
    fetch.check()
    for name in names:
        cues[name]()
