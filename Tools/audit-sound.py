"""Read-only audio inventory. ffmpeg with the ebur128 and astats filters is required."""
import argparse
import concurrent.futures
import json
import math
from pathlib import Path
import re
import subprocess

RESOURCES = Path(__file__).resolve().parents[1] / "Assets" / "Resources"


def measure(path):
    # A tail of silence includes short menu cues in one 400 ms loudness block.
    command = ["ffmpeg", "-hide_banner", "-nostdin", "-threads", "1", "-i", str(path),
               "-af", "apad=pad_dur=0.45,ebur128=peak=true:framelog=verbose",
               "-f", "null", "-"]
    result = subprocess.run(command, check=True, capture_output=True, text=True, errors="replace")
    report = result.stderr
    summary = report.split("Summary:")[-1]
    def read(label):
        match = re.search(r"\b" + label + r":\s+([-+.\w]+)", summary)
        if not match:
            raise ValueError(f"{path}: missing {label} from ffmpeg")
        n = float(match.group(1))
        return n if math.isfinite(n) else None
    time = re.search(r"Duration: (\d+):(\d+):([\d.]+)", report)
    seconds = int(time[1]) * 3600 + int(time[2]) * 60 + float(time[3])
    return dict(path=path.as_posix(), seconds=round(seconds, 3),
                lufs=read("I"), lra=read("LRA"), peak=read("Peak"))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("paths", type=Path, nargs="*")
    parser.add_argument("--json", type=Path)
    args = parser.parse_args()
    roots = args.paths or [RESOURCES / group for group in ("Music", "Sounds", "Voices")]
    paths = sorted(file for root in roots for file in (root.rglob("*") if root.is_dir() else [root])
                   if file.suffix.lower() in {".wav", ".ogg", ".flac", ".mp3", ".mp4"})
    if not paths:
        parser.error("No audio to measure")
    with concurrent.futures.ThreadPoolExecutor(max_workers=4) as workers:
        data = list(workers.map(measure, paths))
    print("      s   LUFS  LRA   dBTP  Asset")
    for row in data:
        print(f"{row['seconds']:7} {str(row['lufs']):>6} {row['lra']:4} "
              f"{str(row['peak']):>6}  {Path(row['path']).name}")
    if args.json:
        args.json.write_text(json.dumps(data, indent=2), encoding="utf-8")
    if any(not row['seconds'] or row["peak"] is None for row in data):
        raise SystemExit("Found an empty or silent asset")


if __name__ == "__main__":
    main()
