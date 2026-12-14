# fetch_textures.py
# Downloads photo-scanned CC0 textures from Poly Haven (https://polyhaven.com,
# public domain, no attribution required) into a review folder under Builds.
# The tracked scans and hand-maintained licence notes remain untouched.
#
#   python ArtSource/fetch_textures.py
#
# For each texture we keep the colour map, the OpenGL normal map (the
# convention Unity uses) and the ambient occlusion map.

import io
import json
import os
import urllib.request

from PIL import Image, ImageOps

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Builds", "TextureReview")
HEADERS = {"User-Agent": "Pyramid3D-texture-fetch/1.0"}

# Game name -> Poly Haven asset id.
TEXTURES = {
    "wall": "sandstone_blocks_08",          # Cut sandstone blocks for chamber walls.
    "floor": "large_sandstone_blocks_01",   # Worn flagstones for floors and corridors.
    "sand": "sand_01",                      # Wind-blown sand at the desert threshold.
    "linen": "rough_linen",                 # Mummy wrappings (re-tinted below).
    # Version 2.1: a second set for even-numbered levels (Art.TextureSet = 1).
    "wall2": "old_sandstone_02",            # Rough-hewn, weathered sandstone courses.
    "floor2": "red_sandstone_pavement",     # Darker red sandstone paving.
}


def get(url):
    with urllib.request.urlopen(urllib.request.Request(url, headers=HEADERS), timeout=60) as response:
        return response.read()


def fetch(name, asset):
    files = json.loads(get("https://api.polyhaven.com/files/" + asset))
    info = json.loads(get("https://api.polyhaven.com/info/" + asset))
    saved = []
    for key, suffix in (("Diffuse", "diff"), ("nor_gl", "nor"), ("AO", "ao")):
        if key not in files:
            continue
        url = files[key]["2k"]["jpg"]["url"]
        image = Image.open(io.BytesIO(get(url)))
        if name == "linen" and suffix == "diff":
            # The scan is blue cloth; make it aged, yellowed linen.
            grey = ImageOps.grayscale(image)
            image = ImageOps.colorize(grey, black=(70, 58, 40), white=(226, 212, 178))
        path = os.path.join(OUT, "%s_%s.jpg" % (name, suffix))
        image.convert("RGB").save(path, quality=92)
        saved.append(os.path.basename(path))
    authors = ", ".join(info.get("authors", {}).keys())
    print("Saved", name, "from", asset, saved)
    return "| %s | [%s](https://polyhaven.com/a/%s) | %s | CC0 |" % (name, info.get("name", asset), asset, authors)


def exterior(name, asset, resolution):
    # Use the original JPEG bytes at the same scale as the shipped material.
    for source, suffix in (("diff", "diff"), ("nor_gl", "nor")):
        filename = f"{asset}_{source}_{resolution}.jpg"
        payload = get(f"https://dl.polyhaven.org/file/ph-assets/Textures/jpg/{resolution}/{asset}/{filename}")
        with Image.open(io.BytesIO(payload)) as image:
            image.verify()
        with open(os.path.join(OUT, f"{name}_{suffix}.jpg"), "wb") as output:
            output.write(payload)
    print("Saved", name, "from", asset)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=False)
    exterior("drift", "aerial_beach_01", "2k")
    exterior("datebark", "palm_tree_bark", "1k")
    for name, asset in TEXTURES.items():
        print(fetch(name, asset))
    print("Review the maps in", OUT, "and check ArtSource/LICENSES-textures.md before installing them.")
