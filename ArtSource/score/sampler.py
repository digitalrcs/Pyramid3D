"""Offline stereo sampler and room response for Pyramid 3D. No game dependency."""
from functools import lru_cache
from math import sin, cos, pi, log10
import re
import subprocess
import warnings

import numpy as np
from scipy import signal
from scipy.io import wavfile

from fetch import CACHE


HZ = 44100
STEPS = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}
NOTES = re.compile(r"(?:^|_)([a-gA-G])(#?)(\d)_")
RESONANT = {"bass", "cello", "viola", "violin", "wood", "flute", "tenor", "oboe", "horn"}


def db(amount):
    return 10.0 ** (amount / 20.0)


def tone(file):
    letter, sharp, octave = NOTES.search(file.name).groups()
    # Concert harp uses C4 for middle C. The other instruments use C3.
    return STEPS[letter.upper()] + len(sharp) + 12 * (
        int(octave) + (1 if file.parent.name == "harp" else 2))


@lru_cache(None)
def family(name):
    paths = sorted((CACHE / name).glob("*.wav"))
    if not paths:
        raise FileNotFoundError(f"Missing {name}. Run fetch.py first.")
    return paths


def filter_wave(x, hz, kind="lowpass", rate=HZ):
    sos = signal.butter(2, hz, btype=kind, fs=rate, output="sos")
    return signal.sosfilt(sos, x, axis=0).astype("f")


