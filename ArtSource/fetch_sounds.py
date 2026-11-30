# fetch_sounds.py
# Downloads two CC0 (public domain) sound packs by Kenney (https://kenney.nl):
# "Impact Sounds" and "RPG Audio", and copies the recorded sounds the game
# uses into Assets/Resources/Sounds under the game's own names. Sounds that
# are better synthesised (groans, chimes, ambience) come from build_sounds.py.
#
#   python ArtSource/fetch_sounds.py

import http.cookiejar
import io
import json
import os
import re
import urllib.request
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Resources", "Sounds")

# Game sound name -> (pack, file inside the pack's Audio folder).
CHOICES = {
    "footstep0": ("impact-sounds", "footstep_concrete_000.ogg"),
    "footstep1": ("impact-sounds", "footstep_concrete_001.ogg"),
    "footstep2": ("impact-sounds", "footstep_concrete_002.ogg"),
    "sword_hit": ("impact-sounds", "impactPunch_heavy_000.ogg"),
    "punch_hit": ("impact-sounds", "impactPunch_medium_000.ogg"),
    "mummy_strike": ("impact-sounds", "impactSoft_heavy_001.ogg"),
    "bell_strike": ("impact-sounds", "impactBell_heavy_001.ogg"),
    "plank": ("impact-sounds", "impactPlank_medium_000.ogg"),
    "dial_click": ("rpg-audio", "metalLatch.ogg"),
    "sword_draw": ("rpg-audio", "drawKnife1.ogg"),
    "cloth": ("rpg-audio", "cloth1.ogg"),
}

opener = urllib.request.build_opener(urllib.request.HTTPCookieProcessor(http.cookiejar.CookieJar()))
opener.addheaders = [("User-Agent", "Mozilla/5.0 (Pyramid3D sound fetch)")]


def download_pack(pack):
    page = opener.open("https://kenney.nl/assets/" + pack, timeout=60).read().decode("utf-8", "replace")
    download_id = re.search(r"data-download-id='([0-9a-f]+)'", page).group(1)
    request = urllib.request.Request("https://kenney.nl/download-link/" + download_id, headers={"Referer": "https://kenney.nl/assets/" + pack})
    link = json.loads(opener.open(request, timeout=60).read())["url"]
    return zipfile.ZipFile(io.BytesIO(opener.open(link, timeout=120).read()))


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    packs = {}
    for name, (pack, filename) in CHOICES.items():
        if pack not in packs:
            packs[pack] = download_pack(pack)
        data = packs[pack].read("Audio/" + filename)
        # Remove any synthesised version with the same name so Unity loads the recording.
        for old in (name + ".wav", name + ".ogg"):
            path = os.path.join(OUT, old)
            if os.path.exists(path):
                os.remove(path)
        with open(os.path.join(OUT, name + ".ogg"), "wb") as file:
            file.write(data)
        print("Saved", name, "from", pack, filename)

    with open(os.path.join(ROOT, "ArtSource", "LICENSES-sounds.md"), "w", encoding="utf-8") as file:
        file.write("# Sound sources\n\n")
        file.write("Recorded sounds are CC0 (public domain) from Kenney: [Impact Sounds](https://kenney.nl/assets/impact-sounds) "
                   "and [RPG Audio](https://kenney.nl/assets/rpg-audio). All other sounds are synthesised by `build_sounds.py`.\n\n")
        file.write("| Game sound | Pack | File |\n| --- | --- | --- |\n")
        for name, (pack, filename) in CHOICES.items():
            file.write("| %s | %s | %s |\n" % (name, pack, filename))
