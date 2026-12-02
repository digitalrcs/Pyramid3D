# make_weapon_textures.py
# Version 2.7: surface textures for the weapons, so they match the detail of
# the rest of the game. Run from the Game3D folder:
#
#   python ArtSource/make_weapon_textures.py
#
# Two kinds of texture are saved to Assets/Resources/Textures:
#
#   1. Scanned CC0 textures from Poly Haven (public domain, no attribution
#      required): walnut for the gun stocks, old grained wood for shafts and
#      hafts, brown leather for grip wraps, and coarse hessian for cord
#      bindings. For each one we keep the colour map, the normal map, and a
#      "mask" map (HDRP: red = metal, green = occlusion, alpha = smoothness).
#
#   2. Our own worn metal, drawn here with random numbers: a pale colour map
#      with grime in the low spots, a normal map with fine scratches and small
#      hammer dents, and a mask with full metal and smoothness that varies
#      with the scratches. The game tints it for steel, bronze, brass and gold.
#
# The sources are listed in ArtSource/LICENSES-weapon-textures.md.

import io
import json
import os
import urllib.request

import numpy as np
from PIL import Image, ImageFilter, ImageOps

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Resources", "Textures")
HEADERS = {"User-Agent": "texture-fetch/1.0"}
SIZE = 1024          # 1k is plenty for hand-held objects and keeps the Low preset light.

# Game name -> Poly Haven asset id.
SCANS = {
    "walnut": "dark_wood",                  # Gun stocks and grips: rich, dark, straight grain.
    "oldwood": "wood_table_worn",          # Spear shaft, axe haft, bow limbs, shield board.
    "leather": "brown_leather",             # Leather grip wraps.
    "cord": "hessian_230",                  # Cord and twine bindings.
}


def get(url):
    with urllib.request.urlopen(urllib.request.Request(url, headers=HEADERS), timeout=90) as response:
        return response.read()


def fetch(name, asset):
    files = json.loads(get("https://api.polyhaven.com/files/" + asset))
    info = json.loads(get("https://api.polyhaven.com/info/" + asset))

    def image(key):
        if key not in files:
            return None
        return Image.open(io.BytesIO(get(files[key]["1k"]["jpg"]["url"])))

    colour = image("Diffuse").convert("RGB").resize((SIZE, SIZE))
    if name == "walnut":
        # The scan is reddish; take some of the red out so it reads as oiled walnut.
        from PIL import ImageEnhance
        colour = ImageEnhance.Color(colour).enhance(0.6)
    colour.save(os.path.join(OUT, name + "_diff.jpg"), quality=92)
    normal = image("nor_gl")
    if normal is not None:
        normal.convert("RGB").resize((SIZE, SIZE)).save(os.path.join(OUT, name + "_nor.jpg"), quality=95)
    rough = image("Rough")
    rough = rough.convert("L").resize((SIZE, SIZE)) if rough is not None else Image.new("L", (SIZE, SIZE), 180)
    ao = image("AO")
    ao = ao.convert("L").resize((SIZE, SIZE)) if ao is not None else Image.new("L", (SIZE, SIZE), 255)
    black = Image.new("L", (SIZE, SIZE), 0)
    Image.merge("RGBA", (black, ao, black, ImageOps.invert(rough))).save(os.path.join(OUT, name + "_mask.png"))
    authors = ", ".join(info.get("authors", {}).keys())
    print("Saved", name, "from", asset)
    return "| %s | [%s](https://polyhaven.com/a/%s) | %s | CC0 |" % (name, info.get("name", asset), asset, authors)


# ----- Our own worn metal -----

def blur(a, radius):
    img = Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8))
    return np.asarray(img.filter(ImageFilter.GaussianBlur(radius)), dtype=np.float32) / 255.0


def tileable_noise(rng, cells):
    """Smooth random noise that repeats at the edges (a small random grid, enlarged)."""
    grid = rng.random((cells, cells)).astype(np.float32)
    big = np.tile(grid, (3, 3))
    img = Image.fromarray((big * 255).astype(np.uint8)).resize((SIZE * 3, SIZE * 3), Image.BICUBIC)
    a = np.asarray(img, dtype=np.float32)[SIZE:2 * SIZE, SIZE:2 * SIZE] / 255.0
    return a


