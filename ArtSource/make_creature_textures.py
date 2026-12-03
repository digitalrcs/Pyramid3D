# make_creature_textures.py
# Version 2.8: surface textures for the enemies' skin, bone and fur, so their faces
# show pores, wrinkles, cracks and hair instead of flat colour. All drawn here with
# random numbers (our own work, no outside sources). Run from the Game3D folder:
#
#   python ArtSource/make_creature_textures.py
#
# Each texture is saved to Assets/Resources/Textures as three files, like the weapons:
#   NAME_diff.jpg  colour (pale where the game tints it)
#   NAME_nor.png   normal map (the small bumps and cuts)
#   NAME_mask.png  HDRP mask: red = metal (none), green = occlusion, alpha = smoothness
#
#   bone        old yellowed bone: pores, hairline cracks, brown stains in the hollows
#   mummy_skin  dried, shrunken skin: deep wrinkles, a crackle of splits, dark creases
#   jackal      short black fur for Anubis: fine strands running one way, grey tips
#   linen_dark  old resin-stained wrappings: woven threads, dark blotches

import os

import numpy as np
from PIL import Image

from make_weapon_textures import OUT, SIZE, blur, normal_from_height, tileable_noise, scratches


def save(name, colour, height, strength, occlusion, smooth):
    """Writes the three maps for one texture."""
    Image.fromarray(np.clip(colour * 255, 0, 255).astype(np.uint8), "RGB").save(os.path.join(OUT, name + "_diff.jpg"), quality=92)
    normal_from_height(height, strength).save(os.path.join(OUT, name + "_nor.png"))
    zero = np.zeros_like(smooth)
    mask = np.stack([zero, occlusion, zero, smooth], -1)
    Image.fromarray(np.clip(mask * 255, 0, 255).astype(np.uint8), "RGBA").save(os.path.join(OUT, name + "_mask.png"))
    print("Saved", name)


def cells(rng, count):
    """Crackle lines: the edges between random cells (distance to the nearest point minus the
    second nearest, wrapping at the edges). Returns 0 on a crack and rises toward 1 inside a cell."""
    yy, xx = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
    near1 = np.full((SIZE, SIZE), 1e9, np.float32)
    near2 = np.full((SIZE, SIZE), 1e9, np.float32)
    for _ in range(count):
        cx, cy = rng.random() * SIZE, rng.random() * SIZE
        dx = (xx - cx + SIZE / 2) % SIZE - SIZE / 2
        dy = (yy - cy + SIZE / 2) % SIZE - SIZE / 2
        d = np.sqrt(dx * dx + dy * dy)
        closer = d < near1
        near2 = np.where(closer, near1, np.minimum(near2, d))
        near1 = np.where(closer, d, near1)
    gap = near2 - near1
    return np.clip(gap / 6.0, 0, 1)


def pores(rng, count, radius):
    """Many tiny round pits."""
    a = np.zeros((SIZE, SIZE), np.float32)
    xs = rng.integers(0, SIZE, count)
    ys = rng.integers(0, SIZE, count)
    a[ys, xs] = rng.uniform(0.5, 1.0, count)
    return np.clip(blur(a, radius) * radius * radius * 6, 0, 1)


def streaks(rng, length, density):
    """Noise smeared along the horizontal, like hair or wood fibre (wraps at the edges)."""
    base = (rng.random((SIZE, SIZE)) < density).astype(np.float32) * rng.random((SIZE, SIZE)).astype(np.float32)
    out = np.zeros_like(base)
    for s in range(length):
        out += np.roll(base, s, axis=1) * (1 - s / length)
    out = out / out.max()
    return np.clip(out * 2.2, 0, 1)


def make_bone(rng):
    soft = tileable_noise(rng, 5) * 0.6 + tileable_noise(rng, 20) * 0.4
    pits = pores(rng, 9000, 1.2)
    crack = 1 - cells(rng, 26)
    crack = np.clip(crack - 0.55, 0, 1) / 0.45                       # Only the thinnest edges become cracks.
    hair = blur(scratches(rng, 220, 120, 1), 0.5)                    # Hairline splits.
    height = soft * 0.6 - pits * 0.5 - crack * 0.9 - hair * 0.5
    stain = np.clip(soft - 0.45, 0, 1) * 0.5 + blur(crack, 2.5) * 0.35 + pits * 0.25
    shade = np.clip(1.0 - stain * 0.55, 0, 1)
    colour = np.stack([shade * 0.96, shade * 0.9, shade * 0.76], -1)    # Yellowed toward brown in the hollows.
    occlusion = 1 - np.clip(crack * 0.7 + pits * 0.4, 0, 1)
    smooth = 0.5 - np.clip(soft - 0.5, 0, 1) * 0.4 - pits * 0.3
    save("bone", colour, height, 6.0, occlusion, smooth)