@lru_cache(maxsize=125)
def sample(file):
    with warnings.catch_warnings():
        warnings.simplefilter("ignore", wavfile.WavFileWarning)
        rate, x = wavfile.read(file)
    x = x.astype("f") / (np.iinfo(x.dtype).max + 1 if x.dtype.kind == "i" else 1)
    if x.ndim == 1:
        x = np.column_stack((x, x))
    x = filter_wave(x, 31 if file.parent.name in {"bass", "boom"} else 56,
                    "highpass", rate)
    lead = np.argmax(np.abs(x).max(axis=1) > np.abs(x).max() * .021)
    x = x[max(0, lead - round(.009 * rate)):]
    if rate != HZ:
        x = signal.resample_poly(x, HZ, rate, axis=0).astype("f")
    # Calibrate against the loudest 80 ms window, preserving natural tails.
    frames = round(HZ * .08)
    active = x[:len(x) // frames * frames].reshape((-1, frames, 2))
    power = np.mean(active**2, axis=(1, 2)).max() if len(active) else np.mean(x**2)
    x *= .115 / max(power**.5, .00001)
    return x


def ramp(x, fade_in, fade_out):
    for target, seconds in ((x, fade_in), (x[::-1], fade_out)):
        size = min(len(x), round(seconds * HZ))
        if size:
            curve = np.sin(np.linspace(0, pi / 2, size, dtype="f")) ** 2
            target[:size] *= curve.reshape((-1,) + (1,) * (target.ndim - 1))
    return x


def transpose(x, ratio, duration):
    length = min(int(len(x) / ratio), round(HZ * duration))
    t = np.arange(length) * ratio
    if ratio > 1.1:
        x = filter_wave(x[:round(length * ratio) + 100], .445 * HZ / ratio)
    i = np.minimum(t.astype(int), len(x) - 2)
    return x[i] + (x[i+1] - x[i]) * (t-i).astype("f")[:, None]


def room(x, seconds, seed, loop):
    # Decorrelated diffuse tails and distinct early returns from stone.
    rng = np.random.default_rng(seed)
    t = np.arange(round(HZ * seconds)) / HZ
    mono = x.mean(axis=1)
    out = np.zeros_like(x)
    for ear, taps in enumerate(((.027, .043, .069, .091), (.025, .048, .066, .096))):
        impulse = (filter_wave(rng.standard_normal(len(t)), 3700) * np.exp(-6.91 * t/seconds) +
                   filter_wave(rng.standard_normal(len(t)), 8500) * np.exp(-17 * t/seconds))
        impulse *= np.minimum(1, np.maximum(0, (t - .036) * 22))
        impulse *= .8 / np.linalg.norm(impulse)
        for delay, level in zip(taps, (.31, -.28, .18, .13)):
            impulse[round(delay * HZ)] = level
        wet = signal.oaconvolve(mono, impulse.astype("f"))
        out[:, ear] = wet[:len(x)]
        if loop:
            out[:len(wet)-len(x), ear] += wet[len(x):]
    return filter_wave(out, 105, "highpass")


class Score:
    def __init__(self, seconds, seed, loop=True):
        self.x = np.zeros((round(HZ * seconds), 2), dtype="f")
        self.rng = np.random.default_rng(seed)
        self.seed = seed
        self.loop = loop
        self.count = 0

    def put(self, when, x, gain=1., pan=0.):
        self.count += 1
        target = round(when * HZ)
        if x.ndim == 1:
            x = np.column_stack((x, x))
        angle = (1 + np.clip(pan, -.96, .96)) * pi / 4
        x = x * np.array([cos(angle), sin(angle)], dtype="f") * (gain * 1.414)
        if self.loop:
            target %= len(self.x)
        else:
            if target < 0:
                x = x[-target:]
                target = 0
            if target >= len(self.x):
                return
        n = min(len(x), len(self.x) - target)
        self.x[target:target+n] += x[:n]
        if self.loop and n < len(x):
            self.x[:len(x)-n] += x[n:]

    def note(self, part, key, when, length, gain=1, pan=0, *, shade=None, take=None,
             attack=None, release=None, tune=0., vibrato=False):
        files = family(part)
        if shade is not None and part == "horn":
            files = [f for f in files if f"_v{shade}_" in f.name]
        nearest = min(abs(tone(f)-key) for f in files)
        candidates = [f for f in files if abs(tone(f)-key) == nearest]
        index = take if take is not None else int(self.rng.integers(len(candidates)))
        path = candidates[index % len(candidates)]
        speed = 2 ** ((key - tone(path) + tune + self.rng.uniform(-.034, .034)) / 12)
        sustained = part in RESONANT
        attack = attack if attack is not None else min(.28, length*.18) if sustained else .001
        release = release if release is not None else min(.49, length*.45)
        x = transpose(sample(path), speed, length + release * .48)
        ramp(x, attack, release)
        if sustained and vibrato:
            t = np.arange(len(x)) / HZ
            x *= (.92 + .065*np.sin(t * 2*pi*.34) + .024*np.sin(t * 2*pi*4.8))[:, None]
        self.put(when + self.rng.uniform(-.013, .013), x, gain * self.rng.uniform(.94, 1.04), pan)

    def hit(self, name, pos, when, gain=1., pan=0., speed=1., length=7.0):
        src = sample(family(name)[pos])
        x = transpose(src, speed * self.rng.uniform(.984, 1.016), length)
        ramp(x, .0006, min(.2, len(x) / HZ * .25))
        self.put(when + self.rng.uniform(-.01, .01), x, gain * self.rng.uniform(.93, 1.04), pan)

    def write(self, out, loudness=-19, wet=.41, tail=2.95, cutoff=15700, fade=.12):
        x = filter_wave(self.x, 30, "highpass")
        if wet:
            x += room(x, tail, self.seed, self.loop) * wet
        x = filter_wave(x, cutoff)
        if not self.loop:
            ramp(x, min(fade/4, .08), fade)
        if not np.isfinite(x).all() or not np.any(x):
            raise ValueError(out)
        x *= .83 / np.quantile(abs(x), .99993)
        x = np.tanh(x)
        out.parent.mkdir(exist_ok=True, parents=True)
        source = out.with_suffix(".mix.wav")
        wavfile.write(source, HZ, x)
        test = subprocess.run(["ffmpeg", "-nostdin", "-hide_banner", "-i", str(source),
                               "-af", "apad=pad_dur=0.45,ebur128=peak=true:framelog=verbose",
                               "-f", "null", "-"], capture_output=True, check=True, text=True)
        summary = test.stderr.split("Summary:")[-1]
        level = float(re.search(r"\bI:\s+([-.\d]+)", summary)[1])
        peak = float(re.search(r"\bPeak:\s+([-.\d]+)", summary)[1])
        gain = db(min(loudness - level, -2.8 - peak))
        if out.suffix == ".wav":
            wavfile.write(out, HZ, np.rint(x * min(gain, .89 / np.max(abs(x))) * 32767).astype("<i2"))
        else:
            subprocess.run(["ffmpeg", "-nostdin", "-y", "-loglevel", "error", "-i", str(source),
                            "-af", f"volume={gain}", "-c:a", "libvorbis", "-q:a", "6", str(out)], check=True)
        source.unlink()
        print(f"{out.name}   {self.count} events, {len(x)/HZ:.2f}s, {level+20*log10(gain):.1f} LUFS pre-encode", flush=True)