def scratches(rng, count, length, width):
    """A height map of thin straight scratches running mostly one way, wrapping at the edges."""
    a = np.zeros((SIZE, SIZE), np.float32)
    for _ in range(count):
        x, y = rng.random() * SIZE, rng.random() * SIZE
        angle = rng.normal(0.35, 0.5)
        steps = int(rng.uniform(0.3, 1.0) * length)
        dx, dy = np.cos(angle), np.sin(angle)
        depth = rng.uniform(0.3, 1.0)
        for s in range(steps):
            px, py = int(x + dx * s) % SIZE, int(y + dy * s) % SIZE
            a[py, px] = max(a[py, px], depth)
            if width > 1:
                a[py, (px + 1) % SIZE] = max(a[py, (px + 1) % SIZE], depth * 0.6)
    return a


def dents(rng, count):
    """Small round hammer marks, as on beaten bronze."""
    a = np.zeros((SIZE, SIZE), np.float32)
    yy, xx = np.mgrid[0:SIZE, 0:SIZE]
    for _ in range(count):
        cx, cy, r = rng.random() * SIZE, rng.random() * SIZE, rng.uniform(6, 22)
        dx = (xx - cx + SIZE / 2) % SIZE - SIZE / 2
        dy = (yy - cy + SIZE / 2) % SIZE - SIZE / 2
        d = np.sqrt(dx * dx + dy * dy) / r
        a += np.clip(1 - d * d, 0, 1) * rng.uniform(0.3, 1.0)
    return a


def normal_from_height(h, strength):
    gy, gx = np.gradient(h)
    nx, ny, nz = -gx * strength, gy * strength, np.ones_like(h)
    length = np.sqrt(nx * nx + ny * ny + nz * nz)
    rgb = np.stack([nx / length, ny / length, nz / length], -1) * 0.5 + 0.5
    return Image.fromarray(np.clip(rgb * 255, 0, 255).astype(np.uint8), "RGB")


def make_metal():
    rng = np.random.default_rng(27)
    grime = tileable_noise(rng, 6) * 0.6 + tileable_noise(rng, 24) * 0.4          # Where dirt has settled.
    fine = scratches(rng, 2600, 160, 1)                                            # Fine use marks.
    deep = scratches(rng, 140, 300, 2)                                             # A few deeper gouges.
    hammer = blur(np.clip(dents(rng, 420) / 2.0, 0, 1), 2)                         # Beaten metal.
    height = -hammer * 0.25 - blur(fine, 0.6) * 0.25 - blur(deep, 1.0) * 0.6      # Dents and scratches are cut in.

    # Colour: pale (the game tints it), darker grime in patches, scratches bright.
    shade = 0.86 - np.clip(grime - 0.5, 0, 1) * 0.45 + blur(fine, 0.5) * 0.1 + blur(deep, 0.8) * 0.08
    rgb = np.stack([shade, shade * 0.985, shade * 0.97], -1)
    Image.fromarray(np.clip(rgb * 255, 0, 255).astype(np.uint8), "RGB").save(os.path.join(OUT, "metal_diff.jpg"), quality=92)
    normal_from_height(height, 10.0).save(os.path.join(OUT, "metal_nor.png"))

    # Mask: fully metal; occlusion from the dents and grime; smoothness lower in grime, higher on fresh scratches.
    occlusion = 1 - np.clip(grime - 0.55, 0, 1) * 0.6
    smooth = 0.75 - np.clip(grime - 0.45, 0, 1) * 0.45 + blur(fine, 0.5) * 0.2 + blur(deep, 0.8) * 0.15
    mask = np.stack([np.ones_like(smooth), occlusion, np.zeros_like(smooth), smooth], -1)
    Image.fromarray(np.clip(mask * 255, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, "metal_mask.png"))
    print("Saved metal (our own)")


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    rows = [fetch(name, asset) for name, asset in SCANS.items()]
    make_metal()
    rows.append("| metal | Drawn by ArtSource/make_weapon_textures.py | Pyramid 3D | Our own |")
    with open(os.path.join(ROOT, "ArtSource", "LICENSES-weapon-textures.md"), "w", encoding="utf-8") as file:
        file.write("# Weapon texture sources (version 2.7)\n\nThe scanned textures are CC0 (public domain) from Poly Haven. The metal is our own.\n\n")
        file.write("| Game texture | Source | Authors | Licence |\n| --- | --- | --- | --- |\n")
        file.write("\n".join(rows) + "\n")
