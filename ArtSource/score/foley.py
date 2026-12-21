"""Original surface, interface and environmental Foley for Pyramid 3D."""
import numpy as np
from scipy import signal
import subprocess
from sampler import Score, HZ, ramp, filter_wave, transpose
from fetch import ROOT, check

OUT = ROOT.parents[1] / "Builds" / "Score" / "Effects"


def noise(s, seconds, low, high, rise=.001, fall=.02):
    x = s.rng.standard_normal(round(HZ * seconds)).astype("f")
    x = filter_wave(filter_wave(x, low, "highpass"), high)
    x *= .11/np.std(x)
    return ramp(x, rise, fall)


def modal(s, at, hz, tail, gain, pan=0, stone=True):
    # Ringing modes of a small stone tile or a struck bronze lip.
    t = np.arange(round(HZ*tail))/HZ
    modes = ((1, 1), (1.39, .63), (2.1, .41), (3.234, .26), (5.6, .2)) if stone else (
        (1, .92), (1.0013, .63), (2.412, .5), (3.23, .28), (4.21, .17))
    x = np.zeros_like(t)
    for i, (partial, power) in enumerate(modes):
        freq = hz * partial
        x += np.sin(2*np.pi*freq*t) * power * np.exp(-t * (5+.76*i)/tail)
    s.put(at, ramp(x, .0007, .008), gain*.23, pan)


def dust(s, at, seconds, gain, speed=1.0):
    n = int(seconds * 156)
    x = np.zeros(round(HZ*seconds))
    for _ in range(n):
        size = int(s.rng.uniform(.002, .019)*HZ)
        i = s.rng.integers(0, len(x)-size)
        x[i:i+size] += s.rng.uniform(.18, .84) * s.rng.normal(size=size) * np.hanning(size)
    x = filter_wave(filter_wave(x, 145, "highpass"), 3800*speed)
    x = ramp(x, seconds*.17, seconds*.55)
    s.put(at, x, gain*.3)


def interface():
    for select in (False, True):
        s = Score(.62 if select else .27, 17 + select, False)
        modal(s, .005, 438 if select else 716, .079, .77)
        dust(s, .01, .095 if select else .06, .38)
        s.put(.002, noise(s, .02, 310, 3250, fall=.016), .64)
        if select:
            s.put(.071, noise(s, .13, 85, 692, fall=.13), .45)
            modal(s, .074, 227, .12, .52)
            modal(s, .093, 587, .54, .15, -.11, False)
        else:
            modal(s, .011, 906, .14, .19, .11, False)
        s.write(OUT / ("seal.ogg" if select else "inlay.ogg"), -25, .25, .19, fade=.014)

    for key, notes, ring in (("find", (62, 69, 74), True), ("turn", (50, 57, 62), False),
                             ("exchange", (74, 78), True)):
        s = Score(2.44 if key != "exchange" else 1.4, len(key)+22, False)
        for n, note in enumerate(notes):
            onset = .023 + n * (.123 if key != "exchange" else .07)
            s.note("harp", note, onset, 2.1, (1, .87, .72)[n], -.12+n*.1)
        if ring:
            s.hit("metal", 0, .19, .19, .12, .71 if key == "exchange" else .534)
            modal(s, .04, 1174, .42, .25, .03, False)
        else:
            s.hit("frame", 1, .082, .53, .02, .92)
            dust(s, .006, .33, .57, .44)
            modal(s, .09, 146.83, 1.23, .62, .05, False)
        s.write(OUT / (key + ".ogg"), -20., .58, 1.65, fade=.42)
    s = Score(.75, 556, False)
    dust(s, .0, .26, .85, .52)
    s.put(.023, noise(s, .22, 175, 2280, .077, .11), .54)
    s.put(.076, noise(s, .21, 715, 5090, .085, .124), .21)
    s.put(.215, noise(s, .112, 109, 848, .019, .11), .47)
    modal(s, .221, 129, .22, .26)
    s.write(OUT/"folio.ogg", -24., .27, .59, fade=.094)


