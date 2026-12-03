# make_limestone.py
# Version 2.10: the weathered limestone casing of the pyramid in the opening film.
# Our own artwork, drawn from noise (nothing copied from photos). Writes three tiling
# textures to Assets/Resources/Textures, in the same form as the photo-scanned ones:
#
#   limestone_diff.png   colour: pale warm limestone, mottled, with darker weathering
#                        streaks running down the face, small pits and dark joints
#   limestone_nor.png    surface bumps (OpenGL normal map, as Unity expects)
#   limestone_mask.png   HDRP mask map: R metallic (0), G crevice shading, B 1, A smoothness
#
# One texture repeat covers 4 x 4 metres of the pyramid (UV_TILE in build_intro.py): two
# courses of great casing blocks two metres high, two blocks across each course, offset course
# by course like real masonry. All noise is made with a Fourier filter, so it tiles seamlessly.
#
# Run:  python ArtSource/make_limestone.py

import os

import numpy as np
from PIL import Image

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "Assets", "Resources", "Textures")
SIZE = 2048
rng = np.random.default_rng(1936)


def tiling_noise(scale, stretch_y=1.0):
    """Seamless noise: white noise with its fine detail filtered away above 'scale' (cycles
    per texture). stretch_y > 1 makes streaks that run up and down the face."""
    white = rng.standard_normal((SIZE, SIZE))
    fy = np.fft.fftfreq(SIZE)[:, None] * SIZE * stretch_y
    fx = np.fft.fftfreq(SIZE)[None, :] * SIZE
    radius = np.sqrt(fx * fx + fy * fy)
    keep = np.exp(-(radius / scale) ** 2)
    field = np.real(np.fft.ifft2(np.fft.fft2(white) * keep))
    return (field - field.mean()) / (field.std() + 1e-9)


def blocks():
    """The joints between the casing blocks: 0 in a joint, 1 on a block face. Also an id per
    block, so each block can be a slightly different shade."""
    y, x = np.mgrid[0:SIZE, 0:SIZE] / SIZE          # 0..1 across one tile (4 metres)
    course = np.floor(y * 2)                        # Two courses of two metres.
    shifted = x * 2 + course * 0.5                  # Two blocks a course, offset by half.
    column = np.floor(shifted) % 2
    fy = (y * 2) % 1.0
    fx = shifted % 1.0
    # Distance to the nearest joint, in metres; joints wander a little, like hand-cut stone.
    wobble = tiling_noise(24) * 0.004
    edge = np.minimum(np.minimum(fy, 1 - fy) * 2.0, np.minimum(fx, 1 - fx) * 2.0) + wobble
    joint = np.clip((edge - 0.004) / 0.012, 0, 1)   # About a centimetre wide, with a soft lip.
    block_id = (course * 2 + column) % 12
    return joint, block_id


def save(name, array, mode):
    Image.fromarray(np.clip(array * 255, 0, 255).astype(np.uint8)).save(os.path.join(OUT, name))
    print("wrote", name)


def main():
    joint, block_id = blocks()
    mottle = tiling_noise(6) * 0.6 + tiling_noise(20) * 0.3 + tiling_noise(90) * 0.1
    streaks = tiling_noise(40, stretch_y=10.0)                    # Long vertical stains.
    grit = tiling_noise(400)
    pits = np.clip((tiling_noise(160) - 2.4) * 1.5, 0, 1)         # Small dark holes.

    # Each block a little different in tone, as blocks came from different beds of stone.
    tone_of_block = rng.uniform(-0.05, 0.05, 12)
    tone = tone_of_block[block_id.astype(int)]

    base = np.array([0.80, 0.72, 0.60])                           # Pale warm limestone.
    light = 1.0 + tone[..., None] + mottle[..., None] * 0.045 + grit[..., None] * 0.02
    light = light - np.clip(streaks, 0, None)[..., None] * 0.03   # Weathering runs down the stone.
    colour = base * light
    stain = np.array([0.62, 0.52, 0.40])                          # Iron-brown in the streaks.
    weight = np.clip(streaks * 0.12, 0, 0.2)[..., None]
    colour = colour * (1 - weight) + stain * weight
    colour *= 1 - pits[..., None] * 0.45
    colour *= (0.55 + 0.45 * joint)[..., None]                    # Dark, dusty joints.
    save("limestone_diff.png", colour, "RGB")

    # Height: the joints are cut in, pits are cut in, the face is gently uneven.
    height = joint * 0.6 + mottle * 0.05 + grit * 0.012 - pits * 0.25
    dy, dx = np.gradient(height)
    strength = 18.0
    nx, ny, nz = -dx * strength, dy * strength, np.ones_like(height)
    length = np.sqrt(nx * nx + ny * ny + nz * nz)
    normal = np.stack([nx / length, ny / length, nz / length], axis=-1) * 0.5 + 0.5
    save("limestone_nor.png", normal, "RGB")

    occlusion = np.clip(0.35 + 0.65 * joint - pits * 0.4, 0, 1)
    smooth = np.clip(0.22 + mottle * 0.03 - pits * 0.1, 0, 1) * joint
    mask = np.stack([np.zeros_like(occlusion), occlusion, np.ones_like(occlusion), smooth], axis=-1)
    save("limestone_mask.png", mask, "RGBA")


if __name__ == "__main__":
    main()
