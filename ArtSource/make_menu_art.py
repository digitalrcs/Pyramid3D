# make_menu_art.py
# Version 2.9: the menus look like an old carved ivory tablet. This script draws our own
# artwork for them (nothing is copied from photos):
#
#   tablet_wide.png   the title screen tablet (4:3), with incised figures and hieroglyphs
#   tablet_tall.png   the pause menu tablet (2:3), with a carved border and corner glyphs
#   button_normal.png, button_hover.png, button_active.png   buttons carved into the tablet
#
# The ivory: warm cream with orange-brown stains, fine grain, black speckles, a few cracks,
# bevelled chamfered edges and a drilled hole. Incised lines are near-black with a pale lip.
#
# Version 2.9 carves the tablets in Blender: this script writes, for each tablet, a colour
# map (NAME_albedo.png: the ivory with black pigment in the cuts, but no lighting) and a
# height map (NAME_height.png, 16 bit: the bevelled edges, the cut lines, cracks and the
# drilled hole) to ArtSource/menu_build. ArtSource/render_menu.py then builds the relief in
# Blender, lights it from the top left and renders the final menu textures and stone buttons.
#
# Run:  python ArtSource/make_menu_art.py          (Blender inputs, the normal way)
#       python ArtSource/make_menu_art.py --flat   (the older flat 2D textures, no Blender)

import math
import os
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "Assets", "Resources", "Menu")
BUILD = os.path.join(HERE, "menu_build")

# When FLAT is False (the Blender way), lighting is left to Blender: no painted bevel or
# lips, and the cracks are kept in their own mask so they can be cut into the height map.
FLAT = False
CRACKS = {}


# ----- Noise -----

