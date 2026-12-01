# fetch_intro_music.py
# Downloads the CC0 (public domain) music for the intro cinematic from
# OpenGameArt into Assets/Resources/Music/music_intro.ogg. The track's page
# is checked for a CC0 licence first. ffmpeg converts it to OGG, trims it to
# about 70 seconds if it is longer (fading out), and normalises its loudness.
# The source is appended to ArtSource/LICENSES-music.md.
#
#   python ArtSource/fetch_intro_music.py
#
# Track: "Desert Mystic (dynastic Egyptian theme)" by PolygonDan, version 3
# ("a more powerful ending"), about 56 seconds. The page offers a zip of
# three versions, so the chosen file is taken out of the zip.

import io
import os
import re
import subprocess
import tempfile
import urllib.request
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
PAGE = "https://opengameart.org/content/desertmystic-dynastic-egyptian-theme-cc0"
DOWNLOAD = "https://opengameart.org/sites/default/files/Desert_Mystic%20By%20Polygondan.zip"
FILE_IN_ZIP = "Desert Mystic3.mp3"
TITLE = "Desert Mystic (dynastic Egyptian theme), version 3"
AUTHOR = "PolygonDan"
TARGET = os.path.join(ROOT, "Assets", "Resources", "Music", "music_intro.ogg")
MAX_SECONDS = 70.0       # longer tracks are cut to this length
FADE_SECONDS = 4.0
USER_AGENT = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/120 Safari/537.36"


def fetch(url):
    request = urllib.request.Request(url, headers={"User-Agent": USER_AGENT})
    with urllib.request.urlopen(request, timeout=120) as response:
        return response.read()


def page_is_cc0(url):
    """True when the page's "License(s)" field lists CC0."""
    html = fetch(url).decode("utf-8", "ignore")
    start = html.find("field-name-field-art-licenses")
    if start < 0:
        return False
    text = re.sub(r"<[^>]+>", " ", html[start:start + 2000])
    licences = text.split("License(s):", 1)[-1].split("Collections:", 1)[0]
    return "CC0" in licences


def duration(path):
    out = subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", path],
                         capture_output=True, text=True, check=True)
    return float(out.stdout.strip())


def convert(source, target):
    """MP3 -> normalised OGG; trims long tracks to MAX_SECONDS and fades the end."""
    full = duration(source)
    length = min(full, MAX_SECONDS)
    fade = FADE_SECONDS if full > MAX_SECONDS else 0.3     # keep a natural ending intact
    filters = "loudnorm=I=-16:TP=-1.5:LRA=11,afade=t=out:st=%.2f:d=%.2f" % (length - fade, fade)
    subprocess.run(["ffmpeg", "-y", "-loglevel", "error", "-i", source, "-t", "%.2f" % length, "-af", filters,
                    "-ar", "44100", "-c:a", "libvorbis", "-q:a", "6", target], check=True)


def add_licence_row():
    path = os.path.join(ROOT, "ArtSource", "LICENSES-music.md")
    row = "| music_intro | [%s](%s) | %s | CC0 |" % (TITLE, PAGE, AUTHOR)
    text = open(path, encoding="utf-8").read() if os.path.exists(path) else ""
    if "| music_intro |" in text:
        return
    with open(path, "a", encoding="utf-8") as file:
        file.write(("" if text.endswith("\n") or not text else "\n") + row + "\n")


if __name__ == "__main__":
    if not page_is_cc0(PAGE):
        raise SystemExit("The page no longer lists CC0; not downloading: " + PAGE)
    data = zipfile.ZipFile(io.BytesIO(fetch(DOWNLOAD))).read(FILE_IN_ZIP)
    os.makedirs(os.path.dirname(TARGET), exist_ok=True)
    with tempfile.NamedTemporaryFile(suffix=".mp3", delete=False) as temp:
        temp.write(data)
    try:
        convert(temp.name, TARGET)
    finally:
        os.remove(temp.name)
    add_licence_row()
    print("Saved %s (%.1f s)" % (TARGET, duration(TARGET)))
