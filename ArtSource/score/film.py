"""Build stereo backgrounds for the opening (63 s) and ending (61 s).

Run after foley.py. Both the player and the trailer mux use these stems, so a
change to a camera cut needs to be heard here too. These contain no score.
"""
from functools import lru_cache
import subprocess
import numpy as np
from sampler import HZ, Score, ramp, transpose
from foley import OUT, noise


@lru_cache(maxsize=24)
def read(name):
    path = OUT / (name + ".ogg")
    src = subprocess.run(["ffmpeg", "-nostdin", "-loglevel", "error", "-i", str(path),
                          "-ar", str(HZ), "-ac", "2", "-f", "f32le", "-"],
                         capture_output=True, check=True).stdout
    return np.frombuffer(src, dtype="<f4").reshape((-1, 2))


def layer(s, name, start, end, gain, fade=1.3, pan=0., offset=0.):
    src = read(name)
    length = int(round((end - start) * HZ))
    indices = (np.arange(length) + int(offset * HZ)) % len(src)
    x = src[indices]
    s.put(start, ramp(x, fade, fade), gain, pan)


def steps(s, at, end, interval, start_pan, end_pan):
    times = np.arange(at, end, interval)
    for i, t in enumerate(times):
        k = i / (len(times)-1)
        y = transpose(read("sand" + str(i % 4)), s.rng.uniform(.91, 1.07), 1.4)
        gain = (.08 + .23*np.sin(np.pi * k)) * s.rng.uniform(.68, 1)
        s.put(t + s.rng.uniform(-.026, .026), y, gain, start_pan*(1-k) + end_pan*k)


def intro():
    s = Score(63, 193603, False)
    layer(s, "dune", .05, 19, .84, 2.1)
    layer(s, "dune", 17, 29, .56, 1., -.32, 7)
    # Through the palms into the camp, easing in as the camera comes down.
    layer(s, "hearth", 19.1, 28.26, .58, 2.1, .44, 1.5)
    s.put(22.02, read("satchel"), .14, -.26)
    layer(s, "dune", 27.5, 42.15, .69, 1.25, .15, 12)
    steps(s, 28.09, 34.8, .56, -.13, .19)
    # The sand cuts out and the chamber answers with the sound of the seal.
    s.put(40.68, read("counterweight"), .29, -.14)
    layer(s, "vault", 41.72, 55.8, 1.15, 1.2)
    layer(s, "hearth", 42.60, 53.78, .37, 1.8, -.62)
    s.put(44.47, read("exchange"), .18, .34)
    s.put(50.28, read("awaken"), .38, -.34)
    layer(s, "dune", 53.52, 62.85, .81, 1.95, -.06, 5.2)
    s.write(OUT / "arrival_air.ogg", -30.5, wet=.095, tail=1.26, fade=.6)


def end():
    s = Score(61, 193604, False)
    layer(s, "vault", 0, 4.2, 1.06)
    layer(s, "dune", 1.35, 25, .77, 2.5, .17)
    steps(s, 11, 20.8, .64, .26, -.11)
    layer(s, "hearth", 25.4, 36.23, .52, 2.62, .34)
    layer(s, "dune", 24, 36, .59, 1.5)
    steps(s, 25, 34.6, .53, -.2, .45)
    s.put(35.78, read("folio"), .58, .25)
    # Soft radial engine harmonics and wind under the illustrated flight.
    t = np.arange(15 * HZ) / HZ
    phase = 2*np.pi * (42*t - .44*np.cos(2.13*t) - .08*np.cos(7*t))
    wave = sum(np.sin(phase * i) * (.53 ** (i - 1)) for i in (1,2,3,5,8))
    motor = wave*.029 + noise(s, 15, 82, 511, .4, 1.1)*.21
    s.put(36, ramp(motor, 2, 2), .69, .1)
    layer(s, "dune", 36.1, 51.4, .54, 1.7, -.15, 2)
    layer(s, "dune", 50.35, 60.75, .85, 2.2, 0, 16.5)
    s.write(OUT / "departure_air.ogg", -31, wet=.09, tail=1.06, fade=.67)


if __name__ == "__main__":
    intro()
    end()
