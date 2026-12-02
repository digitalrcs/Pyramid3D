# make_blood.py
# Paints the blood decal textures in code (no downloads): splashes with
# flung droplets, a pooled stain, and wall spatter with running drips.
# White with darker edges and alpha for coverage, so the game can tint them
# (red blood, green ichor, dark resin). Writes Assets/Resources/Textures/blood_*.png
#
#   python ArtSource/make_blood.py

import os

import numpy as np
from PIL import Image, ImageFilter

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "Assets", "Resources", "Textures")
SIZE = 512
rng = np.random.default_rng(31)
yy, xx = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)


def noise(scale, octaves=4):
    """Smooth value noise in 0..1."""
    total = np.zeros((SIZE, SIZE), np.float32)
    amp, norm = 1.0, 0.0
    for o in range(octaves):
        cells = max(2, int(scale * (2 ** o)))
        grid = rng.random((cells + 1, cells + 1)).astype(np.float32)
        img = Image.fromarray((grid * 255).astype(np.uint8)).resize((SIZE, SIZE), Image.BICUBIC)
        total += np.asarray(img, np.float32) / 255.0 * amp
        norm += amp
        amp *= 0.5
    return total / norm


def blob(cx, cy, radius, wobble, n):
    """A soft-edged blob whose outline wobbles with noise."""
    angle = np.arctan2(yy - cy, xx - cx)
    dist = np.hypot(xx - cx, yy - cy)
    edge = radius * (1 + wobble * (n - 0.5) * 2.6 + 0.04 * np.sin(angle * rng.integers(3, 7) + rng.random() * 6))
    return np.clip((edge - dist) / 3.0, 0, 1)


def finish(alpha, name, streaks=None):
    alpha = np.clip(alpha, 0, 1)
    # Thicker blood is darker in the middle; thin edges are lighter.
    body = Image.fromarray((alpha * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(6))
    depth = np.asarray(body, np.float32) / 255.0
    shade = 0.55 + 0.45 * (1 - depth) + (noise(18, 3) - 0.5) * 0.15
    if streaks is not None: shade = np.minimum(shade, 1 - streaks * 0.3)
    rgb = np.clip(np.stack([shade] * 3, -1), 0, 1)
    rgba = np.dstack([rgb, alpha]) * 255
    Image.fromarray(rgba.astype(np.uint8), "RGBA").save(os.path.join(OUT, name + ".png"))
    print("Saved", name)


def splash(index):
    n = noise(3, 6)
    alpha = blob(SIZE / 2, SIZE / 2, SIZE * rng.uniform(0.16, 0.22), 0.45, n)
    # Flung droplets and short streaks radiating from the centre.
    for _ in range(rng.integers(40, 70)):
        angle = rng.random() * np.pi * 2
        dist = SIZE * rng.uniform(0.2, 0.46)
        r = rng.uniform(2, 9) * (1.2 - dist / SIZE)
        cx, cy = SIZE / 2 + np.cos(angle) * dist, SIZE / 2 + np.sin(angle) * dist
        alpha = np.maximum(alpha, np.clip((r - np.hypot(xx - cx, yy - cy)) / 1.5, 0, 1))
        if rng.random() < 0.35:   # A tail pointing back toward the centre.
            for t in np.linspace(0, 1, 12):
                tx, ty = cx - np.cos(angle) * t * r * 4, cy - np.sin(angle) * t * r * 4
                alpha = np.maximum(alpha, np.clip((r * (1 - t) * 0.8 - np.hypot(xx - tx, yy - ty)) / 1.2, 0, 1))
    finish(alpha, "blood_splat_%d" % index)


def pool():
    n = noise(4, 5)
    alpha = blob(SIZE / 2, SIZE / 2, SIZE * 0.36, 0.3, n)
    for _ in range(6):   # Lobes where it spread unevenly.
        angle = rng.random() * np.pi * 2
        cx, cy = SIZE / 2 + np.cos(angle) * SIZE * 0.22, SIZE / 2 + np.sin(angle) * SIZE * 0.22
        alpha = np.maximum(alpha, blob(cx, cy, SIZE * rng.uniform(0.08, 0.14), 0.3, n))
    finish(alpha, "blood_pool")


def drips():
    n = noise(8, 4)
    alpha = blob(SIZE / 2, SIZE * 0.3, SIZE * 0.17, 0.5, n)
    streaks = np.zeros((SIZE, SIZE), np.float32)
    for _ in range(rng.integers(5, 9)):   # Runs of blood down a wall (down is +y in the image).
        x = SIZE / 2 + rng.uniform(-0.15, 0.15) * SIZE
        length = SIZE * rng.uniform(0.25, 0.6)
        width = rng.uniform(3, 7)
        run = (np.abs(xx - x - np.sin(yy * 0.05) * 3) < width) & (yy > SIZE * 0.3) & (yy < SIZE * 0.3 + length)
        alpha = np.maximum(alpha, run.astype(np.float32))
        tip = np.clip((width * 1.6 - np.hypot(xx - x, yy - (SIZE * 0.3 + length))) / 1.5, 0, 1)
        alpha = np.maximum(alpha, tip)
        streaks = np.maximum(streaks, run.astype(np.float32))
    finish(alpha, "blood_drips", streaks)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    for i in range(1, 5): splash(i)
    pool()
    drips()