def steps():
    contacts = []
    for index in range(3):
        path = ROOT.parents[1] / "Assets" / "Resources" / "Sounds" / f"footstep{index}.ogg"
        audio = subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", str(path),
                                "-ar", str(HZ), "-ac", "1", "-f", "f32le", "-"],
                               capture_output=True, check=True)
        contacts.append(np.frombuffer(audio.stdout, dtype="<f4"))
    for surface in ("sand", "slab"):
        hard = surface == "slab"
        for i in range(4):
            s = Score(.69, 914 + i + 10 * hard, False)
            contact = contacts[i % 3]
            if i == 3:
                contact = transpose(contact[:, None], .911, .6)[:, 0]
            s.put(.005, filter_wave(contact, 6150 if hard else 2550), .71)
            onset = s.rng.uniform(.078, .108)
            for offset, gain in ((.014, .13), (onset, .08)):
                s.put(offset, noise(s, .135, 66, 230, .004, .119), gain)
                s.put(offset, noise(s, .067, 215, 1260, .003, .058), gain*.38)
                if hard:
                    modal(s, offset, s.rng.uniform(143, 165), .085, .26*gain)
                    modal(s, offset+.002, s.rng.uniform(270, 328), .044, .15*gain)
                    s.put(offset, noise(s, .024, 436, 3290, .002, .02), .39*gain)
            dust(s, .03, .225, .035 if hard else .083, .58 if hard else .64)
            if not hard:
                s.put(.015, noise(s, .275, 312, 2930, .073, .19), .057)
            s.write(OUT/f"{surface}{i}.ogg", -24.5, .31 if hard else .09, .63, fade=.064)


def surroundings():
    for name, seconds, seed in (("dune", 29, 576), ("vault", 33, 442),
                                ("reservoir", 24, 987), ("hearth", 13, 712)):
        s = Score(seconds, seed)
        t = np.arange(len(s.x)) / HZ
        for pan in (-.83, .83):
            for i, (lo, hi, level) in enumerate(((47, 189, .44), (261, 520, .091), (923, 4800, .037))):
                cycles = (2, 3, 5)[i]
                envelope = .67 + .28*np.sin(t*2*np.pi*cycles/seconds + pan) + .1*np.cos(t*2*np.pi*9/seconds)
                strength = .37 if name == "hearth" else .69 if name == "reservoir" else 1
                s.put(0, noise(s, seconds, lo, hi, .018, .023)*envelope, level*strength, pan)
        if name == "dune":
            for offset, low, high, pan in ((.62, 306, 780, .61), (8., 617, 1021, -.83),
                                            (16.5, 216, 1526, -.15), (24., 313, 876, .42)):
                s.put(offset, noise(s, 8.59, low, high, 3.15, 5.44), .18, pan)
                s.put(offset+1.5, noise(s, 4.1, 4265, 7900, 1.74, 2.36), .053, -pan)
        if name in ("vault", "reservoir"):
            for _ in range(8 if name == "vault" else 49):
                at, pan = s.rng.uniform(0, seconds), s.rng.uniform(-.87, .87)
                if name == "vault":
                    dust(s, at, .159, .08, .72)
                    modal(s, at, s.rng.uniform(212, 420), .27, .14, pan)
                else:
                    u = np.arange(6061)/HZ
                    start = s.rng.uniform(422, 895)
                    sound = np.sin(2*np.pi*(start*u+3200*u*u))*np.exp(-47*u)
                    s.put(at, ramp(sound, .001, .01), s.rng.uniform(.13, .45), pan)
            if name == "reservoir":
                for pan in (-.71, .71):
                    s.put(0, noise(s, seconds, 396, 1900, .07, .072), .12, pan)
        if name == "hearth":
            s.put(.113, noise(s, seconds, 855, 3120, .15, .16), .064)
            for _ in range(273):
                t0 = s.rng.uniform(0, seconds)
                power = s.rng.uniform(.035, .52) ** 1.42
                pan = s.rng.uniform(-.55, .55)
                span = s.rng.uniform(.003, .05)
                s.put(t0, noise(s, span, 540, 5070, .0007, span), power, pan)
                if power > .22:
                    modal(s, t0, s.rng.uniform(310, 1370), .026, .61*power, pan)
        s.write(OUT/(name+".ogg"), -23, .63 if name in ("reservoir", "vault") else .21, 2.64)



