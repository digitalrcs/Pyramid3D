# make_camp_textures.py
# Version 2.11: textures for Oklahoma Smith's camp in the opening film. Our own artwork,
# drawn from noise (nothing copied from photos). Each one is written to
# Assets/Resources/Textures as NAME_diff.png (colour), NAME_nor.png (surface bumps, OpenGL
# normal map) and NAME_mask.png (HDRP mask: R metallic, G crevice shading, B 1, A smoothness),
# the same form as the other textures, and all of them tile seamlessly.
#
#   palm_bark   a date palm trunk: rows of old leaf bases, cut off, offset row by row, with
#               fibre between them. One repeat goes once round the trunk and 0.6 m up it.
#   palm_leaf   one leaflet of a frond: across the texture is across the leaflet, up the
#               texture runs from its base to its tip; a pale midrib, fine veins, yellowing
#               at the base and a darker tip.
#   palm_dry    the same leaflet dead and dried: grey-brown and split.
#   canvas      heavy tent canvas: a woven texture with dust and weather stains.
#   rock        the fire-ring stones: mottled, pitted sandstone.
#
# Run:  python ArtSource/make_camp_textures.py

import os

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "Assets", "Resources", "Textures")
rng = np.random.default_rng(1936)


def tiling_noise(size, scale, stretch_x=1.0, stretch_y=1.0):
    """Seamless noise with detail up to 'scale' cycles per texture. A stretch above 1 smooths
    that direction, making streaks that run along it."""
    white = rng.standard_normal((size, size))
    fy = np.fft.fftfreq(size)[:, None] * size * stretch_y
    fx = np.fft.fftfreq(size)[None, :] * size * stretch_x
    keep = np.exp(-((fx * fx + fy * fy) / (scale * scale)))
    field = np.real(np.fft.ifft2(np.fft.fft2(white) * keep))
    return (field - field.mean()) / (field.std() + 1e-9)


def save(name, array):
    # The arrays are drawn with row 0 at the bottom (texture V = 0), so flip them for the file.
    Image.fromarray(np.flipud(np.clip(array * 255, 0, 255).astype(np.uint8))).save(os.path.join(OUT, name))
    print("wrote", name)


def save_set(name, colour, height, occlusion, smooth, bump=10.0):
    """Writes the colour, the normal map made from the height, and the mask map."""
    save(name + "_diff.png", colour)
    dy, dx = np.gradient(height)
    nx, ny, nz = -dx * bump, -dy * bump, np.ones_like(height)
    length = np.sqrt(nx * nx + ny * ny + nz * nz)
    save(name + "_nor.png", np.stack([nx / length, ny / length, nz / length], axis=-1) * 0.5 + 0.5)
    zero = np.zeros_like(height)
    save(name + "_mask.png", np.stack([zero, np.clip(zero + occlusion, 0, 1), zero + 1, np.clip(zero + smooth, 0, 1)], axis=-1))


def grid(size):
    """x and y from 0 to 1 across the texture; y = 0 is the bottom (texture V = 0)."""
    y, x = np.mgrid[0:size, 0:size] / size
    return x, y


def palm_bark():
    size = 1024
    x, y = grid(size)
    # Three rows of leaf bases a repeat, eight round the trunk, every other row offset by half.
    rows, around = 3, 6
    row = np.floor(y * rows)
    fy = (y * rows) % 1.0
    fx = (x * around + row * 0.5) % 1.0
    # Each base is a rounded shield, wider at the top, cut off flat: height falls from its
    # upper edge (which stands out from the trunk) to the fibre below.
    wobble = tiling_noise(size, 30) * 0.05
    across = np.abs(fx - 0.5) * 2
    shield = np.clip(1 - (across / (0.3 + 0.7 * fy + wobble)) ** 3, 0, 1)     # A V, widest at its cut top.
    lip = np.clip((fy - 0.15) / 0.75, 0, 1) ** 1.5             # Stands out most at its cut top.
    base = shield * lip
    fibre = tiling_noise(size, 260, stretch_x=8.0) * 0.5 + 0.5    # Fine fibres running round.
    height = base * 0.8 + fibre * 0.12 * (1 - shield) + tiling_noise(size, 90) * 0.04
    top_cut = np.clip((fy - 0.88) / 0.06, 0, 1) * shield           # The pale sawn face at the top.
    tone = 1 + tiling_noise(size, 6) * 0.08 + tiling_noise(size, 60) * 0.05
    bark = np.array([0.44, 0.36, 0.28]) * tone[..., None]
    fibre_colour = np.array([0.30, 0.22, 0.15]) * (0.8 + 0.4 * fibre)[..., None]
    sawn = np.array([0.62, 0.54, 0.42])
    colour = fibre_colour * (1 - shield[..., None]) + bark * shield[..., None]
    colour = colour * (1 - top_cut[..., None]) + sawn * top_cut[..., None]
    colour *= (0.6 + 0.4 * np.clip(base * 1.4, 0, 1))[..., None]   # Deep shade between the bases.
    save_set("palm_bark", colour, height, 0.35 + 0.65 * np.clip(base * 1.5, 0, 1), 0.15 * shield, bump=14.0)


