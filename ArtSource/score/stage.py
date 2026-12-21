"""Validate the finished cues. Pass --install to copy the renders into Unity."""
import argparse
import json
import shutil
import subprocess
from fetch import ROOT

SCORE = ROOT.parents[1] / "Builds" / "Score"
ASSETS = ROOT.parents[1] / "Assets" / "Resources"
SYNC = {"shadow", "cistern", "starlight", "pursuit", "guardian"}
CUES = SYNC | {"court", "return", "threshold"}
EFFECTS = {"arrival_air", "departure_air", "dune", "hearth", "vault", "reservoir", "find", "exchange", "turn", "folio", "seal", "inlay"}
EFFECTS.update("gates counterweight awaken breath1 breath2 breath3 lastbreath".split())
EFFECTS.update(("anubis_arrive", "anubis_return"))
EFFECTS.update("satchel wick impact offering renew resolve charm".split())
EFFECTS.update(f"{surface}{n}" for surface in ("slab", "sand") for n in range(4))


def validate(path):
    data = subprocess.run(["ffprobe", "-loglevel", "error", "-show_streams", "-of", "json", str(path)],
                          capture_output=True, text=True, check=True)
    stream, = json.loads(data.stdout)["streams"]
    if (stream["codec_name"], stream["channels"], stream["sample_rate"]) != ("vorbis", 2, "44100"):
        raise ValueError(f"Unexpected format in {path}")
    duration = {"arrival_air": 63, "departure_air": 61, "return": 61, "threshold": 63}.get(path.stem)
    if duration and (stream["time_base"] != "1/44100" or int(stream["duration_ts"]) != duration*44100):
        raise ValueError(f"{path} must match the {duration} s film")
    if path.stem in SYNC and (stream["time_base"] != "1/44100" or int(stream["duration_ts"]) != 96*44100):
        raise ValueError(f"{path} must be exactly 32 bars at 80 beats per minute")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--install", action="store_true")
    install = parser.parse_args().install
    files = []
    for group, subdir, names in (("Music", "", CUES), ("Sounds", "Effects", EFFECTS)):
        for name in sorted(names):
            dest = ASSETS / group / (name + ".ogg")
            src = SCORE / subdir / dest.name if install else dest
            validate(src)
            if not dest.with_suffix(".ogg.meta").is_file():
                raise FileNotFoundError(f"Missing Unity import settings for {dest}")
            files.append((src, dest))
    if install:
        for src, dest in files:
            shutil.copyfile(src, dest)
    print(f"Verified {len(CUES)} music cues, {len(EFFECTS)} effects, {len(SYNC)} sample-aligned loops.")


if __name__ == "__main__":
    main()