def recording(name, speed=1., max_seconds=6.):
    path = ROOT.parents[1] / "Assets" / "Resources" / "Sounds" / (name+".ogg")
    data = subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", str(path),
                           "-ar", str(HZ), "-ac", "1", "-f", "f32le", "-"],
                          capture_output=True, check=True)
    x = np.frombuffer(data.stdout, dtype="<f4")
    y = transpose(x[:, None], speed, max_seconds)[:, 0]
    return ramp(y * (.23 / np.max(abs(y))), .003, .025)


def stones():
    for key, seconds in (("gates", 2.55), ("counterweight", 1.9)):
        full = key == "gates"
        s = Score(seconds + 1.45, 813+full, False)
        # The lock falls first. The rough lower edge of the stone then
        # alternately sticks and releases until it reaches its stop.
        for pan in (-.54, .54) if full else (0,):
            lag = .105 if pan > 0 else 0
            s.put(lag, recording("dial_click", .67), .64, pan)
            s.put(.09+lag, recording("floor_crack", .86, .7), .44, pan)
            s.put(.19+lag, recording("boulder_roll", .81, seconds), .93, pan)
            tone = s.rng.uniform(74, 104)
            for n in range(int(seconds*18)):
                where = .173 + lag + n/18 + s.rng.uniform(-.017, .017)
                strength = s.rng.uniform(.24, .59) * (.47 + .53*np.sin(n/4)**2)
                s.put(where, noise(s, .136, tone, tone*1.7, .02, .109), strength, pan)
                s.put(where, noise(s, .074, 300, 1520, .005, .053), strength*.24, pan)
                if n % 7 == 0:
                    dust(s, where, .37, .09, .56)
                    modal(s, where, tone*1.34, .24, .145, pan)
            stop = seconds+lag+.17
            modal(s, stop, tone*.73, .61, .47, pan)
            s.put(stop, noise(s, .37, 42, 133, .007, .31), .94, pan)
            s.put(stop, recording("pressure_plate", .74, .48), .65, pan)
        if full:
            s.hit("boom", 0, .106, .48, 0, .72)
            s.hit("boom", 1, seconds+.206, .54, 0, .84)
            s.hit("metal", 1, seconds+.364, .21, .12, .61)
        s.write(OUT/(key+".ogg"), -20.5, .56, 3.2, 8300, .42)


def breaths():
    # Add a low, dry inhalation to existing recorded creature calls.
    for i, key in enumerate(("awaken", "breath1", "breath2", "breath3", "lastbreath")):
        wake, fall = i == 0, i == 4
        s = Score(3.25 if wake else 2.7, 475+i, False)
        line = ("mummy_groan3", "mummy_groan1", "mummy_groan2", "mummy_groan3", "mummy_death")[i]
        pitch = (.63, .53, .56, .69, .72)[i]
        voice = recording(line, pitch, 2.29 if wake else 1.79)
        rasp = filter_wave(voice, 1500)
        envelope = np.abs(signal.hilbert(rasp))
        envelope = filter_wave(envelope, 16)
        s.put(.19, ramp(rasp, .2, .39), .49 if wake else .22)
        h = s.rng.standard_normal(len(voice)).astype("f")
        exhale = (filter_wave(h, 680) + .21 * filter_wave(h, 3600)) * envelope
        s.put(.20, ramp(exhale, .145, .32), .62)
        s.put(.01, recording("cloth", .71), .14 if wake else .064)
        s.put(.02, noise(s, .53 if wake else .32, 183, 860, .113, .2), .102 if wake else .044)
        if wake:
            growl = recording("mummy_wake", .49, 2.29)
            s.put(.255, ramp(filter_wave(growl, 1120), .44, .53), .47)
            dust(s, .013, .43, .102, .6)
        if fall:
            s.put(.6, recording("cloth", .56), .62)
            s.put(.67, noise(s, .21, 55, 190, .002, .16), .67)
        s.write(OUT/(key+".ogg"), -22 if wake else -23.5, .48, 2.14, 5900, .33)



