# build_sounds.py
# Synthesises the game's sound effects and tomb ambience as WAV files in
# Assets/Resources/Sounds. Nothing is downloaded; every sound is made from
# noise, sine waves and simple filters. Run from the Game3D folder:
#
#   python ArtSource/build_sounds.py

import os
import wave

import numpy as np

RATE = 44100
OUT = os.path.join(os.path.dirname(os.path.dirname(os.path.abspath(__file__))), "Assets", "Resources", "Sounds")
rng = np.random.default_rng(11)


# ----- Building blocks -----

def time(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def noise(seconds):
    return rng.uniform(-1, 1, int(seconds * RATE))


def lowpass(signal, cutoff):
    """One-pole low-pass filter. cutoff may be a number or an array (for sweeps)."""
    cutoff = np.broadcast_to(np.asarray(cutoff, dtype=float), signal.shape)
    alpha = 1 - np.exp(-2 * np.pi * cutoff / RATE)
    out = np.empty_like(signal)
    level = 0.0
    for i in range(len(signal)):
        level += alpha[i] * (signal[i] - level)
        out[i] = level
    return out


def bandpass(signal, centre, q=4.0):
    """Two-pole resonant band-pass (a simple biquad)."""
    w = 2 * np.pi * centre / RATE
    alpha = np.sin(w) / (2 * q)
    b0, b2 = alpha, -alpha
    a0, a1, a2 = 1 + alpha, -2 * np.cos(w), 1 - alpha
    out = np.zeros_like(signal)
    x1 = x2 = y1 = y2 = 0.0
    for i, x in enumerate(signal):
        y = (b0 * x + b2 * x2 - a1 * y1 - a2 * y2) / a0
        out[i] = y
        x2, x1, y2, y1 = x1, x, y1, y
    return out


def envelope(length, attack, release, curve=2.0):
    """Rises over "attack" seconds, then fades out over the rest."""
    t = np.arange(length) / RATE
    rise = np.clip(t / max(attack, 1e-4), 0, 1)
    fall = np.clip(1 - (t - attack) / max(release, 1e-4), 0, 1) ** curve
    return rise * np.where(t < attack, 1, fall)


def normalise(signal, peak=0.9):
    top = np.max(np.abs(signal))
    return signal * (peak / top) if top > 0 else signal


def save(name, signal, peak=0.9):
    os.makedirs(OUT, exist_ok=True)
    data = (normalise(signal, peak) * 32767).astype(np.int16)
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as file:
        file.setnchannels(1)
        file.setsampwidth(2)
        file.setframerate(RATE)
        file.writeframes(data.tobytes())
    print("Saved", name)


def pad(signal, seconds):
    return np.concatenate([signal, np.zeros(int(seconds * RATE))])


# ----- Sounds -----

def footstep(variant):
    # A soft heel thud plus a little sand grit.
    t = time(0.22)
    thud = np.sin(2 * np.pi * (90 + variant * 12) * t) * envelope(len(t), 0.004, 0.12, 3)
    grit = lowpass(noise(0.22), 2500 + variant * 400) * envelope(len(t), 0.002, 0.15, 2) * 0.6
    save("footstep%d" % variant, thud + grit, 0.5)


def sword_swing():
    t = time(0.35)
    sweep = 800 + 2600 * np.sin(np.pi * t / 0.35)
    whoosh = lowpass(noise(0.35), sweep) * envelope(len(t), 0.12, 0.23, 2)
    save("sword_swing", whoosh, 0.6)


def sword_hit():
    t = time(0.4)
    thump = np.sin(2 * np.pi * 70 * t) * envelope(len(t), 0.003, 0.25, 3)
    cloth = bandpass(noise(0.4), 900, 1.5) * envelope(len(t), 0.002, 0.18, 3)
    ring = np.sin(2 * np.pi * 1700 * t) * envelope(len(t), 0.001, 0.35, 4) * 0.15
    save("sword_hit", thump + cloth * 1.4 + ring, 0.85)


def punch_hit():
    t = time(0.25)
    thump = np.sin(2 * np.pi * 85 * t) * envelope(len(t), 0.003, 0.15, 3)
    slap = lowpass(noise(0.25), 1800) * envelope(len(t), 0.001, 0.06, 3)
    save("punch_hit", thump + slap, 0.7)


def groan(name, seconds, pitch, loud):
    # A low voice: a buzzing tone with a slow wobble, shaped by two vowel resonances.
    t = time(seconds)
    wobble = pitch * (1 + 0.04 * np.sin(2 * np.pi * 4.5 * t) + 0.08 * np.sin(np.pi * t / seconds))
    phase = 2 * np.pi * np.cumsum(wobble) / RATE
    buzz = sum(np.sin(k * phase) / k for k in range(1, 18))
    breath = noise(seconds) * 0.25
    voice = bandpass(buzz + breath, 450, 3) + bandpass(buzz + breath, 900, 4) * 0.6 + lowpass(buzz, 300) * 0.5
    shaped = voice * envelope(len(t), seconds * 0.25, seconds * 0.75, 1.5)
    save(name, shaped, loud)


def chime(name, notes, spacing, length, peak):
    # Bell tones: each note is a sine with a quieter overtone, decaying.
    total = np.zeros(int((spacing * len(notes) + length) * RATE))
    for i, freq in enumerate(notes):
        t = time(length)
        bell = (np.sin(2 * np.pi * freq * t) + 0.3 * np.sin(2 * np.pi * freq * 2.76 * t)) * envelope(len(t), 0.003, length, 3)
        start = int(i * spacing * RATE)
        total[start:start + len(bell)] += bell
    save(name, total, peak)


def grind(name, seconds, peak):
    # Stone sliding on stone: rough low noise with a slow judder.
    t = time(seconds)
    rough = lowpass(noise(seconds), 300) * (0.7 + 0.3 * np.sin(2 * np.pi * 7 * t) * np.sin(2 * np.pi * 1.3 * t))
    rumble = np.sin(2 * np.pi * 42 * t) * 0.4
    save(name, (rough * 3 + rumble) * envelope(len(t), 0.3, seconds - 0.3, 1.2), peak)


def heal():
    t = time(1.2)
    sweep = 400 + 500 * t
    shimmer = np.sin(2 * np.pi * np.cumsum(sweep) / RATE) * (0.6 + 0.4 * np.sin(2 * np.pi * 9 * t))
    save("ankh_heal", shimmer * envelope(len(t), 0.2, 1.0, 2), 0.5)


def lamp_on():
    t = time(0.5)
    flick = lowpass(noise(0.5), 1200 + 2000 * np.exp(-t * 8)) * envelope(len(t), 0.01, 0.45, 2)
    save("lamp", flick, 0.45)


def player_hurt():
    t = time(0.35)
    phase = 2 * np.pi * np.cumsum(160 - 60 * t / 0.35) / RATE
    grunt = bandpass(sum(np.sin(k * phase) / k for k in range(1, 10)), 600, 2)
    save("player_hurt", grunt * envelope(len(t), 0.01, 0.3, 2), 0.7)


def death():
    t = time(2.5)
    phase = 2 * np.pi * np.cumsum(110 * np.exp(-t * 0.5)) / RATE
    tone = sum(np.sin(k * phase) / k for k in range(1, 8))
    save("death", lowpass(tone, 900) * envelope(len(t), 0.05, 2.4, 1.5), 0.7)


def gate_open():
    rumble_seconds = 4.0
    t = time(rumble_seconds)
    rumble = lowpass(noise(rumble_seconds), 200) * 3 + np.sin(2 * np.pi * 38 * t) * 0.5
    chord = sum(np.sin(2 * np.pi * f * t) for f in (220, 277.2, 329.6, 440)) * 0.25 * np.clip((t - 1.5) / 1.5, 0, 1)
    save("gate_open", (rumble + chord) * envelope(len(t), 0.5, 3.5, 1.0), 0.85)


def ambience():
    # 24-second seamless loop: a low drone, distant wind and occasional drips.
    seconds = 24
    t = time(seconds)
    drone = 0.35 * np.sin(2 * np.pi * 55 * t) + 0.2 * np.sin(2 * np.pi * 82.5 * t + np.sin(2 * np.pi * 0.08 * t))
    gust = 0.5 + 0.5 * np.sin(2 * np.pi * t / seconds * 2) * np.sin(2 * np.pi * t / seconds * 3)
    wind = bandpass(noise(seconds), 380, 0.8) * gust * 0.8
    drips = np.zeros_like(t)
    for start in rng.uniform(1, seconds - 1, 6):
        d = time(0.25)
        drop = np.sin(2 * np.pi * (1200 + 600 * rng.random()) * d * (1 + d * 3)) * envelope(len(d), 0.001, 0.2, 4) * 0.25
        i = int(start * RATE)
        drips[i:i + len(drop)] += drop
    loop = drone + wind + drips
    # Blend the ends so the loop has no click.
    fade = int(RATE * 1.0)
    ramp = np.linspace(0, 1, fade)
    loop[:fade] = loop[:fade] * ramp + loop[-fade:] * (1 - ramp)
    save("ambience", loop[:-fade], 0.35)


if __name__ == "__main__":
    # Footsteps, hits, the bell and clicks are recorded sounds from fetch_sounds.py.
    sword_swing()
    groan("mummy_groan1", 1.6, 72, 0.7)
    groan("mummy_groan2", 2.2, 60, 0.7)
    groan("mummy_wake", 1.4, 95, 0.9)
    groan("mummy_death", 2.0, 48, 0.8)
    chime("pickup", [880, 1320], 0.07, 0.6, 0.45)
    chime("relic", [659, 880, 1109, 1319], 0.1, 1.2, 0.6)
    chime("puzzle", [440, 554, 659], 0.12, 1.4, 0.55)
    grind("door_grind", 3.0, 0.8)
    heal()
    lamp_on()
    player_hurt()
    death()
    gate_open()
    ambience()
