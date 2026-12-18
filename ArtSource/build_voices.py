"""Render the Pyramid 3D cast into Builds/VoiceTakes with offline Piper.
Use --install to update all voice assets and subtitles after listening.
Dependencies: piper-tts, NumPy, SciPy, FFmpeg with libvorbis.
"""
import argparse
import hashlib
import io
import json
from pathlib import Path
import shutil
import sys
from urllib.request import urlopen
import wave

import numpy as np
import onnxruntime
from piper import PiperVoice, SynthesisConfig
from scipy import signal
from scipy.io import wavfile

ROOT = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(ROOT / "ArtSource" / "score"))
from sampler import Score, HZ, ramp, filter_wave

MODELS = ROOT / "ArtSource" / "VoiceModels"
OUT = ROOT / "Builds" / "VoiceTakes"
TARGET = ROOT / "Assets" / "Resources" / "Voices"
HF = "https://huggingface.co/rhasspy/piper-voices/resolve/main/en/"

VOICES = {
    "ljspeech": ("en_US/ljspeech/high/en_US-ljspeech-high", "LJ Speech (Keith Ito, Linda Johnson)", "Public domain"),
    "norman": ("en_US/norman/medium/en_US-norman-medium", "LibriVox recordings", "Public domain"),
    "joe": ("en_US/joe/medium/en_US-joe-medium", "OHF voice datasets", "CC0"),
}


SHA256 = {
    "en_US-joe-medium.onnx": "abf4b998e34045cbd00eaf050de2de620f81ded6eb8b85a24b022a1c2b3f08d2",
    "en_US-joe-medium.onnx.json": "9b91a652090ffa8a49e36569afa9acc8ead2b3a22a950e8e6ca11914f3e85d56",
    "en_US-ljspeech-high.onnx": "5d4f08ba6a2a48c44592eed3ce56bf85e9de3dd4e20df90541ae68a8310c029a",
    "en_US-ljspeech-high.onnx.json": "7e1f4634af596d83cca997fb7a931ba80b70f8a316a2655ee69c55365e0ace14",
    "en_US-norman-medium.onnx": "b9739443232a80a59c7d18810dd856899bf16a7964725f5ab81ea49b1351cb71",
    "en_US-norman-medium.onnx.json": "6c2db7f558a4a8deb9fe822583c1c5105f6c4e834dd0f9de8ad17a888ee9fe1d"
}

# Model, pitch shift (semitones), length multiplier, reverb mix, decay.
# Discrete echoes obscure consonants. Each setting has the same direct
# centre voice with a short early return and a diffuse stereo tail.
CHARACTERS = {
    "Sacred ibis": ("ljspeech", 1.25, .96, .22, 1.43),
    "Cobra guardian": ("norman", -2.5, 1.09, .32, 2.22),
    "Anubis": ("joe", -2.6, 1.12, .37, 2.93),
    "Voice of the gate": ("norman", -.85, 1.045, .33, 2.67),
    "Ra": ("ljspeech", -.68, 1.02, .34, 2.84),
}

# Line id -> (character, text). The game plays these by id (see Voice.cs).
LINES = {
    "ibis_greet": ("Sacred ibis", "I am the sacred ibis of Thoth. Feed me, and I will let you pass."),
    "ibis_need": ("Sacred ibis", "Bring me grain from the fields of Osiris, and I will open the arch."),
    "ibis_thanks": ("Sacred ibis", "You brought me grain. My arch is open to you."),
    "serpent_greet": ("Cobra guardian", "A living soul. I watch over this hall. Nothing escapes my gaze."),
    "serpent_need": ("Cobra guardian", "Show me something worthy of my eyes, and perhaps I will look away."),
    "serpent_thanks": ("Cobra guardian", "My own reflection? I have seen enough. The path is yours."),
    "anubis_wake": ("Anubis", "Who dares climb the stair of the dead? I will weigh your heart."),
    "anubis_fall": ("Anubis", "The scales favour you. The stair is yours."),
    "gate_ask": ("Voice of the gate", "Speak the ancient word, and the way will open."),
    "gate_wrong": ("Voice of the gate", "That is not the word. Read the riddle again."),
    "gate_need": ("Voice of the gate", "The gate is still sealed. Your task is not yet complete."),
    "gate_open": ("Voice of the gate", "The gate opens. Climb the stairs, and pass through the light."),
    "ra_rest": ("Ra", "Rest in my light, child of the sun. If you fall, here you will rise again."),
    "gods_throne": ("Voice of the gate", "Set the five gods in their rightful places, and call upon them at the throne."),
}



