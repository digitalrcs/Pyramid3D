# build_sounds_v4.py
# Version 2.17: a sound of its own for every weapon, and the new feedback sounds.
# Like build_sounds_v3.py, everything is synthesised from noise, sine waves and simple
# filters (nothing is downloaded), written as 16-bit mono 44.1 kHz WAV files in
# Assets/Resources/Sounds. It reuses the building blocks of build_sounds_v3.py and writes
# ONLY the files listed at the bottom. Run from the Game3D folder:
#
#   python ArtSource/build_sounds_v4.py
#
#   shotgun_blast   a deep double-barrel boom with a long tail and the breech clacking shut
#   rifle_shot      a sharp, high crack that rolls away down the halls, then the bolt cycling
#   fist_swing      a quick, light whoosh
#   mace_swing      a slow, heavy whoosh
#   mace_hit        a blunt thud with a crunch of bone
#   axe_hit         a chop: a hard bite into the target and a short ring of bronze
#   spear_hit       a quick stab
#   dynamite_fuse   the fuse sizzling as the stick is thrown
#   dynamite_boom   the blast itself, deep and long
#   scarab_bomb     a clay pot bursting and the smoke hissing out
#   hit_tick        the tick of a hit landing (with the hit marker)
#   kill_confirm    a bright two-note ping for a kill
#   combo_up        a rising harp run for combos and multi-kills
#   heartbeat       a low "lub-dub" when health is low

import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_sounds_v3 as v3  # noqa: E402
from build_sounds_v3 import (time, noise, lowpass, bandpass, samples, place, phase_of, drive,  # noqa: E402
                             reverb, finish, pluck, note, highpass)


def shotgun_blast():
    d = 1.7
    t = time(d)
    crack = noise(d) * np.exp(-t * 300) * 1.2
    body = np.sin(phase_of(42 + 110 * np.exp(-t * 22))) * np.exp(-t * 9) * 1.8
    blast = lowpass(noise(d), 900) * np.exp(-t * 12) * 2.4
    roar = bandpass(noise(d), 450, 0.8) * np.exp(-t * 15) * 1.2
    dry = drive(crack + body + blast + roar, 3.2)
    early = ((0.024, 0.55), (0.041, 0.4), (0.063, 0.32), (0.094, 0.22), (0.13, 0.15))
    out = reverb(dry, 1.4, 2200, 0.5, early)
    out = v3.fit(out, d)
    # The breech closing: two metallic clacks.
    for at, centre in ((1.15, 2600), (1.22, 1700)):
        burst = noise(0.03) * np.exp(-time(0.03) * 400)
        place(out, bandpass(burst, centre, 3.0) * 0.5, at)
    finish("shotgun_blast", out, d, fade_in=0.0005, fade_out=0.12)


def rifle_shot():
    d = 2.1
    t = time(d)
    snap = highpass(noise(d), 3000) * np.exp(-t * 700) * 2.0
    crack = bandpass(noise(d), 3800, 1.0) * np.exp(-t * 90) * 1.6
    body = np.sin(phase_of(70 + 140 * np.exp(-t * 45))) * np.exp(-t * 20) * 1.0
    dry = drive(snap + crack + body, 3.0)
    # A long, rolling echo: distinct slaps off far walls.
    early = ((0.05, 0.5), (0.11, 0.42), (0.19, 0.35), (0.29, 0.25), (0.42, 0.18), (0.6, 0.12))
    out = reverb(dry, 1.9, 2600, 0.6, early)
    out = v3.fit(out, d)
    for at, centre, gain in ((1.35, 2100, 0.45), (1.45, 1500, 0.5), (1.6, 2400, 0.4)):   # The bolt: up, back, forward.
        burst = noise(0.035) * np.exp(-time(0.035) * 300)
        place(out, bandpass(burst, centre, 3.5) * gain, at)
    finish("rifle_shot", out, d, fade_in=0.0005, fade_out=0.15)


