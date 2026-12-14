"""Fetch the exact CC0 instrument recordings used for the Pyramid 3D score."""
import argparse
import concurrent.futures
import hashlib
from pathlib import Path
import time
from urllib.parse import quote
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parent
CACHE = ROOT.parents[1] / "Builds" / "AudioSources"
SOURCES = {
    "vcsl": ("sgossner/VCSL", "c1ea7bcc3c7309650ab0da9d15c9cd1fbc4a4c7e"),
    "vsco": ("sgossner/VSCO-2-CE", "440300901dfe9275fd84e0b7763af1f8443ae62e"),
}


def recordings():
    for line in (ROOT / "instruments.tsv").read_text(encoding="utf-8").splitlines():
        family, collection, digest, remote = line.split("\t")
        repo, version = SOURCES[collection]
        if not family.isalpha() or not remote.endswith(".wav") or ".." in remote:
            raise ValueError(remote)
        url = f"https://raw.githubusercontent.com/{repo}/{version}/{quote(remote)}"
        yield CACHE / family / Path(remote).name, digest, url


def hash_blob(data):
    return hashlib.sha1(b"blob %d\0" % len(data) + data).hexdigest()


def fetch(row, offline):
    path, expected, url = row
    if path.exists():
        if hash_blob(path.read_bytes()) != expected:
            raise ValueError(f"Unexpected local sample. Left untouched: {path}")
        return
    if offline:
        raise FileNotFoundError(path)
    path.parent.mkdir(exist_ok=True, parents=True)
    for attempt in range(3):
        try:
            with urlopen(url, timeout=40) as response:
                data = response.read(32 * 1024 * 1024)
            if hash_blob(data) != expected:
                raise ValueError(f"Unexpected content from {url}")
            break
        except OSError:
            if attempt == 2:
                raise
            time.sleep(attempt + 1)
    with path.open("xb") as f:
        f.write(data)


def check(offline=True):
    files = list(recordings())
    if not files or len({p for p, _, _ in files}) != len(files):
        raise ValueError("Missing or duplicate recordings")
    with concurrent.futures.ThreadPoolExecutor(max_workers=6) as threads:
        for n, _ in enumerate(threads.map(lambda row: fetch(row, offline), files), 1):
            if n % 20 == 0 or n == len(files):
                print(f"Verified {n}/{len(files)}", flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--offline", action="store_true", help="Validate local files only")
    check(parser.parse_args().offline)