def noise(w, h, cell, rng):
    """Smooth value noise: a small random grid blown up with bicubic filtering (0..1)."""
    small = rng.random((max(2, h // cell + 2), max(2, w // cell + 2))).astype(np.float32)
    img = Image.fromarray((small * 255).astype(np.uint8)).resize((w + cell * 2, h + cell * 2), Image.BICUBIC)
    return np.asarray(img, np.float32)[cell:cell + h, cell:cell + w] / 255.0


def fractal(w, h, cell, rng, octaves=4):
    total, amp, norm = np.zeros((h, w), np.float32), 1.0, 0.0
    for _ in range(octaves):
        total += noise(w, h, max(2, cell), rng) * amp
        norm += amp
        amp *= 0.5
        cell //= 2
    return total / norm


def blur(a, radius):
    img = Image.fromarray(np.clip(a * 255, 0, 255).astype(np.uint8))
    return np.asarray(img.filter(ImageFilter.GaussianBlur(radius)), np.float32) / 255.0


# ----- The ivory surface -----

def chamfered(w, h, cut, rng):
    """The tablet's outline: a rectangle with its corners cut off, slightly uneven."""
    m = 6
    pts = [(cut, m), (w - cut, m), (w - m, cut), (w - m, h - cut), (w - cut, h - m), (cut, h - m), (m, h - cut), (m, cut)]
    return [(x + rng.uniform(-4, 4), y + rng.uniform(-4, 4)) for x, y in pts]


def ivory(w, h, seed):
    """Returns (rgb float array 0..1, alpha 0..1, shape mask) for a blank tablet."""
    rng = np.random.default_rng(seed)
    prng = random.Random(seed)

    # Shape, drawn at double size for smooth edges.
    big = Image.new("L", (w * 2, h * 2), 0)
    ImageDraw.Draw(big).polygon([(x * 2, y * 2) for x, y in chamfered(w, h, min(w, h) * 0.05, prng)], fill=255)
    alpha = np.asarray(big.resize((w, h), Image.LANCZOS), np.float32) / 255.0

    # Base colour: cream, warmer in broad patches, with orange-brown stains.
    base = np.array([0.92, 0.85, 0.69], np.float32)
    warm = np.array([0.84, 0.70, 0.47], np.float32)
    stain = np.array([0.76, 0.48, 0.24], np.float32)
    broad = fractal(w, h, 260, rng)
    blot = fractal(w, h, 120, rng, 5)
    colour = base * (1 - broad[..., None] * 0.7) + warm * (broad[..., None] * 0.7)
    s = np.clip((blot - 0.55) * 3.2, 0, 1)[..., None] * 0.75
    colour = colour * (1 - s) + stain * s

    # Grain: long faint streaks across the tablet, like the layers in tusk ivory.
    streak = np.asarray(Image.fromarray((rng.random((h // 3 + 1, 12)) * 255).astype(np.uint8)).resize((w, h), Image.BICUBIC), np.float32) / 255.0
    colour *= (0.96 + streak[..., None] * 0.06)
    colour *= (0.96 + fractal(w, h, 8, rng, 2)[..., None] * 0.07)

    # Bevel: light from the top left on the rounded edges, darker toward the rim.
    soft = blur(alpha, 14)
    gy, gx = np.gradient(soft)
    light = (-gx * 0.7 - gy * 0.7) * 26
    rim = np.clip((1 - soft) * 2.2, 0, 1)
    if FLAT: colour *= (1 + np.clip(light, -0.6, 0.45)[..., None]) * (1 - rim[..., None] * 0.35)

    # Wear: the edges are browner and more spotted than the middle.
    edge = np.clip(1 - blur(alpha, 60) * 1.25, 0, 1)
    colour = colour * (1 - edge[..., None] * 0.35) + warm * 0.75 * edge[..., None] * 0.35

    img = Image.fromarray(np.clip(colour * 255, 0, 255).astype(np.uint8), "RGB")
    draw = ImageDraw.Draw(img)

    # Speckles: thousands of tiny dark pores, thicker near the edges.
    for _ in range(int(w * h / 200)):
        x, y = prng.random() * w, prng.random() * h
        if prng.random() > 0.35 + edge[int(y), int(x)] * 1.4: continue
        r = prng.choice([0.6, 0.8, 1.0, 1.3, 1.8, 2.4])
        shade = prng.randint(20, 75)
        draw.ellipse((x - r, y - r, x + r, y + r), fill=(shade, int(shade * 0.8), int(shade * 0.6)))

    # Cracks: a few thin wandering lines from the edges, dark with a pale side.
    cracks = Image.new("L", (w, h), 0)
    CRACKS[seed] = cracks
    for _ in range(3):
        side = prng.randrange(4)
        x = prng.uniform(0.1, 0.9) * w if side < 2 else (8 if side == 2 else w - 8)
        y = prng.uniform(0.1, 0.9) * h if side >= 2 else (8 if side == 0 else h - 8)
        angle = [math.pi / 2, -math.pi / 2, 0, math.pi][side] + prng.uniform(-0.5, 0.5)
        pts = [(x, y)]
        for _ in range(prng.randint(12, 34)):
            angle += prng.uniform(-0.35, 0.35)
            x += math.cos(angle) * 12
            y += math.sin(angle) * 12
            pts.append((x, y))
        if FLAT: draw.line([(px + 1.5, py + 1.5) for px, py in pts], fill=(250, 238, 210), width=2)
        draw.line(pts, fill=(48, 34, 22), width=2)
        ImageDraw.Draw(cracks).line(pts, fill=255, width=2)
    return img, alpha


# ----- Incised line art -----

class Carver:
    """Collects incised strokes in a mask, then cuts them into the tablet."""

    def __init__(self, w, h, width, seed):
        self.mask = Image.new("L", (w, h), 0)
        self.draw = ImageDraw.Draw(self.mask)
        self.width = width
        self.rng = random.Random(seed)

    def line(self, pts, width=None, closed=False):
        """A hand-cut line: every segment broken into short pieces that wander a little."""
        width = width or self.width
        if closed: pts = list(pts) + [pts[0]]
        out = []
        for (x0, y0), (x1, y1) in zip(pts, pts[1:]):
            steps = max(1, int(math.hypot(x1 - x0, y1 - y0) / 18))
            for i in range(steps):
                t = i / steps
                out.append((x0 + (x1 - x0) * t + self.rng.uniform(-1.2, 1.2), y0 + (y1 - y0) * t + self.rng.uniform(-1.2, 1.2)))
        out.append(pts[-1])
        w = max(1, int(round(width)))
        self.draw.line(out, fill=255, width=w, joint="curve")
        for x, y in (out[0], out[-1]):
            self.draw.ellipse((x - w / 2, y - w / 2, x + w / 2, y + w / 2), fill=255)

    def ellipse(self, cx, cy, rx, ry, width=None, start=0, end=360, tilt=0):
        pts = []
        n = max(12, int((rx + ry) * abs(end - start) / 360 / 3))
        for i in range(n + 1):
            a = math.radians(start + (end - start) * i / n)
            x, y = math.cos(a) * rx, math.sin(a) * ry
            c, s = math.cos(math.radians(tilt)), math.sin(math.radians(tilt))
            pts.append((cx + x * c - y * s, cy + x * s + y * c))
        self.line(pts, width)

    def dot(self, x, y, r):
        self.draw.ellipse((x - r, y - r, x + r, y + r), fill=255)

    def cut(self, img, alpha):
        """Darken the strokes into the ivory, with a pale lip on the lower right edge."""
        m = np.asarray(self.mask.filter(ImageFilter.GaussianBlur(0.8)), np.float32) / 255.0
        lip = np.asarray(self.mask.transform(self.mask.size, Image.AFFINE, (1, 0, -2.5, 0, 1, -2.5)).filter(ImageFilter.GaussianBlur(1.2)), np.float32) / 255.0
        lip = np.clip(lip - m, 0, 1)
        rgb = np.asarray(img, np.float32) / 255.0
        rng = np.random.default_rng(7)
        ink = np.array([0.1, 0.075, 0.05], np.float32) * (0.8 + fractal(rgb.shape[1], rgb.shape[0], 16, rng, 2)[..., None] * 0.6)
        rgb = rgb * (1 - m[..., None] * 0.93) + ink * m[..., None] * 0.93
        if FLAT: rgb = rgb + lip[..., None] * 0.18
        rgb *= alpha[..., None] > 0      # Nothing outside the tablet.
        return Image.fromarray(np.clip(rgb * 255, 0, 255).astype(np.uint8), "RGB")


def place(pts, x, y, s):
    return [(x + px * s, y + py * s) for px, py in pts]


# Each motif draws at (x, y) with scale s. Local units: about 100 = one glyph's height.

def ankh(c, x, y, s):
    c.ellipse(x, y - 34 * s, 15 * s, 22 * s)
    c.line(place([(-28, 0), (28, 0)], x, y, s))
    c.line(place([(0, -12), (0, 64)], x, y, s))


def eye(c, x, y, s):
    c.line(place([(-44, 0), (-20, -16), (10, -18), (40, -4)], x, y, s))
    c.line(place([(-44, 0), (-18, 10), (12, 10), (40, -4)], x, y, s))
    c.dot(x - 2 * s, y - 3 * s, 10 * s)
    c.line(place([(-44, -30), (-10, -40), (36, -30)], x, y, s))
    c.line(place([(-12, 10), (-16, 44)], x, y, s))
    c.line(place([(2, 10), (14, 40), (30, 46), (40, 36), (32, 30)], x, y, s))


def water(c, x, y, s, rows=3):
    for r in range(rows):
        c.line(place([(-50 + i * 10, (r * 22) + (-6 if i % 2 else 6)) for i in range(11)], x, y, s))


def reed(c, x, y, s):
    c.line(place([(0, 50), (2, -20), (10, -50)], x, y, s))
    c.line(place([(2, -20), (-14, -44), (-6, -56), (4, -34)], x, y, s))
    c.line(place([(0, 50), (-16, 52)], x, y, s))


def ibis(c, x, y, s):
    c.ellipse(x, y, 34 * s, 18 * s, tilt=-12)
    c.line(place([(26, -14), (34, -36), (36, -54)], x, y, s))
    c.ellipse(x + 40 * s, y - 58 * s, 7 * s, 6 * s)
    c.line(place([(46, -58), (66, -54), (82, -40), (90, -22)], x, y, s))
    c.line(place([(-4, 16), (-8, 64)], x, y, s))
    c.line(place([(10, 16), (16, 64)], x, y, s))
    c.line(place([(-32, -2), (-58, 8)], x, y, s))
    c.line(place([(-30, 6), (-54, 18)], x, y, s))


def fish(c, x, y, s):
    c.ellipse(x, y, 52 * s, 18 * s)
    c.line(place([(48, 0), (76, -18), (72, 0), (76, 18), (48, 0)], x, y, s))
    for i in range(-3, 4):
        c.line(place([(i * 11 - 8, -14), (i * 11 + 8, 14)], x, y, s), width=c.width * 0.6)
        c.line(place([(i * 11 + 8, -14), (i * 11 - 8, 14)], x, y, s), width=c.width * 0.6)
    c.dot(x - 38 * s, y - 4 * s, 4 * s)
    c.line(place([(-14, -18), (-2, -30), (12, -18)], x, y, s))


def sun(c, x, y, s, rays=False):
    c.ellipse(x, y, 30 * s, 30 * s)
    if rays:
        for i in range(9):
            a = math.radians(200 + i * 17.5)
            c.line([(x + math.cos(a) * 42 * s, y - math.sin(a) * 42 * s), (x + math.cos(a) * 64 * s, y - math.sin(a) * 64 * s)])


def scarab(c, x, y, s):
    c.ellipse(x, y, 24 * s, 32 * s)
    c.ellipse(x, y - 36 * s, 14 * s, 10 * s, start=180, end=360)
    c.line(place([(0, -32), (0, 30)], x, y, s))
    for side in (-1, 1):
        for dy in (-18, 0, 18):
            c.line(place([(side * 22, dy), (side * 40, dy - 10), (side * 46, dy + 4)], x, y, s))
    sun(c, x, y - 76 * s, s * 0.6)


def djed(c, x, y, s):
    c.line(place([(-14, 60), (-14, -30)], x, y, s))
    c.line(place([(14, 60), (14, -30)], x, y, s))
    c.line(place([(-22, 60), (22, 60)], x, y, s))
    for i in range(4):
        c.line(place([(-30, -34 - i * 12), (30, -34 - i * 12)], x, y, s))


def sceptre(c, x, y, s, height=300):
    c.line(place([(0, height / 2), (0, -height / 2)], x, y, s))
    c.line(place([(0, -height / 2), (16, -height / 2 - 14), (30, -height / 2 - 8), (14, -height / 2 - 2)], x, y, s))
    c.line(place([(0, height / 2), (-10, height / 2 + 18)], x, y, s))
    c.line(place([(0, height / 2), (10, height / 2 + 18)], x, y, s))


def jackal_standard(c, x, y, s, height=520):
    """A tall standard with a resting jackal on top."""
    c.line(place([(0, 0), (0, height)], x, y, s), width=c.width * 1.3)
    c.line(place([(-80, 0), (80, 0)], x, y, s))
    # The jackal lies on the top, head raised and ears up, its tail hanging over the edge.
    c.line(place([(-70, -6), (-80, -14), (-60, -36), (-10, -32), (22, -32), (34, -46), (40, -70), (44, -102), (52, -74),
                  (58, -106), (64, -72), (72, -66), (106, -52), (102, -44), (72, -42), (56, -30), (54, -14), (100, -14),
                  (100, -3), (40, -3), (-50, -3), (-70, -6)], x, y, s))
    c.dot(x + 74 * s, y - 58 * s, 3.5 * s)
    c.line(place([(-80, -14), (-98, 6), (-104, 40)], x, y, s))
    c.line(place([(-40, -20), (-20, -10)], x, y, s), width=c.width * 0.6)     # The line of the haunch.


def explorer(c, x, y, s):
    """A striding figure in a kilt with a staff, in the old flat profile style."""
    c.ellipse(x + 4 * s, y - 308 * s, 30 * s, 36 * s)                                  # Head.
    c.line(place([(-30, -330), (-38, -280), (-22, -262)], x, y, s))                     # Wig at the back.
    c.line(place([(32, -312), (44, -300), (32, -292)], x, y, s))                        # Nose.
    c.line(place([(-6, -272), (-8, -250)], x, y, s))
    c.line(place([(14, -272), (14, -250)], x, y, s))                                    # Neck.
    c.line(place([(-60, -248), (64, -248)], x, y, s))                                   # Shoulders.
    c.line(place([(-60, -248), (-30, -70)], x, y, s))
    c.line(place([(64, -248), (30, -70)], x, y, s))                                     # Chest to waist.
    c.line(place([(-34, -70), (34, -70)], x, y, s))
    c.line(place([(-34, -70), (-48, 20), (70, 20), (34, -70)], x, y, s))               # Kilt.
    c.line(place([(26, -60), (58, 18)], x, y, s), width=c.width * 0.6)
    c.line(place([(-30, 20), (-92, 300), (-120, 314), (-80, 314)], x, y, s))           # Back leg.
    c.line(place([(-6, 20), (-62, 300)], x, y, s))
    c.line(place([(24, 20), (104, 296), (150, 312), (110, 312)], x, y, s))             # Front leg.
    c.line(place([(48, 20), (124, 292)], x, y, s))
    c.line(place([(64, -244), (126, -196), (156, -230)], x, y, s))                      # Front arm to the staff.
    c.line(place([(46, -228), (112, -176), (150, -206)], x, y, s))
    c.line(place([(160, -380), (152, 314)], x, y, s), width=c.width * 1.2)             # Staff.
    c.line(place([(146, -398), (176, -380), (160, -360), (140, -376)], x, y, s), closed=False)
    c.line(place([(-58, -244), (-84, -140), (-54, -60)], x, y, s))                      # Back arm.
    c.line(place([(-44, -224), (-64, -142), (-40, -76)], x, y, s))
    c.ellipse(x - 50 * s, y - 52 * s, 12 * s, 14 * s)                                  # Hand with an ankh loop.
    c.line(place([(-50, -38), (-50, 6)], x, y, s))


def king(c, x, y, s):
    """A king striding to the right in the tall white crown, a mace raised behind his head
    and a staff in his front hand: the old 'smiting' pose of the early ivory labels."""
    c.ellipse(x + 4 * s, y - 304 * s, 28 * s, 32 * s, start=-70, end=200)                # Face and back of the head.
    c.line(place([(-24, -322), (-30, -372), (-18, -414), (2, -424), (14, -410), (12, -376), (26, -330)], x, y, s))   # White crown.
    c.line(place([(30, -310), (42, -298), (30, -290)], x, y, s))                         # Nose.
    c.line(place([(26, -276), (32, -246), (22, -244)], x, y, s))                         # Beard.
    c.line(place([(-6, -272), (-8, -250)], x, y, s))
    c.line(place([(14, -270), (14, -250)], x, y, s))                                     # Neck.
    c.line(place([(-60, -248), (64, -248)], x, y, s))                                    # Shoulders.
    c.line(place([(-60, -248), (-30, -70)], x, y, s))
    c.line(place([(64, -248), (30, -70)], x, y, s))                                      # Chest to waist.
    c.line(place([(-34, -70), (34, -70)], x, y, s))
    c.line(place([(-34, -70), (-48, 20), (70, 20), (34, -70)], x, y, s))                # Kilt.
    c.line(place([(26, -60), (58, 18)], x, y, s), width=c.width * 0.6)
    c.line(place([(-6, -70), (-40, 60), (-24, 64), (6, -64)], x, y, s), width=c.width * 0.7)   # Bull's tail at the belt.
    c.line(place([(-30, 20), (-92, 300), (-120, 314), (-80, 314)], x, y, s))            # Back leg.
    c.line(place([(-6, 20), (-62, 300)], x, y, s))
    c.line(place([(24, 20), (104, 296), (150, 312), (110, 312)], x, y, s))              # Front leg.
    c.line(place([(48, 20), (124, 292)], x, y, s))
    c.line(place([(64, -244), (120, -190), (150, -214)], x, y, s))                       # Front arm to the staff.
    c.line(place([(46, -228), (108, -172), (146, -192)], x, y, s))
    c.line(place([(154, -330), (148, 314)], x, y, s), width=c.width * 1.2)              # Staff.
    c.line(place([(-58, -244), (-92, -320), (-60, -400)], x, y, s))                     # Raised arm.
    c.line(place([(-44, -232), (-74, -316), (-44, -392)], x, y, s))
    c.line(place([(-48, -396), (-150, -432)], x, y, s), width=c.width * 1.2)            # Mace handle.
    c.ellipse(x - 172 * s, y - 440 * s, 26 * s, 20 * s, tilt=18)                         # Mace head.


def serekh_falcon(c, x, y, s):
    """A falcon standing on a palace-facade box (a serekh), as on the old royal labels."""
    c.line(place([(-34, 0), (34, 0), (34, 90), (-34, 90), (-34, 0)], x, y, s))
    for i in range(-2, 3):
        c.line(place([(i * 12, 46), (i * 12, 86)], x, y, s), width=c.width * 0.6)        # The palace facade.
    c.line(place([(-30, 42), (30, 42)], x, y, s), width=c.width * 0.6)
    c.line(place([(-24, 22), (-10, 14), (4, 24), (18, 14), (26, 24)], x, y, s), width=c.width * 0.6)
    c.line(place([(-20, 0), (-30, -40), (-10, -86), (12, -100), (24, -94), (34, -84), (22, -80), (16, -60), (10, -20), (4, 0)], x, y, s))   # The falcon.
    c.dot(x + 14 * s, y - 90 * s, 3 * s)
    c.line(place([(-22, -50), (-48, -10), (-50, 6)], x, y, s))                           # Tail.


def pyramid(c, x, y, s):
    c.line(place([(-90, 0), (0, -84), (90, 0), (-90, 0)], x, y, s))
    for i in range(1, 4):
        hy = -i * 21
        half = 90 * (1 - i / 4)
        c.line(place([(-half, hy), (half, hy)], x, y, s), width=c.width * 0.6)
    sun(c, x, y - 124 * s, s * 0.7, rays=True)


def boat(c, x, y, s):
    c.line(place([(-150, -30), (-120, 10), (120, 10), (150, -30)], x, y, s))
    c.line(place([(-150, -30), (-110, -6), (110, -6), (150, -30)], x, y, s))
    c.line(place([(-30, -6), (-30, -50), (30, -50), (30, -6)], x, y, s))
    c.line(place([(0, -50), (0, -120)], x, y, s))
    for i in range(4):
        c.line(place([(-90 + i * 50, 6), (-110 + i * 50, 46)], x, y, s), width=c.width * 0.7)


# ----- The tablets -----

def wide_tablet():
    w, h = 1600, 1200
    img, alpha = ivory(w, h, 31)
    c = Carver(w, h, 8, 5)
    # The centre (about x 440..1160, y 150..1040) stays clear for the title and buttons.
    king(c, 228, 700, 1.0)
    c.line([(420, 150), (414, 1060)], width=4)                                          # Register line.
    reed(c, 300, 200, 0.8); reed(c, 340, 204, 0.8)
    fish(c, 150, 1085, 0.8)
    water(c, 320, 1070, 0.6, 2)
    jackal_standard(c, 1300, 210, 1.0, 820)
    c.line([(1196, 150), (1200, 1060)], width=4)
    sun(c, 1420, 470, 1.0)
    ankh(c, 1480, 660, 1.1)
    eye(c, 1440, 830, 0.9)
    scarab(c, 1400, 1020, 0.8)
    ibis(c, 1490, 1040, 0.7)
    pyramid(c, 800, 150, 0.9)
    serekh_falcon(c, 600, 120, 0.75)
    djed(c, 1000, 100, 0.6)
    boat(c, 800, 1090, 0.85)
    water(c, 580, 1090, 0.5, 2); water(c, 1020, 1090, 0.5, 2)
    holes = [(1510, 90, 15)]
    lines = c.mask
    img = c.cut(img, alpha)
    for hole in holes: drill(img, *hole)
    return img, alpha, lines, CRACKS[31], holes


def tall_tablet():
    w, h = 1000, 1500
    img, alpha = ivory(w, h, 47)
    c = Carver(w, h, 6, 9)
    # A double carved border, with a glyph in each corner box.
    for inset in (40, 54):
        c.line([(inset + 30, inset), (w - inset - 30, inset), (w - inset, inset + 30), (w - inset, h - inset - 30),
                (w - inset - 30, h - inset), (inset + 30, h - inset), (inset, h - inset - 30), (inset, inset + 30)], closed=True, width=4)
    ankh(c, 112, 140, 0.8)
    eye(c, 880, 128, 0.7)
    scarab(c, 116, 1390, 0.6)
    djed(c, 884, 1382, 0.7)
    holes = [(500, 96, 13)]
    lines = c.mask
    img = c.cut(img, alpha)
    for hole in holes: drill(img, *hole)
    return img, alpha, lines, CRACKS[47], holes


def drill(img, x, y, r):
    """A drilled hole: dark inside, shadowed at the top, a pale rim at the bottom."""
    d = ImageDraw.Draw(img)
    d.ellipse((x - r - 3, y - r - 1, x + r + 3, y + r + 4), fill=(236, 222, 190))
    d.ellipse((x - r, y - r, x + r, y + r), fill=(26, 18, 12))
    d.ellipse((x - r * 0.6, y - r * 0.2, x + r * 0.6, y + r * 0.8), fill=(48, 36, 26))


def height_map(alpha, lines, cracks, holes, seed):
    """The tablet's relief, 0 (the table) to 1 (the top face): a rounded bevel around the
    edge, V-shaped cuts for the lines, shallow cracks, an uneven surface and the hole."""
    rng = np.random.default_rng(seed)
    h, w = alpha.shape
    b = blur(alpha, 16)
    top = np.clip((b - 0.5) * 2, 0, 1) ** 0.55 * (alpha > 0.5)
    top = top * (0.985 + fractal(w, h, 90, rng, 4) * 0.03)                  # Gently uneven, hand worked.
    groove = blur(np.asarray(lines, np.float32) / 255.0, 2.0)
    crack = blur(np.asarray(cracks, np.float32) / 255.0, 0.8)
    height = top * 0.82 - groove * 0.22 - crack * 0.05
    yy, xx = np.mgrid[0:h, 0:w]
    for x, y, r in holes:
        d = np.sqrt((xx - x) ** 2 + (yy - y) ** 2)
        height = np.where(d < r, 0.0, height - np.clip(1 - (d - r) / 4, 0, 1) * 0.08)   # Through, with a worn lip.
    return np.clip(height, 0, 1) * (alpha > 0.02)


def save_blender(img, alpha, lines, cracks, holes, name, seed):
    os.makedirs(BUILD, exist_ok=True)
    rgba = img.convert("RGBA")
    rgba.putalpha(Image.fromarray(np.clip(alpha * 255, 0, 255).astype(np.uint8)))
    rgba.save(os.path.join(BUILD, name + "_albedo.png"))
    height = height_map(alpha, lines, cracks, holes, seed)
    Image.fromarray((height * 65535).astype(np.uint16)).save(os.path.join(BUILD, name + "_height.png"))
    print("wrote", name, "albedo and height", img.size)


def save(img, alpha, name):
    rgba = img.convert("RGBA")
    rgba.putalpha(Image.fromarray(np.clip(alpha * 255, 0, 255).astype(np.uint8)))
    rgba.save(os.path.join(OUT, name))
    print("wrote", name, rgba.size)


# ----- Buttons -----

def button(name, fill, edge_dark, text_bevel=True):
    """A 256 x 128 plaque cut into the tablet: shadow along the top and left inside
    edges, light along the bottom and right, and a thin incised outline. The GUI style
    stretches it with a 14 pixel border."""
    w, h = 256, 128
    rng = np.random.default_rng(len(name))
    rgb = np.ones((h, w, 3), np.float32) * np.array(fill, np.float32)
    rgb *= (0.93 + fractal(w, h, 16, rng, 3)[..., None] * 0.12)
    yy, xx = np.mgrid[0:h, 0:w].astype(np.float32)
    inset = 6
    top = np.clip(1 - (yy - inset) / 12, 0, 1) * (yy >= inset)
    left = np.clip(1 - (xx - inset) / 12, 0, 1) * (xx >= inset)
    bottom = np.clip(1 - (h - 1 - inset - yy) / 8, 0, 1) * (yy <= h - 1 - inset)
    right = np.clip(1 - (w - 1 - inset - xx) / 8, 0, 1) * (xx <= w - 1 - inset)
    shade = 1 - np.maximum(top, left) * 0.35 + np.maximum(bottom, right) * 0.18
    rgb *= shade[..., None]
    img = Image.fromarray(np.clip(rgb * 255, 0, 255).astype(np.uint8), "RGB")
    d = ImageDraw.Draw(img)
    d.rectangle((inset - 3, inset - 3, w - inset + 2, h - inset + 2), outline=edge_dark, width=3)
    d.rectangle((inset - 1, h - inset + 3, w - inset + 4, h - inset + 4), fill=(240, 228, 198))
    d.rectangle((w - inset + 3, inset - 1, w - inset + 4, h - inset + 4), fill=(240, 228, 198))
    prng = random.Random(len(name) * 3)
    for _ in range(45):
        x, y = prng.uniform(24, w - 24), prng.uniform(22, h - 22)     # Clear of the stretched edge.
        r = prng.choice([0.6, 0.9, 1.2])
        d.ellipse((x - r, y - r, x + r, y + r), fill=(60, 44, 30))
    # The outer few pixels are see-through, so the plaque sits in whatever is behind it.
    a = np.zeros((h, w), np.uint8)
    a[inset - 4:h - inset + 5, inset - 4:w - inset + 5] = 255
    rgba = img.convert("RGBA")
    rgba.putalpha(Image.fromarray(a))
    rgba.save(os.path.join(OUT, name))
    print("wrote", name)


if __name__ == "__main__":
    import sys
    FLAT = "--flat" in sys.argv
    if not FLAT:
        save_blender(*wide_tablet(), "tablet_wide", 31)
        save_blender(*tall_tablet(), "tablet_tall", 47)
        raise SystemExit(0)
    os.makedirs(OUT, exist_ok=True)
    save(*wide_tablet()[:2], "tablet_wide.png")
    save(*tall_tablet()[:2], "tablet_tall.png")
    button("button_normal.png", (0.84, 0.72, 0.50), (52, 36, 22))
    button("button_hover.png", (0.90, 0.68, 0.26), (60, 36, 12))
    button("button_active.png", (1.0, 0.82, 0.42), (40, 24, 8))
