"""Cat recordings and synthesized ibis call. See LICENSES-sounds.md for sources.
Requires NumPy, SciPy and ffmpeg. Store the two HQ MP3 files in
Builds/AudioSources/TempleCats. Only the rendered OGG cues are shipped.
"""
import hashlib
from pathlib import Path
import subprocess

import numpy as np
from scipy import signal

RATE = 44100
rng = np.random.default_rng(9213704)
sounds = Path(__file__).resolve().parents[2] / "Assets/Resources/Sounds"


def ibis(length, pitch, volume):
    t = np.arange(round(length * RATE)) / RATE
    u = t / length

    def smooth(points):
        return np.interp(u, np.linspace(0, 1, len(points)), points)

    def air(lo, hi):
        band = signal.butter(3, (lo, hi), btype="band", fs=RATE, output="sos")
        x = signal.sosfilt(band, rng.normal(size=len(t)))
        return x / x.std()

    f = smooth(pitch)
    f *= 1 + .009 * np.sin(42*t) + air(8, 65) * .021
    phase = np.cumsum(f) * 2*np.pi / RATE
    voice = np.zeros(t.shape)
    for harmonic in range(1, 15):
        hz = f * harmonic
        gain = .5 + np.exp(-.5 * ((hz - 1080) / 290)**2) * .93 + np.exp(-.5 * ((hz - 2250) / 410)**2) * 2.5
        voice += np.sin(phase * harmonic + harmonic**2 * .29) * gain / harmonic**1.39
    voice *= .68 + .22 * np.sin(phase / 3) + air(42, 119)*.095
    voice += .125 * air(780, 3500)
    return np.tanh(voice * .9) * smooth(volume)


def export(name, dry, tail, wet):
    t = np.arange(round(RATE * tail)) / RATE
    ir = signal.lfilter([.37], [1, -.63], rng.normal(size=t.size))
    ir *= (1 - np.exp(-140*t)) * np.exp(-6*t/tail)
    ir *= wet / np.linalg.norm(ir)
    ir[round(.061*RATE)] += .145
    ir[round(.117*RATE)] += .081
    ir[0] = 1
    sound = signal.fftconvolve(dry, ir)
    sound *= .52 / np.max(np.abs(sound))
    sound[-1024:] *= np.linspace(1, 0, 1024)
    target = sounds / (name + ".ogg")
    subprocess.run(["ffmpeg", "-loglevel", "error", "-y", "-f", "f32le", "-ar", str(RATE),
                    "-ac", "1", "-i", "pipe:0", "-c:a", "libvorbis", "-q:a", "6", str(target)],
                   input=sound.astype("<f4").tobytes(), check=True)
    print(name, len(sound) / RATE)


def meow(recording, digest, start, end):
    path = Path(__file__).resolve().parents[2] / "Builds/AudioSources/TempleCats" / f"{recording}_5911297-hq.mp3"
    if hashlib.sha256(path.read_bytes()).hexdigest() != digest:
        raise ValueError("Unexpected cat recording: " + path.name)
    samples = subprocess.check_output(["ffmpeg", "-loglevel", "error", "-i", str(path), "-ac", "1",
                                       "-ar", str(RATE), "-f", "f32le", "pipe:1"])
    dry = np.frombuffer(samples, dtype="<f4")[round(start*RATE):round(end*RATE)]
    band = signal.butter(3, (235, 9400), btype="band", fs=RATE, output="sos")
    filtered = signal.sosfilt(band, dry)
    filtered[:1650] *= np.linspace(0, 1, 1650)
    filtered[-4500:] *= np.linspace(1, 0, 4500)
    return filtered


if __name__ == "__main__":
    export("cat_call", meow(534268, "ef18d649d4b0791bbfe30a83af374c5df773d14392cf0be256978259f7f50c44",
                            .18, 1.13), 1.45, .40)
    export("cat_chirp", meow(534269, "3c4511c70daa6f6a5d0bd32604f4b0122381694c87737812b08a47e5340164ba",
                             .25, .92), 1.2, .36)
    export("ibis_call", np.concatenate((
        ibis(.19, [466, 680, 715, 611, 480, 307], [0, .91, .96, .83, .46, 0]),
        np.zeros(round(.077 * RATE)),
        ibis(.245, [452, 635, 573, 433, 380, 266], [0, .79, .96, .69, .32, 0])
    )), .46, .16)