def equipment():
    s = Score(1.2, 1051, False)
    s.put(.002, recording("cloth", .86), .48)
    s.put(.078, recording("dial_click", 1.14), .21)
    modal(s, .085, 1180, .24, .12, 0, False)
    modal(s, .131, 897, .51, .047, .1, False)
    s.write(OUT/"satchel.ogg", -22.5, .25, .78, 10800)

    s = Score(1.4, 1058, False)
    modal(s, .01, 526, .39, .19, .07, False)
    s.put(.008, recording("dial_click", .92), .31)
    s.put(.027, noise(s, .49, 107, 430, .105, .34), .2)
    s.put(.045, noise(s, .54, 332, 1930, .056, .295), .13)
    for _ in range(24):
        t = s.rng.uniform(.02, .47)
        s.put(t, noise(s, .016, 700, 6300, .0003, .014), .21*(.49-t))
    s.write(OUT/"wick.ogg", -22, .33, .94, 8600)

    s = Score(1.04, 1018, False)
    s.put(.017, recording("mummy_strike", .81), .58)
    s.put(.003, recording("cloth", .92), .63)
    s.put(.024, noise(s, .174, 57, 175, .003, .166), .72)
    s.put(.067, noise(s, .291, 252, 789, .04, .245), .18)
    s.write(OUT/"impact.ogg", -21.8, .34, 1.16, 7900, .038)

    for key, notes in (("offering", (57, 62, 69, 74, 78)), ("renew", (69, 74, 76, 78)),
                       ("resolve", (62, 69)), ("charm", (81, 86))):
        brief = len(notes) == 2
        s = Score(1.48 if brief else 4.15, 743+len(notes), False)
        for i, note in enumerate(notes):
            s.note("zither" if brief else "harp", note, .01 + i*(.06 if brief else .134),
                   1.1 if brief else 2.1, .64 - .08*i, -.19+.07*i)
        if not brief:
            s.note("viola", 62, .08, 2.4, .17, .15)
            s.note("cello", 45, .14, 2.4, .18, -.1)
            s.hit("metal", 0, .099, .14, -.087, .68)
        elif key == "resolve":
            s.hit("frame", 0, .005, .35, 0, .94)
        else:
            modal(s, .012, 1320, .63, .074, 0, False)
        if not brief:
            ramp(s.x, .011, 2.73)
        s.write(OUT/(key+".ogg"), -22.5 if brief else -20.5, .47, 2.15, 12100, .27)


def anubis():
    """A short sand vortex closing over a bronze resonance at peak opacity."""
    for returning in (False, True):
        duration, peak = (3.218, 2.288) if returning else (3.806, 1.1)
        s = Score(duration, 35022 if returning else 35021, False)
        t = np.arange(len(s.x))/HZ
        # Wide low draught, then progressively finer bands passing across
        # the listener. Let the tail settle before the last wisps vanish.
        for i, (lo, hi, gain) in enumerate(((44,126,.86),(108,304,.57),
                                            (285,745,.32),(662,1800,.16),(1320,3540,.049))):
            centre = peak + (.20-.09*i)*(1 if returning else -1)
            q = (t-centre) / np.where(t < centre, centre, duration-centre)
            arc = np.exp(-(q*(1.46+.18*i))**2)
            for side in (-1,1):
                draught = noise(s, duration, lo, hi, .26, .34)
                wave = .75+.25*side*np.sin(5.6*t+.5*t*t+.71*i)
                s.put(0, draught*arc*wave, gain*.78, side*.69)
        # A falling pulse under the voice, followed by the rim of a bowl.
        dt = t-peak
        impulse = np.clip(dt+.07,0,None)
        s.put(0, np.cos(2*np.pi*(48*impulse-4.8*np.exp(-impulse*13))) *
              np.exp(-impulse*5)*np.clip(impulse*18,0,1), .24)
        modal(s,peak,146.83 if returning else 110,.88 if returning else 2.4,.21,-.06,False)
        modal(s,peak+.046,293.66 if returning else 220,.74 if returning else 1.5,.064,.12,False)
        s.write(OUT/("anubis_return.ogg" if returning else "anubis_arrive.ogg"),
                -21.5, wet=.29, tail=1.3, cutoff=6200, fade=.28)


if __name__ == "__main__":
    check()
    interface()
    steps()
    surroundings()
    anubis()
    stones()
    breaths()
    equipment()
