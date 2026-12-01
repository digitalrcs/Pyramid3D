# build_sounds_v3.py
# Synthesises the version 1.7 sound effects (pickups, pistol and combat, new
# enemies) as 16-bit mono 44.1 kHz WAV files in Assets/Resources/Sounds.
# Nothing is downloaded; every sound is made from noise, sine waves and simple
# filters. It reuses the building blocks of build_sounds.py (importing that
# module does not run its own generation, which is guarded by __main__) and
# writes ONLY the files listed at the bottom of this script. Run from Game3D:
#
#   python ArtSource/build_sounds_v3.py

import os
import sys
import wave

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_sounds import RATE, OUT, time, noise, lowpass, bandpass, envelope  # noqa: E402

PEAK = 10 ** (-1 / 20)  # -1 dBFS
rand = np.random.default_rng(1707)
written = []


# ----- Extra building blocks -----

def samples(seconds):
    return int(seconds * RATE)  # same rounding as time()


def highpass(signal, cutoff):
    return signal - lowpass(signal, cutoff)


def fit(signal, seconds):
    """Trim or zero-pad a signal to an exact length."""
    n = samples(seconds)
    if len(signal) >= n:
        return signal[:n].copy()
    return np.concatenate([signal, np.zeros(n - len(signal))])


def place(target, signal, at):
    """Mix a signal into target starting at "at" seconds (clipped to fit)."""
    start = samples(at)
    if start >= len(target):
        return target
    end = min(len(target), start + len(signal))
    target[start:end] += signal[:end - start]
    return target


def decay(seconds, rate):
    """Exponential decay: amplitude falls by e every 1/rate seconds."""
    return np.exp(-time(seconds) * rate)


def phase_of(freq):
    """Phase for a frequency that may change over time (array)."""
    return 2 * np.pi * np.cumsum(freq) / RATE


def bell(freq, seconds, partials, rate, bright=1.0):
    """Inharmonic bell/chime: partials are (ratio, gain) pairs; higher ones die faster."""
    t = time(seconds)
    out = np.zeros_like(t)
    for ratio, gain in partials:
        out += gain * np.sin(2 * np.pi * freq * ratio * t + rand.uniform(0, 6.28)) * np.exp(-t * rate * (0.6 + 0.4 * ratio * bright))
    return out * np.clip(t / 0.002, 0, 1)


def pluck(freq, seconds, rate=3.0):
    """Harp-like pluck: harmonic partials with brighter ones fading quickly."""
    t = time(seconds)
    out = np.zeros_like(t)
    for k in range(1, 9):
        if freq * k > 16000:
            break
        out += (1.0 / k ** 1.3) * np.sin(2 * np.pi * freq * k * t) * np.exp(-t * rate * (1 + 0.55 * (k - 1)))
    return out * np.clip(t / 0.003, 0, 1)


def saw(freq, harmonics=24):
    """Band-limited sawtooth with a time-varying frequency array."""
    ph = phase_of(freq)
    out = np.zeros_like(ph)
    for k in range(1, harmonics + 1):
        mask = (freq * k) < 15000
        out += mask * np.sin(k * ph) / k
    return out


def drive(signal, amount):
    return np.tanh(signal * amount) / np.tanh(amount)


def convolve(a, b):
    n = len(a) + len(b) - 1
    size = 1 << (n - 1).bit_length()
    return np.fft.irfft(np.fft.rfft(a, size) * np.fft.rfft(b, size), size)[:n]


def reverb(signal, seconds, tone=4000, mix=0.3, early=()):
    """Noise-impulse reverb with optional early reflections (delay s, gain)."""
    ir = noise(seconds) * np.exp(-time(seconds) * (6.9 / seconds))
    ir = lowpass(ir, tone)
    ir[: samples(0.006)] *= np.linspace(0, 1, samples(0.006))
    for delay, gain in early:
        ir[samples(delay)] += gain * np.max(np.abs(ir)) * 3
    wet = convolve(signal, ir)
    wet /= max(np.max(np.abs(wet)), 1e-9)
    dry = np.concatenate([signal, np.zeros(len(wet) - len(signal))])
    dry /= max(np.max(np.abs(dry)), 1e-9)
    return dry * (1 - mix) + wet * mix


