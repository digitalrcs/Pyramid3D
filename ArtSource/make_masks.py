# make_masks.py
# HDRP reads ambient occlusion and smoothness from one "mask map" texture
# (red = metal, green = occlusion, blue = detail, alpha = smoothness). This
# script downloads each Poly Haven texture's roughness map and combines it
# with the occlusion map already saved by fetch_textures.py into
# Assets/Resources/Textures/<name>_mask.png. Run after fetch_textures.py:
#
#   python ArtSource/make_masks.py

import io
import json
import os
import urllib.request

from PIL import Image, ImageOps

from fetch_textures import TEXTURES, OUT, HEADERS


def get(url):
    with urllib.request.urlopen(urllib.request.Request(url, headers=HEADERS), timeout=60) as response:
        return response.read()


if __name__ == "__main__":
    for name, asset in TEXTURES.items():
        files = json.loads(get("https://api.polyhaven.com/files/" + asset))
        rough = Image.open(io.BytesIO(get(files["Rough"]["2k"]["jpg"]["url"]))).convert("L")
        ao_path = os.path.join(OUT, name + "_ao.jpg")
        occlusion = Image.open(ao_path).convert("L") if os.path.exists(ao_path) else Image.new("L", rough.size, 255)
        occlusion = occlusion.resize(rough.size)
        black = Image.new("L", rough.size, 0)
        smooth = ImageOps.invert(rough)
        Image.merge("RGBA", (black, occlusion, black, smooth)).save(os.path.join(OUT, name + "_mask.png"))
        print("Saved", name + "_mask.png")
