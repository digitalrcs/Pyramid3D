# build_voices.py
# Speaks the game's voice lines with Piper, an offline text-to-speech engine,
# then gives each character its own sound (pitch, echo) with ffmpeg. Writes
# Assets/Resources/Voices/<id>.ogg and Assets/Resources/Voices/lines.json
# (the subtitles), and lists sources in ArtSource/LICENSES-voices.md.
#
#   pip install piper-tts
#   python ArtSource/build_voices.py
#
# Only voices whose training recordings are public domain or CC0 are used,
# so the audio can be published with the game:
#   ljspeech (public domain, LJ Speech), norman (public domain, LibriVox),
#   joe (CC0, OHF voice datasets).
# The voice models are downloaded to ArtSource/VoiceModels (not committed).

import json
import os
import subprocess
import tempfile
import urllib.request
import wave

from piper import PiperVoice

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
MODELS = os.path.join(ROOT, "ArtSource", "VoiceModels")
OUT = os.path.join(ROOT, "Assets", "Resources", "Voices")
HF = "https://huggingface.co/rhasspy/piper-voices/resolve/main/en/"

VOICES = {
    "ljspeech": ("en_US/ljspeech/high/en_US-ljspeech-high", "LJ Speech (Keith Ito, Linda Johnson)", "Public domain"),
    "norman": ("en_US/norman/medium/en_US-norman-medium", "LibriVox recordings", "Public domain"),
    "joe": ("en_US/joe/medium/en_US-joe-medium", "OHF voice datasets", "CC0"),
}

# Character -> (voice, pitch in semitones, speaking rate, echo filter or "")
CHARACTERS = {
    "Sacred ibis": ("ljspeech", 4.0, 1.05, "aecho=0.8:0.6:40:0.25"),
    "Stone serpent": ("norman", -2.0, 0.92, "aecho=0.8:0.7:70|140:0.3|0.2"),
    "Anubis": ("joe", -5.0, 0.88, "aecho=0.8:0.75:90|180:0.4|0.25"),
    "Voice of the gate": ("norman", -3.5, 0.9, "aecho=0.85:0.8:120|240:0.45|0.3"),
    "Ra": ("ljspeech", -1.0, 0.95, "aecho=0.8:0.7:60|130:0.35|0.25,chorus=0.6:0.9:50:0.4:0.25:2"),
}

# Line id -> (character, text). The game plays these by id (see Voice.cs).
LINES = {
    "ibis_greet": ("Sacred ibis", "Kraa! I am the sacred ibis of Thoth. None pass beneath my arch while I am hungry."),
    "ibis_need": ("Sacred ibis", "Grain, seeker. Bring me grain from the fields of Osiris, and the arch is yours."),
    "ibis_thanks": ("Sacred ibis", "Ahh, the grain of the river fields. Pass, seeker, and walk in wisdom."),
    "serpent_greet": ("Stone serpent", "Ssso. A living thing. I am the watcher of this hall. Nothing passes my gaze."),
    "serpent_need": ("Stone serpent", "Show me something worthy of my eyes, and perhaps I will look away."),
    "serpent_thanks": ("Stone serpent", "What is this? It is... me. Go, then. I have seen enough."),
    "anubis_wake": ("Anubis", "Who dares climb the stair of the dead? Your heart will be weighed!"),
    "anubis_fall": ("Anubis", "The scales... favour you. The stair is yours."),
    "gate_ask": ("Voice of the gate", "Speak the word that was written, and the way will open."),
    "gate_wrong": ("Voice of the gate", "That is not the word. Read the riddle again."),
    "gate_need": ("Voice of the gate", "Not yet. The relics must rest on the altar, and the guardian must fall."),
    "gate_open": ("Voice of the gate", "The word is true. Climb the stair, seeker, and pass through the light."),
    "ra_rest": ("Ra", "Rest in my light, child of the sun. If you fall, here you will rise again."),
    "gods_throne": ("Voice of the gate", "Set the five gods in their rightful places, and call upon them at the throne."),
}


def download(name, path):
    for ext in (".onnx", ".onnx.json"):
        target = os.path.join(MODELS, os.path.basename(path) + ext)
        if not os.path.exists(target):
            print("Downloading", name, ext)
            urllib.request.urlretrieve(HF + path + ext, target)
    return os.path.join(MODELS, os.path.basename(path) + ".onnx")


def main():
    os.makedirs(MODELS, exist_ok=True)
    os.makedirs(OUT, exist_ok=True)
    voices = {name: PiperVoice.load(download(name, spec[0])) for name, spec in VOICES.items()}
    subtitles = {}
    for line_id, (character, text) in LINES.items():
        voice_name, semitones, rate, echo = CHARACTERS[character]
        voice = voices[voice_name]
        with tempfile.NamedTemporaryFile(suffix=".wav", delete=False) as temp:
            raw = temp.name
        with wave.open(raw, "wb") as wav:
            voice.synthesize_wav(text, wav)
        with wave.open(raw, "rb") as wav:
            rate_hz = wav.getframerate()
        # Pitch: play faster/slower (changes pitch), then correct the speed; then the speaking rate.
        factor = 2 ** (semitones / 12.0)
        tempo = rate / factor
        tempos = []
        while tempo > 2.0: tempos.append("atempo=2.0"); tempo /= 2.0
        while tempo < 0.5: tempos.append("atempo=0.5"); tempo /= 0.5
        tempos.append("atempo=%.4f" % tempo)
        chain = ["asetrate=%d" % int(rate_hz * factor), "aresample=44100"] + tempos
        if echo: chain.append(echo)
        chain += ["highpass=f=70", "loudnorm=I=-16:TP=-1.5", "apad=pad_dur=0.3"]
        target = os.path.join(OUT, line_id + ".ogg")
        subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", raw, "-af", ",".join(chain), "-c:a", "libvorbis", "-q:a", "6", target], check=True)
        os.remove(raw)
        subtitles[line_id] = {"speaker": character, "text": text}
        print("Spoke", line_id)
    with open(os.path.join(OUT, "lines.json"), "w", encoding="utf-8") as file:
        json.dump({"lines": [{"id": k, "speaker": v["speaker"], "text": v["text"]} for k, v in subtitles.items()]}, file, indent=2)
    with open(os.path.join(ROOT, "ArtSource", "LICENSES-voices.md"), "w", encoding="utf-8") as file:
        file.write("# Voices\n\nSpoken by Piper (https://github.com/rhasspy/piper, MIT licence), an offline text-to-speech engine, "
                   "using voice models trained only on public domain or CC0 recordings. Lines written for this game.\n\n")
        file.write("| Piper voice | Recordings | Licence | Used for |\n| --- | --- | --- | --- |\n")
        for name, (path, source, licence) in VOICES.items():
            used = ", ".join(c for c, spec in CHARACTERS.items() if spec[0] == name)
            file.write("| %s | %s | %s | %s |\n" % (os.path.basename(path), source, licence, used))


if __name__ == "__main__":
    main()