def finish(name, signal, seconds, fade_in=0.002, fade_out=0.03):
    """Trim to length, remove DC, apply click-free fades, normalise to -1 dBFS, write."""
    signal = fit(signal, seconds)
    signal = signal - np.mean(signal)
    n_in, n_out = samples(fade_in), samples(fade_out)
    if n_in > 0:
        signal[:n_in] *= np.sin(np.linspace(0, np.pi / 2, n_in)) ** 2
    if n_out > 0:
        signal[-n_out:] *= np.cos(np.linspace(0, np.pi / 2, n_out)) ** 2
    top = np.max(np.abs(signal))
    signal = signal * (PEAK / top)
    data = np.clip(np.round(signal * 32767), -32768, 32767).astype(np.int16)
    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name + ".wav")
    with wave.open(path, "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(data.tobytes())
    written.append(path)
    print("Saved", name)


def note(semitones_from_a4):
    return 440.0 * 2 ** (semitones_from_a4 / 12)


# ----- Pickups -----

def find_small():
    d = 0.5
    out = np.zeros(samples(d))
    partials = [(1, 1.0), (2.01, 0.35), (3.0, 0.15), (4.2, 0.08)]
    for i, f in enumerate([1568.0, 2093.0, 2637.0]):  # G6 C7 E7
        place(out, bell(f, d, partials, 9 + 3 * i) * (0.8 + 0.1 * i), 0.045 * i)
    sparkle = highpass(noise(d), 6000) * envelope(samples(d), 0.01, 0.3, 3) * 0.15
    sparkle *= 0.6 + 0.4 * np.sin(2 * np.pi * 31 * time(d))
    out += sparkle
    finish("find_small", reverb(out, 0.4, 7000, 0.18), d, fade_out=0.06)


def find_coin():
    d = 0.7
    out = np.zeros(samples(d))
    coin = [(1, 1.0), (1.48, 0.6), (2.12, 0.45), (2.94, 0.3), (3.87, 0.18)]
    place(out, bell(2100, d, coin, 7, 0.8), 0.0)
    place(out, bell(2650, d, coin, 6, 0.8) * 0.85, 0.075)
    strike = highpass(noise(0.01), 4000) * np.linspace(1, 0, samples(0.01)) * 0.6
    place(out, strike, 0.0)
    place(out, strike * 0.6, 0.075)
    t = time(d)
    shimmer = sum(np.sin(2 * np.pi * f * t) for f in (5200, 6300, 7400)) * 0.07
    shimmer *= (0.5 + 0.5 * np.sin(2 * np.pi * 17 * t)) * envelope(len(t), 0.08, 0.55, 2)
    out += shimmer
    finish("find_coin", reverb(out, 0.5, 8000, 0.2), d, fade_out=0.08)


def find_important():
    d = 2.5
    out = np.zeros(samples(d))
    # D double harmonic (Hijaz-like): D Eb F# G A Bb C# D
    d4 = note(-7)
    arp = [0, 4, 7, 11, 12, 13, 16, 19, 24]  # D F# A C# D Eb F# A D
    for i, s in enumerate(arp):
        f = d4 * 2 ** (s / 12)
        place(out, pluck(f, 1.8, 2.6) * (0.55 + 0.03 * i), 0.07 * i)
    # Shimmering pad: D major-ish chord with the raised 7th, detuned pairs, slow swell.
    t = time(d)
    pad = np.zeros_like(t)
    for s in (0, 7, 16, 23):  # D4 A4 F#5 C#6
        f = d4 * 2 ** (s / 12)
        for detune in (-0.004, 0.004):
            pad += np.sin(2 * np.pi * f * (1 + detune) * t) + 0.3 * np.sin(4 * np.pi * f * (1 + detune) * t)
    pad *= np.clip(t / 0.6, 0, 1) * np.clip((d - t) / 1.4, 0, 1) ** 1.5 * 0.09
    out += pad
    shimmer = bandpass(noise(d), 7000, 2.0) * (0.5 + 0.5 * np.sin(2 * np.pi * 9 * t))
    shimmer *= np.clip(t / 0.8, 0, 1) * np.clip((d - t) / 1.5, 0, 1) * 0.25
    out += shimmer
    # Soft low boom.
    boom_f = 40 + 50 * np.exp(-t * 6)
    boom = np.sin(phase_of(boom_f)) * np.exp(-t * 2.8) * np.clip(t / 0.01, 0, 1)
    boom += lowpass(noise(d), 180) * np.exp(-t * 5) * 1.5
    out += drive(boom, 1.5) * 0.55
    finish("find_important", reverb(out, 1.6, 5000, 0.3), d, fade_out=0.25)


def find_weapon():
    d = 0.9
    t = time(d)
    glide = 1 + 0.03 * (1 - np.exp(-t * 20))
    metal = np.zeros_like(t)
    for f, g, r in ((2780, 1.0, 5), (4130, 0.7, 6), (5560, 0.5, 8), (7310, 0.35, 10)):
        metal += g * np.sin(phase_of(f * glide)) * np.exp(-t * r)
    scrape = bandpass(noise(d), 5200, 1.5) * envelope(len(t), 0.03, 0.25, 2)
    shing = (metal * 0.6 + scrape * 1.2) * np.clip(t / 0.008, 0, 1)
    thud_f = 45 + 45 * np.exp(-t * 25)
    thud = np.sin(phase_of(thud_f)) * np.exp(-t * 14) + lowpass(noise(d), 400) * np.exp(-t * 40) * 2
    out = shing + drive(thud, 1.8) * 0.9
    finish("find_weapon", reverb(out, 0.6, 6000, 0.2), d, fade_out=0.1)


# ----- Weapons and combat -----

def pistol_shot():
    d = 1.2
    t = time(d)
    crack = noise(d) * np.exp(-t * 400) * 1.4
    snap = bandpass(noise(d), 2200, 1.2) * np.exp(-t * 60) * 1.6
    body_f = 55 + 90 * np.exp(-t * 30)
    body = np.sin(phase_of(body_f)) * np.exp(-t * 18) * 1.3
    blast = lowpass(noise(d), 1200) * np.exp(-t * 25) * 1.8
    dry = drive(crack + snap + body + blast, 2.5)
    early = ((0.019, 0.5), (0.031, 0.35), (0.047, 0.3), (0.066, 0.22), (0.089, 0.15))
    out = reverb(dry, 1.15, 3000, 0.55, early)
    finish("pistol_shot", out, d, fade_in=0.0005, fade_out=0.15)


def pistol_click():
    d = 0.15
    out = np.zeros(samples(d))
    for at, centre, gain in ((0.0, 3200, 0.7), (0.045, 1900, 1.0)):
        burst = noise(0.03) * np.exp(-time(0.03) * 500)
        click = bandpass(burst, centre, 3.0) * 4 + burst * 0.3
        ring = np.sin(2 * np.pi * 4300 * time(0.03)) * np.exp(-time(0.03) * 180) * 0.25
        place(out, (click + ring) * gain, at)
    finish("pistol_click", out, d, fade_in=0.0005, fade_out=0.02)


def enemy_hit():
    d = 0.3
    t = time(d)
    thump = np.sin(phase_of(55 + 85 * np.exp(-t * 35))) * np.exp(-t * 16)
    body = lowpass(noise(d), 700) * np.exp(-t * 30) * 2.5
    smack = bandpass(noise(d), 1300, 1.5) * np.exp(-t * 90) * 1.4
    out = drive(thump + body + smack, 2.2)
    finish("enemy_hit", out, d, fade_in=0.0005, fade_out=0.05)


def finisher():
    d = 1.2
    t = time(d)
    swell = np.clip(t / 0.5, 0, 1) ** 2 * np.where(t < 0.5, 1, np.exp(-(t - 0.5) * 9))
    cutoff = 250 + 1100 * np.exp(-((t - 0.45) / 0.18) ** 2)
    whoosh = lowpass(lowpass(noise(d), cutoff), cutoff) * swell * 3
    boom_t = np.clip(t - 0.48, 0, None)
    gate = (t >= 0.48).astype(float)
    boom = np.sin(phase_of((28 + 40 * np.exp(-boom_t * 8)) * gate + 1e-9)) * np.exp(-boom_t * 3.5) * gate
    rumble = lowpass(noise(d), 160) * np.exp(-boom_t * 4) * gate * 3
    hit = lowpass(noise(d), 900) * np.exp(-boom_t * 35) * gate * 1.5
    out = whoosh * 2.2 + drive(boom * 1.2 + rumble + hit, 2.0)
    finish("finisher", reverb(out, 1.0, 1800, 0.3), d, fade_out=0.15)


def jar_break():
    d = 0.8
    t = time(d)
    out = np.zeros_like(t)
    thud = bandpass(noise(d), 340, 2.5) * np.exp(-t * 30) * 5 + lowpass(noise(d), 600) * np.exp(-t * 45) * 2
    crack = bandpass(noise(d), 2200, 1.2) * np.exp(-t * 70) * 1.2
    out += thud + crack
    for _ in range(34):
        at = 0.01 + rand.exponential(0.12)
        if at > 0.65:
            continue
        f = rand.uniform(2200, 7000)
        length = rand.uniform(0.01, 0.04)
        tt = time(length)
        shard = np.sin(2 * np.pi * f * tt) * np.exp(-tt * rand.uniform(120, 300))
        shard += highpass(noise(length), 3000) * np.exp(-tt * 400) * 0.5
        place(out, shard * rand.uniform(0.15, 0.45) * np.exp(-at * 3), at)
    grit = bandpass(noise(d), 3000, 0.8) * np.exp(-t * 9) * 0.25
    out += grit
    finish("jar_break", reverb(out, 0.4, 5000, 0.15), d, fade_in=0.0005, fade_out=0.08)


def shrine_activate():
    d = 2.5
    t = time(d)
    out = np.zeros_like(t)
    warm = [(1, 1.0), (2.0, 0.5), (3.0, 0.25), (4.16, 0.15), (5.43, 0.08)]
    place(out, bell(440.0, d, warm, 1.6, 0.6), 0.0)
    place(out, bell(659.25, d, warm, 1.9, 0.6) * 0.7, 0.16)
    # Choir hum: A3 C#4 E4 A4 sawtooth voices with vibrato, shaped by "ah" formants.
    choir = np.zeros_like(t)
    for s, g in ((-12, 1.0), (-8, 0.8), (-5, 0.8), (0, 0.5)):
        for detune in (-0.003, 0.003):
            vib = 1 + 0.006 * np.sin(2 * np.pi * (5.0 + detune * 300) * t + rand.uniform(0, 6))
            choir += g * saw(np.full_like(t, note(s)) * (1 + detune) * vib, 16)
    voiced = bandpass(choir, 700, 3) + 0.7 * bandpass(choir, 1150, 4) + 0.4 * lowpass(choir, 400)
    voiced *= np.clip(t / 0.7, 0, 1) * np.clip((d - t) / 1.2, 0, 1) ** 1.3
    voiced /= np.max(np.abs(voiced))
    out = out / np.max(np.abs(out)) + voiced * 0.45
    finish("shrine_activate", reverb(out, 1.8, 4000, 0.35), d, fade_out=0.25)


# ----- New enemies -----

def cobra_hiss():
    d = 1.2
    t = time(d)
    hiss = highpass(noise(d), 2200) * 0.6 + bandpass(noise(d), 4200, 2.0) * 2.0
    flutter = 0.8 + 0.2 * np.sin(2 * np.pi * 23 * t) * np.sin(2 * np.pi * 1.3 * t)
    env = np.clip(t / 0.08, 0, 1) * np.clip((d - t) / 0.5, 0, 1) ** 1.5
    out = hiss * flutter * env
    finish("cobra_hiss", out, d, fade_out=0.05)


def cobra_spit():
    d = 0.5
    t = time(d)
    out = np.zeros_like(t)
    pop = lowpass(noise(d), 900) * np.exp(-t * 80) * 2.5
    out += pop
    for _ in range(6):  # wet gurgles: short upward chirps
        at = rand.uniform(0.0, 0.08)
        length = rand.uniform(0.015, 0.035)
        tt = time(length)
        f0 = rand.uniform(500, 1100)
        chirp = np.sin(phase_of(f0 * (1 + 1.5 * tt / length))) * np.sin(np.pi * tt / length)
        place(out, chirp * rand.uniform(0.3, 0.6), at)
    hiss = (highpass(noise(d), 3500) + bandpass(noise(d), 6000, 2) * 0.8)
    hiss *= np.clip((t - 0.02) / 0.03, 0, 1) * np.exp(-np.clip(t - 0.05, 0, None) * 8)
    out += hiss * 0.8
    finish("cobra_spit", out, d, fade_in=0.001, fade_out=0.06)


def bat_screech():
    d = 0.6
    out = np.zeros(samples(d))
    for at, length, f_lo, f_hi in ((0.0, 0.18, 2900, 4300), (0.24, 0.3, 3100, 4700)):
        tt = time(length)
        u = tt / length
        contour = f_lo + (f_hi - f_lo) * np.sin(np.pi * np.clip(u * 1.2, 0, 1)) ** 0.7
        f = contour * (1 + 0.025 * np.sin(2 * np.pi * 45 * tt))
        ph = phase_of(f)
        voice = np.sin(ph) + 0.35 * np.sin(2 * ph) + 0.15 * np.sin(3 * ph)
        voice += highpass(noise(length), 4000) * 0.15
        voice *= np.sin(np.pi * u) ** 0.6
        place(out, voice, at)
    finish("bat_screech", reverb(out, 0.25, 7000, 0.12), d, fade_out=0.03)


def bat_flap():
    d = 0.4
    out = np.zeros(samples(d))
    for i, at in enumerate((0.0, 0.12, 0.245)):
        length = 0.14
        tt = time(length)
        env = np.clip(tt / 0.015, 0, 1) * np.exp(-np.clip(tt - 0.015, 0, None) * 35)
        leather = lowpass(noise(length), 1400) * 2 + bandpass(noise(length), 650, 2) * 1.5
        flutter = 0.7 + 0.3 * np.sin(2 * np.pi * 70 * tt)
        thump = np.sin(2 * np.pi * 140 * tt) * np.exp(-tt * 40) * 0.6
        place(out, (leather * flutter + thump) * env * (1 - 0.15 * i), at)
    finish("bat_flap", out, d, fade_out=0.04)


def scorpion_click():
    d = 0.5
    out = np.zeros(samples(d))
    times = (0.0, 0.035, 0.12, 0.155, 0.26, 0.29, 0.38)
    for i, at in enumerate(times):
        length = 0.025
        tt = time(length)
        burst = noise(length) * np.exp(-tt * 600)
        click = bandpass(burst, rand.uniform(2600, 4200), 8) * 6 + bandpass(burst, 1200, 3) * 2
        place(out, click * rand.uniform(0.6, 1.0) * (1 - 0.06 * i), at)
    finish("scorpion_click", out, d, fade_in=0.0005, fade_out=0.04)


def scorpion_sting():
    d = 0.5
    t = time(d)
    swing = np.clip(t / 0.16, 0, 1) ** 2 * np.where(t < 0.16, 1, np.exp(-(t - 0.16) * 60))
    cutoff = 400 + 4500 * np.clip(t / 0.16, 0, 1) ** 2
    whip = lowpass(noise(d), cutoff) * swing * 2
    at = 0.165
    st = np.clip(t - at, 0, None)
    gate = (t >= at).astype(float)
    crack = highpass(noise(d), 2500) * np.exp(-st * 250) * gate * 1.5
    stab = (bandpass(noise(d), 900, 2.5) * 3 * np.exp(-st * 40)
            + np.sin(2 * np.pi * 120 * st) * np.exp(-st * 30)) * gate
    out = whip + drive(crack + stab, 1.8)
    finish("scorpion_sting", out, d, fade_out=0.05)


def wraith_wail():
    d = 2.0
    t = time(d)
    u = t / d
    f0 = 300 + 240 * np.sin(np.pi * np.clip(u * 1.25, 0, 1)) ** 1.5 - 60 * u
    f0 *= 1 + 0.02 * np.sin(2 * np.pi * 5.5 * t)
    voice = saw(f0, 12) + 0.6 * saw(f0 * 1.498, 10)  # a ghostly fifth
    oo = bandpass(voice, 380, 4) + 0.6 * bandpass(voice, 900, 5)
    air = bandpass(noise(d), 1600, 1.5) * 0.25 + highpass(noise(d), 5000) * 0.04
    trem = 0.75 + 0.25 * np.sin(2 * np.pi * 3.2 * t)
    env = np.clip(t / 0.35, 0, 1) * np.clip((d - t) / 0.7, 0, 1) ** 1.3
    oo /= np.max(np.abs(oo))
    out = (oo + air) * trem * env
    finish("wraith_wail", reverb(out, 1.4, 3500, 0.4), d, fade_out=0.2)


def wraith_vanish():
    d = 0.8
    t = time(d)
    swoosh = lowpass(noise(d), 3000 * np.exp(-t * 3) + 300) * np.exp(-t * 5)
    swoosh += bandpass(noise(d), 2500, 1.5) * np.exp(-t * 7) * 0.8
    wet = reverb(swoosh, 0.5, 5000, 0.5)
    rev = fit(wet, d)[::-1].copy()
    shimmer = np.sin(phase_of(1800 + 2400 * (t / d) ** 2)) * (t / d) ** 3 * 0.12
    out = rev / np.max(np.abs(rev)) + shimmer
    finish("wraith_vanish", out, d, fade_in=0.01, fade_out=0.025)


def priest_chant():
    d = 2.0
    t = time(d)
    vib = 1 + 0.004 * np.sin(2 * np.pi * 4.5 * t)
    voices = saw(98.0 * vib, 40) + 0.7 * saw(146.8 * vib * 1.002, 30) + 0.5 * saw(49.0 * vib, 60)
    # "oh" -> "mm" -> "ah": move the formant mix over two syllables.
    oh = bandpass(voices, 480, 4) + 0.6 * bandpass(voices, 850, 5)
    ah = bandpass(voices, 720, 4) + 0.6 * bandpass(voices, 1150, 5)
    mm = lowpass(voices, 300)
    blend = np.clip((t - 0.8) / 0.3, 0, 1)
    mouth = np.clip(np.abs(t - 0.9) / 0.15, 0.35, 1)  # dips to a hum between syllables
    vowel = (oh * (1 - blend) + ah * blend) * mouth + mm * 0.8
    env = np.clip(t / 0.25, 0, 1) * np.clip((d - t) / 0.5, 0, 1)
    vowel *= env
    vowel /= np.max(np.abs(vowel))
    finish("priest_chant", reverb(vowel, 1.3, 2500, 0.35), d, fade_out=0.15)


def fireball():
    d = 1.0
    t = time(d)
    env = np.clip(t / 0.06, 0, 1) * np.exp(-np.clip(t - 0.06, 0, None) * 3.2)
    cutoff = 300 + 2600 * np.exp(-((t - 0.12) / 0.2) ** 2) + 400 * np.exp(-t * 2)
    whoosh = lowpass(lowpass(noise(d), cutoff), cutoff) * 3
    roar = drive(lowpass(noise(d), 220) * 6, 2.0) * 0.6
    crackle = np.zeros_like(t)
    for _ in range(40):
        at = rand.uniform(0.02, 0.85)
        length = 0.006
        crackle = place(crackle, highpass(noise(length), 2000) * np.exp(-time(length) * 900) * rand.uniform(0.3, 1.0), at)
    out = (whoosh + roar + crackle * 0.9 * np.exp(-t * 2)) * env
    finish("fireball", reverb(out, 0.5, 4000, 0.15), d, fade_out=0.1)


SOUNDS = [
    find_small, find_coin, find_important, find_weapon,
    pistol_shot, pistol_click, enemy_hit, finisher, jar_break, shrine_activate,
    cobra_hiss, cobra_spit, bat_screech, bat_flap, scorpion_click, scorpion_sting,
    wraith_wail, wraith_vanish, priest_chant, fireball,
]


def report():
    print()
    print("%-18s %7s %9s %9s %8s" % ("file", "secs", "peak dB", "rms dB", "edge"))
    for path in written:
        with wave.open(path, "rb") as file:
            frames = file.getnframes()
            data = np.frombuffer(file.readframes(frames), dtype=np.int16).astype(float) / 32768
            ok = file.getnchannels() == 1 and file.getsampwidth() == 2 and file.getframerate() == RATE
        peak = 20 * np.log10(np.max(np.abs(data)))
        rms = 20 * np.log10(np.sqrt(np.mean(data ** 2)))
        edge = max(abs(data[0]), abs(data[-1]))
        print("%-18s %7.3f %9.2f %9.2f %8.4f%s" % (os.path.basename(path), frames / RATE, peak, rms, edge,
                                                  "" if ok else "  FORMAT!"))


if __name__ == "__main__":
    for make in SOUNDS:
        make()
    report()