def leaflet(name, green, base_tint, tip_tint, vary, dry):
    size = 512
    x, y = grid(size)                                    # x across the leaflet, y base (0) to tip (1).
    across = np.abs(x - 0.5) * 2
    midrib = np.clip(1 - across / 0.06, 0, 1)
    veins = (tiling_noise(size, 120, stretch_y=20.0) * 0.5 + 0.5) * 0.6 + 0.4   # Fine veins along the leaflet.
    streaks = tiling_noise(size, 20, stretch_y=12.0)
    colour = np.array(green) * (1 + streaks[..., None] * vary + (veins[..., None] - 0.7) * 0.15)
    base = np.clip(1 - y / 0.25, 0, 1)[..., None]
    tip = np.clip((y - 0.8) / 0.2, 0, 1)[..., None]
    colour = colour * (1 - base) + np.array(base_tint) * base
    colour = colour * (1 - tip * 0.6) + np.array(tip_tint) * tip * 0.6
    colour = colour * (1 - midrib[..., None] * 0.4) + np.array([0.75, 0.72, 0.45]) * midrib[..., None] * 0.4
    colour *= (0.82 + 0.18 * (1 - across ** 4))[..., None]          # Edges a little darker.
    if dry:                                                          # Splits along the dead leaf.
        splits = np.clip((tiling_noise(size, 70, stretch_y=30.0) - 1.6) * 3, 0, 1)
        colour *= (1 - splits * 0.5)[..., None]
    height = midrib * 0.6 - across * 0.2 + veins * 0.08
    save_set(name, colour, height, 0.75 + 0.25 * (1 - across), 0.35 if not dry else 0.1, bump=6.0)


def canvas():
    size = 1024
    x, y = grid(size)
    threads = 160                                         # Threads across one repeat.
    warp = np.sin(x * threads * 2 * np.pi) * 0.5 + 0.5
    weft = np.sin(y * threads * 2 * np.pi) * 0.5 + 0.5
    over = (np.floor(x * threads) + np.floor(y * threads)) % 2
    weave = np.where(over > 0, warp, weft)
    slub = tiling_noise(size, 300, stretch_x=0.1) * 0.5 + tiling_noise(size, 300, stretch_y=0.1) * 0.5
    stain = np.clip(tiling_noise(size, 4) * 0.6 + tiling_noise(size, 14) * 0.4, -2, 2)
    dust = np.clip(tiling_noise(size, 40) - 0.5, 0, None)
    colour = np.array([0.80, 0.73, 0.58]) * (0.9 + 0.1 * weave + 0.04 * slub)[..., None]
    colour *= (1 - np.clip(stain, 0, None) * 0.035)[..., None]
    colour = colour * (1 - dust[..., None] * 0.1) + np.array([0.62, 0.48, 0.32]) * dust[..., None] * 0.1
    height = weave * 0.5 + slub * 0.1
    save_set("canvas", colour, height, 0.8 + 0.2 * weave, 0.08, bump=5.0)


def rock():
    size = 1024
    mottle = tiling_noise(size, 5) * 0.6 + tiling_noise(size, 18) * 0.3 + tiling_noise(size, 80) * 0.1
    grit = tiling_noise(size, 350)
    pits = np.clip((tiling_noise(size, 120) - 1.8) * 1.5, 0, 1)
    cracks = np.clip(1 - np.abs(tiling_noise(size, 10)) * 12, 0, 1) * np.clip(tiling_noise(size, 4), 0, 1)
    colour = np.array([0.56, 0.47, 0.38]) * (1 + mottle * 0.1 + grit * 0.04)[..., None]
    colour *= (1 - pits * 0.4 - cracks * 0.45)[..., None]
    height = mottle * 0.3 + grit * 0.05 - pits * 0.3 - cracks * 0.4
    save_set("rock", colour, height, 0.55 + 0.45 * (1 - pits - cracks * 0.8), 0.18, bump=12.0)


if __name__ == "__main__":
    palm_bark()
    leaflet("palm_leaf", (0.30, 0.38, 0.21), (0.60, 0.56, 0.32), (0.22, 0.28, 0.16), 0.12, False)   # Date palms are grey-green.
    leaflet("palm_dry", (0.50, 0.42, 0.30), (0.55, 0.45, 0.32), (0.38, 0.32, 0.24), 0.2, True)
    canvas()
    rock()