def whoosh(name, d, low, high, darkness, gain=1.0):
    t = time(d)
    centre = low + (high - low) * np.sin(np.pi * np.clip(t / d, 0, 1))
    shape = np.sin(np.pi * np.clip(t / d, 0, 1)) ** 2
    out = np.zeros_like(t)
    # The band-pass centre sweeps up and back: chop the noise into short pieces.
    piece = samples(0.01)
    src = noise(d)
    for start in range(0, len(t), piece):
        seg = src[start:start + piece + 200]
        filtered = bandpass(seg, float(centre[start]), 1.4)
        out[start:start + piece] += filtered[:min(piece, len(out) - start)]
    out = lowpass(out, darkness) * shape * gain
    finish(name, out, d, fade_in=0.003, fade_out=0.04)


def fist_swing():
    whoosh("fist_swing", 0.22, 700, 1700, 4000)


def mace_swing():
    whoosh("mace_swing", 0.5, 220, 620, 1400, 1.3)


def mace_hit():
    d = 0.5
    t = time(d)
    thud = np.sin(phase_of(45 + 70 * np.exp(-t * 25))) * np.exp(-t * 12) * 1.8
    body = lowpass(noise(d), 500) * np.exp(-t * 20) * 2.5
    out = drive(thud + body, 2.5)
    # The crunch: a few sharp crackles just after the impact.
    for i in range(6):
        at = 0.01 + i * 0.012 + v3.rand.uniform(0, 0.006)
        burst = noise(0.012) * np.exp(-time(0.012) * 500)
        place(out, bandpass(burst, v3.rand.uniform(1500, 3200), 2.0) * 1.4, at)
    finish("mace_hit", out, d, fade_in=0.0005, fade_out=0.06)


def axe_hit():
    d = 0.45
    t = time(d)
    bite = bandpass(noise(d), 1800, 1.2) * np.exp(-t * 120) * 2.0
    thunk = np.sin(phase_of(170 + 60 * np.exp(-t * 40))) * np.exp(-t * 22) * 1.4
    ring = (np.sin(2 * np.pi * 1730 * t) + 0.5 * np.sin(2 * np.pi * 2890 * t)) * np.exp(-t * 14) * 0.25
    out = drive(bite + thunk + ring, 2.0)
    finish("axe_hit", out, d, fade_in=0.0005, fade_out=0.06)


def spear_hit():
    d = 0.32
    t = time(d)
    stab = bandpass(noise(d), 2600, 1.6) * np.exp(-t * 70) * 1.8
    thud = np.sin(phase_of(90 + 60 * np.exp(-t * 40))) * np.exp(-t * 25) * 1.0
    out = drive(stab + thud, 2.0)
    finish("spear_hit", out, d, fade_in=0.0005, fade_out=0.05)


def dynamite_fuse():
    d = 1.0
    t = time(d)
    hiss = highpass(noise(d), 2500) * 0.5
    crackle = np.zeros_like(t)
    for _ in range(40):
        at = v3.rand.uniform(0, d - 0.01)
        burst = noise(0.006) * np.exp(-time(0.006) * 900)
        place(crackle, burst * v3.rand.uniform(0.5, 1.2), at)
    out = (hiss + crackle) * np.clip(t / 0.05, 0, 1)
    finish("dynamite_fuse", out, d, fade_in=0.01, fade_out=0.2)