def long_noise(rng, across, down):
    """Smooth tileable noise with more cells down than across, so its features run sideways."""
    grid = rng.random((down, across)).astype(np.float32)
    big = np.tile(grid, (3, 3))
    img = Image.fromarray((big * 255).astype(np.uint8)).resize((SIZE * 3, SIZE * 3), Image.BICUBIC)
    return np.asarray(img, dtype=np.float32)[SIZE:2 * SIZE, SIZE:2 * SIZE] / 255.0


def creases(n, sharp):
    """Thin lines where the noise crosses its middle value: each becomes one meandering wrinkle."""
    return (1 - np.clip(np.abs(n - 0.5) * 2, 0, 1)) ** sharp


def make_mummy_skin(rng):
    # Wrinkles at three sizes, mostly running sideways like skin drawn tight as it dried.
    deep = creases(long_noise(rng, 8, 28), 8)
    mid = creases(long_noise(rng, 18, 64), 10)
    fine = creases(long_noise(rng, 40, 150), 10)
    wrinkle = np.clip(deep * 1.0 + mid * 0.6 + fine * 0.35, 0, 1)
    split = 1 - cells(rng, 70)
    split = np.clip(split - 0.6, 0, 1) / 0.4                          # Splits in the dried skin,
    split *= np.clip(tileable_noise(rng, 5) * 2.2 - 0.9, 0, 1)        # here and there, not everywhere.
    lumps = tileable_noise(rng, 7)
    pits = pores(rng, 5000, 1.0)
    height = lumps * 0.5 - blur(deep, 1.5) * 1.0 - mid * 0.6 - fine * 0.3 - split * 0.9 - pits * 0.2
    dark = blur(deep, 1.2) * 0.7 + mid * 0.4 + fine * 0.25 + blur(split, 1.5) * 0.6
    shade = np.clip(0.92 - dark * 0.55 + (lumps - 0.5) * 0.3, 0, 1)
    colour = np.stack([shade, shade * 0.85, shade * 0.68], -1)
    occlusion = 1 - np.clip(wrinkle * 0.5 + split * 0.6, 0, 1)
    smooth = 0.45 - wrinkle * 0.25 - split * 0.2                      # A dull sheen between the creases.
    save("mummy_skin", colour, height, 7.0, occlusion, smooth)


def make_jackal(rng):
    hair = streaks(rng, 28, 0.06)
    hair2 = streaks(rng, 16, 0.12)
    clumps = tileable_noise(rng, 14)
    height = hair * 0.7 + hair2 * 0.4 + clumps * 0.4
    tips = np.clip(hair - 0.6, 0, 1) * 0.9                            # Lighter grey tips.
    shade = np.clip(0.18 + tips * 0.5 + hair2 * 0.12 + (clumps - 0.5) * 0.1, 0, 1)
    colour = np.stack([shade * 1.05, shade * 0.97, shade * 0.9], -1)  # A faint brown in the black.
    occlusion = np.clip(0.55 + hair * 0.45, 0, 1)
    smooth = 0.3 + hair * 0.35                                        # The sheen of fur along the strands.
    save("jackal", colour, height, 7.0, occlusion, smooth)


def make_linen_dark(rng):
    yy, xx = np.mgrid[0:SIZE, 0:SIZE].astype(np.float32)
    threads = 64                                                      # Threads across the tile, each way.
    warp = np.abs(np.sin(xx / SIZE * np.pi * threads))
    weft = np.abs(np.sin(yy / SIZE * np.pi * threads))
    over = (np.floor(xx / SIZE * threads) + np.floor(yy / SIZE * threads)) % 2
    weave = np.where(over > 0, warp, weft) * 0.8 + 0.2
    slub = streaks(rng, 40, 0.01) * 0.4                               # Uneven, hand-spun thread.
    resin = tileable_noise(rng, 6) * 0.7 + tileable_noise(rng, 22) * 0.3
    height = weave * 0.7 + slub * 0.5
    shade = np.clip(0.95 - np.clip(resin - 0.4, 0, 1) * 0.9 - (1 - weave) * 0.25, 0, 1)
    colour = np.stack([shade, shade * 0.9, shade * 0.74], -1)
    occlusion = 0.6 + weave * 0.4
    smooth = 0.12 + np.clip(resin - 0.5, 0, 1) * 0.5                  # Resin dried to a dull shine.
    save("linen_dark", colour, height, 5.0, occlusion, smooth)


if __name__ == "__main__":
    os.makedirs(OUT, exist_ok=True)
    rng = np.random.default_rng(28)
    make_bone(rng)
    make_mummy_skin(rng)
    make_jackal(rng)
    make_linen_dark(rng)