def model_path(name):
    remote = VOICES[name][0]
    for ext in (".onnx", ".onnx.json"):
        path = MODELS / (Path(remote).name + ext)
        if not path.is_file():
            with urlopen(HF + remote + ext, timeout=60) as r:
                content = r.read(128 * 1024 * 1024)
            if hashlib.sha256(content).hexdigest() != SHA256[path.name]:
                raise ValueError(f"Unexpected model from {remote}")
            MODELS.mkdir(parents=True, exist_ok=True)
            with path.open("xb") as stream:
                stream.write(content)
        if hashlib.sha256(path.read_bytes()).hexdigest() != SHA256[path.name]:
            raise ValueError(f"Unexpected model file, left untouched: {path}")
    return MODELS / (Path(remote).name + ".onnx")


def render(model, key, character, text):
    _, semitones, duration, wet, tail = CHARACTERS[character]
    pitch = 2 ** (semitones / 12)
    config = SynthesisConfig(length_scale=duration*pitch, noise_scale=.53, noise_w_scale=.62)
    raw = io.BytesIO()
    with wave.open(raw, "wb") as wav:
        model.synthesize_wav(text, wav, config)
    raw.seek(0)
    rate, voice = wavfile.read(raw)
    # Rational approximation avoids a huge FIR filter for non-integral tunings.
    from fractions import Fraction
    ratio = Fraction(HZ / (rate*pitch)).limit_denominator(750)
    x = signal.resample_poly(voice.astype("f") / 32768, ratio.numerator, ratio.denominator)
    x = filter_wave(filter_wave(x, 64, "highpass"), 9210)
    if character in ("Anubis", "Cobra guardian"):
        x += .13 * filter_wave(x, 289)
    x += .086 * filter_wave(filter_wave(x, 1400, "highpass"), 3580)
    x = ramp(x, .006, .03)
    score = Score(.028 + len(x)/HZ + tail*.43, sum(map(ord, character)), False)
    score.put(.028, x)
    score.write(OUT/(key+".ogg"), -18.4, wet, tail, 10200, fade=.098)


def install():
    for key in LINES:
        if not (TARGET / (key + ".ogg.meta")).is_file() or not (OUT / (key + ".ogg")).is_file():
            raise FileNotFoundError(key)
    lines = [{"id": key, "speaker": role, "text": text} for key, (role, text) in LINES.items()]
    if json.loads((OUT / "lines.json").read_text(encoding="utf-8")) != {"lines": lines}:
        raise ValueError("Render all takes after changing the dialogue")
    # Manually recorded dialogue has no Piper role or generated take.
    # Retain its caption and audio when refreshing the synthetic cast.
    captions = TARGET / "lines.json"
    extra = [row for row in json.loads(captions.read_text(encoding="utf-8"))["lines"]
             if row["id"] not in LINES] if captions.exists() else []
    for key in LINES:
        name = key + ".ogg"
        shutil.copyfile(OUT / name, TARGET / name)
    captions.write_text(json.dumps({"lines": lines + extra}, indent=2) + "\n", encoding="utf-8")


def main():
    args = argparse.ArgumentParser(description=__doc__)
    args.add_argument("--install", action="store_true")
    args.add_argument("lines", nargs="*")
    options = args.parse_args()
    if options.install:
        if options.lines:
            args.error("Install a complete recording session")
        install()
        return
    if set(options.lines) - LINES.keys():
        args.error("Unknown line ID")
    onnxruntime.set_seed(8963)
    speakers = {}
    subtitles = []
    for key, (role, text) in LINES.items():
        if options.lines and key not in options.lines:
            continue
        model = CHARACTERS[role][0]
        if model not in speakers:
            speakers[model] = PiperVoice.load(model_path(model))
        render(speakers[model], key, role, text)
        subtitles.append({"id": key, "speaker": role, "text": text})
    if len(subtitles) == len(LINES):
        (OUT / "lines.json").write_text(json.dumps({"lines": subtitles}, indent=2) + "\n", encoding="utf-8")


if __name__ == "__main__":
    main()