def dynamite_boom():
    d = 2.6
    t = time(d)
    crack = noise(d) * np.exp(-t * 200) * 1.0
    body = np.sin(phase_of(28 + 70 * np.exp(-t * 8))) * np.exp(-t * 3.5) * 2.0
    blast = lowpass(noise(d), 600) * np.exp(-t * 5) * 2.6
    rumble = lowpass(noise(d), 150) * np.exp(-t * 2.2) * 2.0
    dry = drive(crack + body + blast + rumble, 3.5)
    out = reverb(dry, 1.8, 1500, 0.45, ((0.04, 0.5), (0.09, 0.35), (0.16, 0.25)))
    out = v3.fit(out, d)
    # Grit and stone chips pattering down.
    for _ in range(25):
        at = v3.rand.uniform(0.4, 2.0)
        burst = noise(0.01) * np.exp(-time(0.01) * 600)
        place(out, bandpass(burst, v3.rand.uniform(2000, 5000), 2.0) * v3.rand.uniform(0.05, 0.15), at)
    finish("dynamite_boom", out, d, fade_in=0.0005, fade_out=0.3)


def scarab_bomb():
    d = 1.4
    t = time(d)
    pop = (lowpass(noise(d), 1800) * np.exp(-t * 60) * 2.0 + np.sin(phase_of(80 + 120 * np.exp(-t * 40))) * np.exp(-t * 25))
    out = drive(pop, 2.0)
    for i in range(10):   # Clay shards.
        at = 0.01 + i * 0.015 + v3.rand.uniform(0, 0.01)
        burst = noise(0.015) * np.exp(-time(0.015) * 400)
        place(out, bandpass(burst, v3.rand.uniform(1800, 4200), 3.0) * 0.7, at)
    hiss = bandpass(noise(d), 3500, 0.7) * np.clip((t - 0.05) / 0.1, 0, 1) * np.exp(-np.clip(t - 0.15, 0, None) * 2.2) * 0.7
    out = out + hiss
    finish("scarab_bomb", out, d, fade_in=0.0005, fade_out=0.25)


def hit_tick():
    d = 0.08
    t = time(d)
    out = np.sin(2 * np.pi * 3200 * t) * np.exp(-t * 90) + bandpass(noise(d), 5000, 2.0) * np.exp(-t * 300) * 0.8
    finish("hit_tick", out, d, fade_in=0.0003, fade_out=0.02)


def kill_confirm():
    d = 0.4
    out = np.zeros(samples(d))
    for at, freq in ((0.0, 1318.5), (0.06, 1975.5)):
        tt = time(0.3)
        tone = (np.sin(2 * np.pi * freq * tt) + 0.3 * np.sin(2 * np.pi * freq * 2.01 * tt)) * np.exp(-tt * 14)
        place(out, tone, at)
    tt = time(0.15)
    place(out, np.sin(phase_of(60 + 80 * np.exp(-tt * 40))) * np.exp(-tt * 25) * 0.8, 0.0)
    finish("kill_confirm", out, d, fade_in=0.0005, fade_out=0.06)


def combo_up():
    d = 0.75
    out = np.zeros(samples(d))
    # A rising run on a harp, in a mode that suits the tomb (A, B flat, D, E, A).
    for i, step in enumerate((0, 1, 5, 7, 12)):
        place(out, pluck(note(step), 0.6, 4.0) * (0.7 + 0.08 * i), i * 0.06)
    finish("combo_up", out, d, fade_in=0.001, fade_out=0.08)


def heartbeat():
    d = 0.6
    out = np.zeros(samples(d))
    for at, gain in ((0.0, 1.0), (0.17, 0.7)):
        tt = time(0.2)
        beat = np.sin(phase_of(48 + 30 * np.exp(-tt * 30))) * np.exp(-tt * 22) * gain
        place(out, lowpass(beat + lowpass(noise(0.2), 200) * np.exp(-tt * 40) * 0.6 * gain, 300), at)
    finish("heartbeat", out, d, fade_in=0.001, fade_out=0.08)


SOUNDS = [shotgun_blast, rifle_shot, fist_swing, mace_swing, mace_hit, axe_hit, spear_hit,
          dynamite_fuse, dynamite_boom, scarab_bomb, hit_tick, kill_confirm, combo_up, heartbeat]

if __name__ == "__main__":
    for make in SOUNDS:
        make()
    v3.report()
