"""make_murals.py
Paints the wall murals for Pyramid 3D: original compositions in the style of
New Kingdom tomb paintings and Book of the Dead papyri. Nothing is traced or
copied from photographs; every figure is drawn here from simple shapes using
the standard Egyptian drawing rules (head and legs in profile, shoulders and
eye seen from the front, men red-brown, women yellow ochre).

Outputs (Assets/Resources/Textures), each 2048 x 1024:
  mural_judgement_*   papyrus: the weighing of the heart before Osiris
  mural_royal_*       painted relief: a king in the blue crown before a goddess
  mural_offering_*    painted relief: a procession of offering bearers
  mural_sky_*         painted plaster: Nut arched over Geb, lifted by Shu
  mural_sunboat_*     painted plaster: the sun boat of Ra with adoring baboons
For each: _diff.png (colour) and _nor.png (normal map, OpenGL convention).

Run from anywhere:  python ArtSource/make_murals.py   (needs numpy and Pillow)
Results are deterministic (fixed random seeds).
"""

import math
import os
import random

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
FONT_PATH = os.path.join(HERE, "Fonts", "NotoSansEgyptianHieroglyphs-Regular.ttf")
OUT = os.path.join(HERE, "..", "Assets", "Resources", "Textures")

W, H = 2048, 1024          # final size
SS = 2                     # supersampling factor while drawing

# Tomb pigments (sRGB).
BLUE = (40, 88, 160)
BLUE_LIGHT = (92, 150, 196)
GREEN = (58, 128, 96)
RED = (156, 52, 34)
OCHRE = (204, 152, 66)
GOLD = (222, 174, 60)
WHITE = (238, 232, 214)
BLACK = (30, 26, 24)
SKIN_M = (164, 82, 46)
SKIN_F = (224, 178, 104)
SKIN_GREEN = (70, 140, 92)
LINE = (70, 34, 22)

# ---------------------------------------------------------------------------
# Canvas: a colour layer and a height layer (for the relief normal map)
# ---------------------------------------------------------------------------


class Canvas:
    def __init__(self, base_height=100):
        self.w, self.h = W * SS, H * SS
        self.colour = Image.new("RGBA", (self.w, self.h), (0, 0, 0, 0))
        self.height = Image.new("L", (self.w, self.h), base_height)
        self.c = ImageDraw.Draw(self.colour, "RGBA")
        self.raw = ImageDraw.Draw(self.colour)
        self.hd = ImageDraw.Draw(self.height)
        self.line_width = 3

    def poly(self, pts, fill, h=None, outline=True, width=None):
        pts = [(float(x), float(y)) for x, y in pts]
        if len(pts) < 3:
            return
        self.c.polygon(pts, fill=fill)
        if outline:
            self.c.line(pts + [pts[0]], fill=LINE + (255,), width=width or self.line_width, joint="curve")
        if h is not None:
            self.hd.polygon(pts, fill=h)

    def line(self, pts, fill, width, h=None):
        pts = [(float(x), float(y)) for x, y in pts]
        self.c.line(pts, fill=fill, width=int(width), joint="curve")
        if h is not None:
            self.hd.line(pts, fill=h, width=int(width))

    def rect(self, x0, y0, x1, y1, fill, h=None):
        self.c.rectangle([x0, y0, x1, y1], fill=fill)
        if h is not None:
            self.hd.rectangle([x0, y0, x1, y1], fill=h)


class Pose:
    """Maps figure units (u forward, v up; 100 units = figure height) to pixels."""

    def __init__(self, canvas, x, ground, height, facing=1, h=170):
        self.cv, self.x, self.g, self.s, self.f, self.h = canvas, x, ground, height / 100.0, facing, h
        canvas.line_width = max(2, int(self.s * 0.45))

    def p(self, u, v):
        return (self.x + self.f * u * self.s, self.g - v * self.s)

    def pts(self, lst):
        return [self.p(u, v) for u, v in lst]

    def poly(self, lst, fill, outline=True, dh=0):
        self.cv.poly(self.pts(lst), fill, self.h + dh, outline)

    def ellipse(self, cu, cv, ru, rv, fill, rot=0.0, n=28, outline=True, dh=0, a0=0.0, a1=360.0):
        lst = []
        for i in range(n + 1):
            a = math.radians(a0 + (a1 - a0) * i / n)
            x, y = ru * math.cos(a), rv * math.sin(a)
            r = math.radians(rot)
            lst.append((cu + x * math.cos(r) - y * math.sin(r), cv + x * math.sin(r) + y * math.cos(r)))
        self.poly(lst, fill, outline, dh)

    def limb(self, path, widths, fill, outline=True, dh=0):
        """A tapered limb along a path of points, with rounded joints."""
        left, right = [], []
        for i, (u, v) in enumerate(path):
            a = path[max(0, i - 1)]
            b = path[min(len(path) - 1, i + 1)]
            du, dv = b[0] - a[0], b[1] - a[1]
            n = math.hypot(du, dv) or 1.0
            nu, nv = -dv / n, du / n
            w = widths[i] / 2.0
            left.append((u + nu * w, v + nv * w))
            right.append((u - nu * w, v - nv * w))
        self.poly(left + right[::-1], fill, outline, dh)

    def stroke(self, lst, colour, width_units, dh=0):
        self.cv.line(self.pts(lst), colour + (255,), max(1, width_units * self.s), self.h + dh)


# ---------------------------------------------------------------------------
# Objects held by figures
# ---------------------------------------------------------------------------


def ankh(P, u, v, size, colour=GOLD, rot=0.0):
    """An ankh centred on its crossbar at (u, v)."""
    s = size
    r = math.radians(rot)

    def t(a, b):
        return (u + a * math.cos(r) - b * math.sin(r), v + a * math.sin(r) + b * math.cos(r))
    P.poly([t(-0.6 * s, -0.15 * s), t(0.6 * s, -0.15 * s), t(0.6 * s, 0.15 * s), t(-0.6 * s, 0.15 * s)], colour)
    P.poly([t(-0.13 * s, -1.4 * s), t(0.13 * s, -1.4 * s), t(0.11 * s, 0), t(-0.11 * s, 0)], colour)
    loop = [t(0.32 * s * math.cos(a), 0.5 * s + 0.42 * s * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 24)]
    P.poly(loop, colour)
    hole = [t(0.15 * s * math.cos(a), 0.5 * s + 0.24 * s * math.sin(a)) for a in np.linspace(0, 2 * math.pi, 20)]
    P.cv.raw.polygon(P.pts(hole), fill=(0, 0, 0, 0))


def was_sceptre(P, u, top_v, bottom_v, colour=GOLD):
    P.limb([(u, bottom_v), (u, top_v)], [1.2, 1.2], colour)
    P.poly([(u - 0.6, top_v - 0.5), (u + 3.5, top_v + 2.2), (u + 3.0, top_v + 3.2), (u - 0.8, top_v + 1.3)], colour)
    P.poly([(u, bottom_v), (u - 1.6, bottom_v - 2.4), (u - 0.6, bottom_v - 2.4), (u, bottom_v - 1.0),
            (u + 0.6, bottom_v - 2.4), (u + 1.6, bottom_v - 2.4)], colour)


def feather(P, u, v, size, colour=WHITE):
    """The feather of Maat, curling forward at the top, standing on (u, v)."""
    s = size
    P.poly([(u - 0.5 * s, v), (u + 0.5 * s, v), (u + 0.9 * s, v + 3 * s), (u + 1.3 * s, v + 5.2 * s),
            (u + 2.1 * s, v + 6.2 * s), (u + 0.6 * s, v + 6.4 * s), (u - 0.7 * s, v + 4.5 * s), (u - 0.8 * s, v + 2 * s)], colour)
    P.stroke([(u, v), (u + 0.3 * s, v + 3 * s), (u + 1.2 * s, v + 5.8 * s)], (120, 120, 120), 0.12 * s)


def heart_jar(P, u, v, size):
    s = size
    P.poly([(u - 0.9 * s, v + 0.3 * s), (u - 1.1 * s, v + 1.4 * s), (u - 0.6 * s, v + 2.2 * s), (u - 0.5 * s, v + 2.6 * s),
            (u + 0.5 * s, v + 2.6 * s), (u + 0.6 * s, v + 2.2 * s), (u + 1.1 * s, v + 1.4 * s), (u + 0.9 * s, v + 0.3 * s),
            (u, v)], RED)
    P.ellipse(u - 1.0 * s, v + 2.0 * s, 0.35 * s, 0.25 * s, RED)
    P.ellipse(u + 1.0 * s, v + 2.0 * s, 0.35 * s, 0.25 * s, RED)


def lotus(P, u, v, size, stem_to=None):
    s = size
    if stem_to:
        P.stroke([stem_to, (u, v)], GREEN, 0.5)
    P.poly([(u, v), (u - 1.6 * s, v + 2.6 * s), (u - 0.5 * s, v + 1.8 * s), (u, v + 3.4 * s),
            (u + 0.5 * s, v + 1.8 * s), (u + 1.6 * s, v + 2.6 * s)], BLUE_LIGHT)
    P.poly([(u, v), (u - 0.9 * s, v + 1.4 * s), (u + 0.9 * s, v + 1.4 * s)], GREEN)


def crook_flail(P, u, v, size):
    s = size
    # Crook (blue and gold bands), hooked at the top.
    P.limb([(u, v - 4 * s), (u + 0.2 * s, v + 4 * s), (u - 0.2 * s, v + 6 * s), (u - 1.8 * s, v + 6.3 * s), (u - 2.4 * s, v + 5.4 * s)],
           [0.9 * s] * 5, BLUE)
    for k in range(5):
        P.stroke([(u - 0.5 * s, v - 3 * s + k * 1.5 * s), (u + 0.6 * s, v - 3 * s + k * 1.5 * s)], GOLD, 0.35 * s)
    # Flail: a handle with three hanging strands of beads.
    P.limb([(u + 0.6 * s, v - 1 * s), (u + 2.6 * s, v + 4.5 * s)], [0.8 * s, 0.8 * s], GOLD)
    for k in range(3):
        start = (u + 2.6 * s, v + 4.5 * s)
        P.stroke([start, (u + 3.6 * s + k * 0.8 * s, v + 2.5 * s), (u + 4.2 * s + k * 0.9 * s, v + 0.2 * s)], RED if k % 2 else BLUE, 0.45 * s)


# ---------------------------------------------------------------------------
# Figures
# ---------------------------------------------------------------------------


def head_human(P, dv, skin, female=False):
    face = [(-5, 93), (-4, 99), (1, 101.5), (6, 100), (8, 97.5), (8.4, 95.6), (10.6, 92.4), (10.2, 91.6),
            (9.0, 91.2), (9.5, 90.2), (8.7, 89.6), (9.2, 88.9), (8.4, 87.4), (6.0, 86.2), (3.5, 86.4), (2.5, 84),
            (-2, 84)]
    P.poly([(u, v + dv) for u, v in face], skin)
    eye(P, 6.2, 95.0 + dv)
    P.stroke([(4.6, 96.9 + dv), (7.6, 97.2 + dv)], BLACK, 0.55)       # eyebrow
    if female:
        P.ellipse(8.6, 89.5 + dv, 0.5, 0.25, RED, outline=False)


def eye(P, u, v):
    P.ellipse(u, v, 1.7, 0.75, WHITE)
    P.ellipse(u + 0.25, v, 0.6, 0.6, BLACK, outline=False)
    P.stroke([(u - 1.7, v), (u - 4.2, v - 0.4)], BLACK, 0.45)            # kohl line


def wig(P, dv, style, colour=BLACK):
    if style == "short":
        lst = [(6.8, 99.8), (5, 101.8), (0, 102.3), (-5, 100), (-6.6, 95), (-6, 88.5), (1.5, 87.5), (1.8, 92), (3.4, 98)]
    elif style == "long":
        lst = [(6.8, 99.8), (5, 101.8), (0, 102.6), (-5.5, 100.4), (-7.4, 94), (-7.4, 80), (-3, 78.5), (0.5, 80.5),
               (2.2, 92), (3.6, 98)]
    else:  # tripartite god wig with a lappet over the shoulder
        lst = [(6.0, 99.0), (4, 101), (-1, 101.5), (-6, 99), (-7.6, 92), (-7.4, 82), (-3.6, 80.2), (-1, 82),
               (0.5, 79.6), (4.2, 80.2), (4.4, 88), (3.2, 96)]
    P.poly([(u, v + dv) for u, v in lst], colour)
    if colour == BLUE:
        for k in range(9):
            y = 81 + k * 2.2 + dv
            P.stroke([(-7.2, y), (-1.2, y + 0.4)], BLACK, 0.35)
    else:
        for k in range(6):
            u = -5.5 + k * 1.6
            P.stroke([(u, 100 + dv), (u - 0.4, 88 + dv)], (60, 54, 50), 0.2)


def head_jackal(P, dv):
    shape = [(-4, 92), (-2, 99), (-1.5, 106.5), (0.5, 107), (1.8, 100.5), (3.5, 100), (4.6, 106.8), (6.4, 106.5),
             (6.4, 99), (8.2, 96.6), (15.6, 93.6), (15.6, 92.4), (9.0, 90.6), (5.0, 88.4), (2.0, 86)]
    P.poly([(u, v + dv) for u, v in shape], BLACK)
    P.poly([(u, v + dv) for u, v in [(0, 101), (-0.5, 105), (0.5, 105)]], RED, outline=False)
    P.ellipse(7.2, 96.0 + dv, 1.1, 0.5, WHITE)
    P.ellipse(7.5, 96.0 + dv, 0.35, 0.35, BLACK, outline=False)


def head_ibis(P, dv):
    shape = [(-3.6, 92), (-2, 99), (2.5, 100.6), (6.0, 98.6), (7.2, 96.8), (11, 93.8), (15.4, 89.8), (17.4, 86.4),
             (16.8, 86.2), (14.6, 88.6), (10.4, 91.8), (6.6, 93.6), (4.2, 90), (2, 86)]
    P.poly([(u, v + dv) for u, v in shape], BLACK)
    P.ellipse(4.6, 96.6 + dv, 0.9, 0.7, WHITE)
    P.ellipse(4.8, 96.6 + dv, 0.35, 0.35, BLACK, outline=False)


def head_falcon(P, dv):
    shape = [(-4, 92), (-3, 98.5), (1, 101.2), (5.2, 100.4), (8, 97.8), (9.4, 95.6), (9.8, 93.2), (8.6, 92.0),
             (8.4, 93.6), (6.6, 93.2), (5.4, 90), (2, 86)]
    P.poly([(u, v + dv) for u, v in shape], GREEN)
    P.ellipse(5.4, 96.4 + dv, 1.0, 0.9, WHITE)
    P.ellipse(5.6, 96.4 + dv, 0.45, 0.45, BLACK, outline=False)
    P.stroke([(5.0, 95.4 + dv), (4.4, 92.2 + dv), (5.6, 91 + dv)], BLACK, 0.7)    # falcon cheek mark


def crown(P, dv, kind):
    if kind == "khepresh":   # the blue war crown, dotted with gold discs, with a rearing cobra
        lst = [(6.8, 99.8), (5.6, 102.8), (2, 108.5), (-4, 112.4), (-7.8, 110), (-6.8, 103), (-7.6, 93), (-6.4, 89.6), (-3.6, 89.2), (-2.4, 92.6), (0.6, 98.4)]
        P.poly([(u, v + dv) for u, v in lst], BLUE, dh=8)
        for (u, v) in [(-4, 109), (-1, 107), (2, 105.4), (-5, 105), (-2, 103), (1, 101.6), (-5, 100.2), (-3, 99.4)]:
            P.ellipse(u, v + dv, 0.55, 0.55, GOLD, outline=False, dh=10)
        P.stroke([(6.6, 100.4 + dv), (-6.4, 101.2 + dv)], GOLD, 0.8, dh=10)
        uraeus(P, 6.4, 100.4 + dv)
    elif kind == "atef":     # Osiris: white crown flanked by ostrich plumes
        P.poly([(u, v + dv) for u, v in [(4.6, 100), (3, 110), (1.4, 116), (-1.4, 116), (-3, 110), (-4.6, 100)]], WHITE, dh=8)
        P.ellipse(0, 117, 1.2, 1.2, GOLD, dh=8)
        P.poly([(u, v + dv) for u, v in [(4.6, 100), (7.6, 113), (6.8, 116), (4, 104)]], WHITE)
        P.poly([(u, v + dv) for u, v in [(-4.6, 100), (-7.6, 113), (-6.8, 116), (-4, 104)]], WHITE)
        uraeus(P, 5.6, 100.6 + dv)
    elif kind == "double":   # red and white crowns of the two lands
        P.poly([(u, v + dv) for u, v in [(6.6, 99.4), (6.0, 108.8), (2.2, 108.8), (1.0, 105), (-5.6, 105.6), (-6.8, 97.5), (-4, 96)]], RED, dh=6)
        P.poly([(u, v + dv) for u, v in [(1.0, 105), (2.2, 108.8), (0.6, 118), (-1.4, 119.5), (-3.8, 117), (-5.2, 105.6)]], WHITE, dh=8)
        P.stroke([(6.0, 106 + dv), (8.6, 109.4 + dv), (8.0, 111.4 + dv)], GOLD, 0.6)
    elif kind == "vulture_disk":   # vulture cap, low crown, cow horns and sun disc
        P.poly([(u, v + dv) for u, v in [(6.4, 100), (3, 102.6), (-3, 102.2), (-7.6, 97), (-7.4, 80), (-3.4, 78.6), (0.2, 80.6), (2.4, 92), (3.6, 98)]], GOLD, dh=6)
        for k in range(8):
            P.stroke([(-6.6 + k * 0.1, 98 - k * 2.2 + dv), (1.2, 98.6 - k * 2.0 + dv)], BLUE, 0.6, dh=7)
        P.ellipse(5.4, 101.2 + dv, 1.4, 0.8, GOLD, dh=8)               # vulture head on the brow
        P.poly([(u, v + dv) for u, v in [(-4.6, 102), (4.0, 102.2), (4.4, 105.2), (-5.0, 105.0)]], RED, dh=8)
        P.limb([(-6.4, 105.0 + dv), (-9.0, 109 + dv), (-6.6, 115.6 + dv)], [1.2, 1.4, 0.8], BLACK, dh=8)
        P.limb([(5.6, 105.0 + dv), (8.2, 109 + dv), (5.8, 115.6 + dv)], [1.2, 1.4, 0.8], BLACK, dh=8)
        P.ellipse(-0.4, 111.8 + dv, 5.6, 5.6, RED, dh=10)
    elif kind == "disk":     # Ra: sun disc with a cobra
        P.ellipse(0, 107.4 + dv, 6.4, 6.4, RED, dh=8)
        uraeus(P, 5.8, 101.4 + dv)


def uraeus(P, u, v):
    P.limb([(u - 1.4, v), (u + 0.4, v + 0.4), (u + 1.2, v + 2.6), (u + 0.6, v + 3.6)], [0.9, 1.1, 1.6, 1.0], GOLD, dh=10)


def collar(P, dv):
    for k, colour in enumerate([GOLD, BLUE, RED, GREEN, GOLD]):
        r = 9.6 - k * 1.6
        P.ellipse(2.0, 84.0 + dv, r, r * 0.62, colour, a0=180, a1=360, n=24, dh=4)


def figure(cv, x, ground, height, facing=1, *, skin=SKIN_M, head="human", wig_style="short", wig_colour=BLACK,
           crown_kind=None, garment="kilt", arms=None, held=None, female=False, seated=False, stride=True, h=170):
    """One standing (or seated) figure. arms: {'back': [(elbow), (wrist)], 'front': [...]}, held: per arm item."""
    P = Pose(cv, x, ground, height, facing, h)
    dv = -12 if seated else 0
    arms = arms or {"back": [(-12, 66), (-11, 52)], "front": [(12, 66), (13, 52)]}
    held = held or {}

    # Legs.
    if seated:
        P.poly([(-14, 0), (-4, 0), (-4, 42), (-14, 42)], RED)                 # block throne
        P.poly([(-15, 40), (-3, 40), (-3, 45), (-15, 45)], GOLD)
        for k in range(3):
            P.stroke([(-13, 8 + k * 11), (-5, 8 + k * 11)], GOLD, 0.6)
    if seated and garment == "mummy":
        pass
    elif seated:
        for k, (du, shade) in enumerate([(-2, 0.85), (0, 1.0)]):
            col = tuple(int(c * shade) for c in skin)
            P.limb([(du - 2, 40), (du + 14, 40), (du + 15, 21), (du + 15, 3)], [10, 8, 5, 4], col)
            P.poly([(du + 12, 0), (du + 24, 0), (du + 24, 1.8), (du + 16, 4), (du + 13, 4)], col)
    else:
        spread = 1.0 if stride else 0.35
        back_leg = [(-3, 50), (-3 - 4 * spread, 28), (-3 - 7 * spread, 3)]
        front_leg = [(3, 50), (3 + 5 * spread, 28), (3 + 10 * spread, 3)]
        for leg, shade in [(back_leg, 0.85), (front_leg, 1.0)]:
            col = tuple(int(c * shade) for c in skin)
            P.limb(leg, [9, 6, 3.6], col)
            ax = leg[2][0]
            P.poly([(ax - 3.4, 0), (ax + 9.6, 0), (ax + 9.6, 1.6), (ax + 2, 4.2), (ax - 2.6, 4.2)], col)

    # Back arm (behind the body).
    def arm(which, shade):
        sh = (-11, 80 + dv) if which == "back" else (11, 80 + dv)
        elbow, wrist = arms[which]
        elbow, wrist = (elbow[0], elbow[1] + dv), (wrist[0], wrist[1] + dv)
        col = tuple(int(c * shade) for c in skin)
        P.limb([sh, elbow, wrist], [6.2, 4.4, 3.2], col)
        ang = math.degrees(math.atan2(wrist[1] - elbow[1], wrist[0] - elbow[0]))
        hu, hv = wrist[0] + 2.2 * math.cos(math.radians(ang)), wrist[1] + 2.2 * math.sin(math.radians(ang))
        item = held.get(which)
        if item in ("open", None):
            P.ellipse(hu, hv, 3.0, 1.6, col, rot=ang)
            P.ellipse(wrist[0] + 1.0, wrist[1] + 1.3, 1.6, 0.7, col, rot=ang + 40)   # thumb
        else:
            P.ellipse(hu - 0.6, hv, 1.9, 1.9, col)
        return hu, hv

    back_hand = arm("back", 0.85)

    # Body and clothing.
    torso = [(-13, 81.5), (-12, 84), (-2, 85), (5, 85), (12, 84), (13, 81.5), (11.5, 75), (12.6, 70) if not female else (12.0, 72),
             (7, 58), (-5, 58), (-10.5, 75)]
    if garment == "mummy" and seated:
        P.poly([(-12, 72), (12, 72), (11, 52), (17, 44), (17, 4), (8, 4), (8, 34), (-4, 34), (-9, 46)], WHITE)
        for k in range(12):
            y = 70 - k * 5.4
            P.stroke([(-9, y), (16 if y < 44 else 10, y - 1.8)], (190, 184, 168), 0.4)
    elif garment == "mummy":
        P.poly([(u, v + dv) for u, v in [(-12, 84), (12, 84), (11, 60), (9, 30), (8, 4), (-5, 4), (-7, 30), (-10, 60)]], WHITE)
        for k in range(14):
            y = 80 - k * 5.4
            P.stroke([(-9 + k * 0.1, y + dv), (9, y - 1.8 + dv)], (190, 184, 168), 0.4)
    else:
        P.poly([(u, v + dv) for u, v in torso], skin)
        if female:
            P.ellipse(10.8, 72.5 + dv, 2.2, 2.0, skin)
    if garment == "kilt":
        P.poly([(u, v + dv) for u, v in [(-6.4, 61), (8.2, 61), (11.8, 44), (15.4, 36), (-9.4, 35)]], WHITE, dh=3)
        P.poly([(u, v + dv) for u, v in [(6.6, 59), (15.4, 36), (7.0, 36)]], (226, 216, 190), dh=4)
        for k in range(6):
            P.stroke([(-4 + k * 2.4, 59 + dv), (-7 + k * 3.4, 36 + dv)], (180, 170, 150), 0.25)
        P.poly([(u, v + dv) for u, v in [(-6.6, 58.5), (8.2, 58.5), (8.4, 62), (-6.4, 62)]], GOLD, dh=5)
    elif garment == "robe":   # sheer white linen robe down to the ankles
        robe = [(-13, 82), (-4, 85), (8, 85), (13.5, 82), (13, 74), (9, 60), (18, 6), (-12, 6), (-7, 60), (-11, 74)]
        cv.c.polygon(P.pts([(u, v + dv) for u, v in robe]), fill=(244, 240, 228, 205))
        cv.c.line(P.pts([(u, v + dv) for u, v in robe + robe[:1]]), fill=LINE + (255,), width=cv.line_width)
        cv.hd.polygon(P.pts([(u, v + dv) for u, v in robe]), fill=h + 3)
        for k in range(8):
            P.stroke([(-5 + k * 2.0, 58 + dv), (-10 + k * 3.8, 7 + dv)], (200, 194, 180), 0.25)
        P.stroke([(-6, 60 + dv), (9, 60 + dv)], RED, 0.6)
    elif garment == "sheath":
        P.poly([(u, v + dv) for u, v in [(-6.4, 72), (10.8, 71), (8.2, 58), (6.4, 30), (4.6, 5), (-6.4, 5), (-6.6, 30), (-6.8, 58)]],
               (232, 224, 204) if not seated else (232, 224, 204), dh=3)
        for k in range(10):
            P.stroke([(-6 + k * 1.6, 70 + dv), (-6 + k * 1.1, 6 + dv)], (205, 196, 176), 0.2)
        P.stroke([(-1, 84 + dv), (0, 71 + dv)], RED, 0.8)
        P.stroke([(6, 84 + dv), (5, 71 + dv)], RED, 0.8)
    elif garment == "god":    # a god's short kilt with a beaded corselet
        P.poly([(u, v + dv) for u, v in [(-11, 77), (11.5, 77), (7, 58), (-5, 58)]], GREEN, dh=3)
        for k in range(8):
            P.stroke([(-9 + k * 0.6, 76 - k * 2.4 + dv), (10 - k * 0.6, 76 - k * 2.4 + dv)], GOLD, 0.25)
        P.poly([(u, v + dv) for u, v in [(-6.4, 61), (8.2, 61), (12.8, 40), (-8.6, 40)]], OCHRE, dh=3)
        for k in range(7):
            P.stroke([(-4 + k * 2.2, 60 + dv), (-7 + k * 3.0, 41 + dv)], RED, 0.25)
        P.poly([(u, v + dv) for u, v in [(-6.6, 58.5), (8.2, 58.5), (8.4, 62), (-6.4, 62)]], GOLD, dh=5)

    collar(P, dv)

    # Head.
    if head == "human":
        head_human(P, dv, skin, female)
        if crown_kind not in ("vulture_disk",) and wig_style != "none":
            wig(P, dv, "long" if female else wig_style, wig_colour)
    elif head == "jackal":
        wig(P, dv, "god", BLUE)
        head_jackal(P, dv)
    elif head == "ibis":
        wig(P, dv, "god", BLUE)
        head_ibis(P, dv)
    elif head == "falcon":
        wig(P, dv, "god", BLUE)
        head_falcon(P, dv)
    if crown_kind:
        crown(P, dv, crown_kind)

    # Front arm (in front of the body).
    front_hand = arm("front", 1.0)
    return P, back_hand, front_hand


def seated_god(cv, x, ground, height, facing, head, colour, wig_colour=BLUE, h=150):
    """A small seated judge wrapped in a cloak, holding a feather on the knee."""
    P = Pose(cv, x, ground, height, facing, h)
    P.poly([(-8, 0), (12, 0), (16, 22), (14, 48), (8, 62), (-6, 64), (-10, 50), (-8, 24)], colour)   # cloaked body
    P.poly([(-12, 0), (-8, 0), (-8, 34), (-12, 34)], OCHRE)                                         # block seat
    for k in range(4):
        P.stroke([(-6 + k * 4, 2), (-2 + k * 4, 58)], tuple(max(0, c - 40) for c in colour), 0.4)
    dv = -24
    if head == "human":
        head_human(P, dv, SKIN_M)
        wig(P, dv, "god", wig_colour)
        P.stroke([(9.6, 86 + dv), (10.6, 80 + dv), (12, 78 + dv)], BLACK, 1.0)   # divine beard
    elif head == "jackal":
        wig(P, dv, "god", wig_colour)
        head_jackal(P, dv)
    elif head == "falcon":
        wig(P, dv, "god", wig_colour)
        head_falcon(P, dv)
    elif head == "ibis":
        wig(P, dv, "god", wig_colour)
        head_ibis(P, dv)
    feather(P, 14, 30, 1.8)


def ammit(cv, x, ground, height, facing, h=170):
    """The Devourer: crocodile head, lion's mane and forelegs, hippopotamus hindquarters, crouching."""
    P = Pose(cv, x, ground, height, facing, h)
    hippo = (156, 120, 96)
    lion = (206, 156, 84)
    # Hindquarters (hippopotamus), crouched.
    P.poly([(-30, 4), (-34, 18), (-30, 34), (-18, 40), (-4, 40), (2, 30), (0, 8), (-6, 2)], hippo)
    P.limb([(-22, 22), (-24, 8), (-18, 2)], [12, 9, 7], hippo)
    P.poly([(-26, 0), (-12, 0), (-12, 3), (-24, 4)], hippo)
    P.stroke([(-32, 26), (-38, 18), (-36, 12)], hippo, 1.6)        # tail
    # Lion forequarters and legs.
    P.poly([(-6, 38), (8, 50), (20, 50), (24, 36), (18, 20), (4, 18), (-4, 22)], lion)
    P.limb([(14, 30), (16, 14), (18, 2)], [9, 6, 5], lion)
    P.poly([(14, 0), (26, 0), (26, 2.6), (16, 4)], lion)
    for k in range(4):
        P.stroke([(22 + k * 1.0, 0.2), (23 + k * 1.0, 2.4)], BLACK, 0.3)
    # Mane (layered tufts, striped like the old papyri).
    mane = [(4, 52), (10, 60), (22, 62), (30, 54), (28, 40), (22, 30), (14, 34), (8, 44)]
    P.poly(mane, (190, 96, 110))
    for k in range(7):
        P.stroke([(8 + k * 3, 58 - k * 0.6), (12 + k * 2.4, 36 + k * 0.4)], (150, 60, 80), 0.5)
    # Crocodile head with open jaws.
    P.poly([(22, 58), (30, 61), (46, 58), (50, 56), (50, 54), (34, 54), (28, 52)], GREEN)
    P.poly([(28, 50), (34, 50.6), (48, 49), (49, 47.6), (34, 46.6), (24, 46)], GREEN)
    for k in range(7):
        P.poly([(35 + k * 2, 54), (36 + k * 2, 52.4), (37 + k * 2, 54)], WHITE, outline=False)
        P.poly([(35 + k * 2, 49.8), (36 + k * 2, 51.2), (37 + k * 2, 49.8)], WHITE, outline=False)
    P.ellipse(30, 59, 1.4, 1.0, (230, 200, 60))
    P.ellipse(30.3, 59, 0.4, 0.8, BLACK, outline=False)
    for k in range(5):
        P.stroke([(32 + k * 3, 59.6 - k * 0.3), (33 + k * 3, 58.6 - k * 0.3)], (30, 80, 50), 0.4)


def scale_of_judgement(cv, x, ground, height, h=165, tilt=0.0):
    """The great balance: a post with a baboon of Thoth on top, a heart on one pan, a feather on the other."""
    P = Pose(cv, x, ground, height, 1, h)
    P.poly([(-8, 0), (8, 0), (6, 6), (-6, 6)], WHITE)                     # base
    P.limb([(0, 6), (0, 86)], [2.4, 2.0], BLACK)                          # post
    for k in range(5):
        P.stroke([(-1.2, 14 + k * 16), (1.2, 14 + k * 16)], GOLD, 0.8)
    # Baboon of Thoth squatting on the top.
    P.poly([(-3, 86), (5, 86), (6, 92), (3, 96), (-2, 95), (-4, 90)], (120, 140, 120))
    P.ellipse(4.4, 96.4, 2.6, 2.2, (120, 140, 120))
    P.ellipse(6.2, 96.0, 1.4, 1.0, (200, 120, 110))
    P.ellipse(4.2, 102.6, 2.0, 2.0, RED)                                  # moon disc
    # Beam and pans.
    a = math.radians(tilt)
    left = (-26 * math.cos(a), 84 - 26 * math.sin(a))
    right = (26 * math.cos(a), 84 + 26 * math.sin(a))
    P.limb([left, (0, 84), right], [1.6, 2.0, 1.6], BLACK)
    for end, item in [(left, "heart"), (right, "feather")]:
        u, v = end
        bottom = v - 50
        P.stroke([(u, v), (u - 4, bottom + 2)], RED, 0.35)
        P.stroke([(u, v), (u + 4, bottom + 2)], RED, 0.35)
        P.stroke([(u, v), (u, bottom + 2)], RED, 0.35)
        P.ellipse(u, bottom + 1.2, 5.4, 1.4, GOLD, a0=0, a1=180)
        if item == "heart":
            heart_jar(P, u, bottom + 2.4, 1.6)
        else:
            feather(P, u, bottom + 2.4, 1.3)
    # Plumb line hanging from the beam centre.
    P.stroke([(0.8, 84), (2.4, 66)], RED, 0.3)
    P.ellipse(2.4, 65, 0.8, 1.2, GOLD)


def shrine(cv, x0, x1, ground, top, h=140):
    """A shrine canopy with a cobra frieze over Osiris's throne."""
    c = cv
    c.rect(x0, top, x1, top + 30 * SS, GOLD + (255,), h)
    for k in range(int((x1 - x0) / (18 * SS))):
        cx = x0 + 9 * SS + k * 18 * SS
        c.poly([(cx - 5 * SS, top), (cx + 5 * SS, top), (cx + 3 * SS, top - 22 * SS), (cx, top - 28 * SS), (cx - 3 * SS, top - 22 * SS)],
               GOLD + (255,), h + 10)
        c.poly([(cx - 2 * SS, top - 18 * SS), (cx + 2 * SS, top - 18 * SS), (cx, top - 8 * SS)], RED + (255,), h + 12, outline=False)
    c.rect(x0, top + 30 * SS, x0 + 10 * SS, ground, (200, 160, 80, 255), h)
    c.rect(x1 - 10 * SS, top + 30 * SS, x1, ground, (200, 160, 80, 255), h)
    for k in range(int((ground - top) / (30 * SS))):
        y = top + 34 * SS + k * 30 * SS
        c.rect(x0 + 1 * SS, y, x0 + 9 * SS, y + 14 * SS, BLUE + (255,), h + 3)
        c.rect(x1 - 9 * SS, y, x1 - 1 * SS, y + 14 * SS, GREEN + (255,), h + 3)


# ---------------------------------------------------------------------------
# Hieroglyph text
# ---------------------------------------------------------------------------

GLYPHS = ["\U000132F9", "\U00013080", "\U000131F3", "\U000132BD", "\U00013143", "\U0001313F", "\U000133CF",
          "\U00013216", "\U000130ED", "\U00013193", "\U000131CB", "\U000130C0", "\U0001340D", "\U000133BF",
          "\U00013171", "\U0001308B", "\U00013153", "\U000132AA", "\U00013000", "\U0001309D", "\U000133ED",
          "\U00013283", "\U0001310E", "\U000133E0", "\U0001321D", "\U0001325D", "\U000131BC", "\U00013254"]
INKS = [BLUE, RED, GREEN, BLACK, BLUE, OCHRE]
_fonts = {}


def glyph_font(size):
    if size not in _fonts:
        _fonts[size] = ImageFont.truetype(FONT_PATH, size)
    return _fonts[size]


def text_column(cv, x, y0, y1, size, rnd, inks=None, h=None, rule=None, flip=False):
    """A column of hieroglyphs between y0 and y1 centred on x, with optional ruling lines."""
    f = glyph_font(int(size))
    y = y0
    while y + size <= y1:
        g = rnd.choice(GLYPHS)
        ink = rnd.choice(inks or INKS)
        tile = Image.new("L", (int(size * 1.4), int(size * 1.4)), 0)
        ImageDraw.Draw(tile).text((size * 0.7, size * 0.7), g, font=f, fill=255, anchor="mm")
        if flip:
            tile = tile.transpose(Image.FLIP_LEFT_RIGHT)
        bbox = tile.getbbox()
        if not bbox:
            continue
        tile = tile.crop(bbox)
        px, py = int(x - tile.width / 2), int(y)
        cv.colour.paste(Image.new("RGBA", tile.size, ink + (255,)), (px, py), tile)
        if h is not None:
            cv.height.paste(Image.new("L", tile.size, h), (px, py), tile)
        y += tile.height + size * 0.18
    if rule:
        for dx in (-size * 0.72, size * 0.72):
            cv.c.line([(x + dx, y0 - size * 0.1), (x + dx, y1)], fill=rule + (255,), width=max(2, int(size * 0.06)))


# ---------------------------------------------------------------------------
# Backgrounds and finishing
# ---------------------------------------------------------------------------


def noise(shape, scale, seed, octaves=4):
    rng = np.random.default_rng(seed)
    out = np.zeros(shape, np.float32)
    amp, total = 1.0, 0.0
    for o in range(octaves):
        cells = (max(2, int(shape[0] / scale * 2 ** o)), max(2, int(shape[1] / scale * 2 ** o)))
        small = Image.fromarray((rng.random(cells) * 255).astype(np.uint8))
        big = np.asarray(small.resize((shape[1], shape[0]), Image.BICUBIC), np.float32) / 255.0
        out += big * amp
        total += amp
        amp *= 0.5
    return out / total


def papyrus_ground(seed):
    """Papyrus sheet: beige with criss-crossed fibres and darker joins."""
    rng = np.random.default_rng(seed)
    h, w = H * SS, W * SS
    base = np.array([214, 190, 140], np.float32)
    fib_h = np.asarray(Image.fromarray((rng.random((h, 64)) * 255).astype(np.uint8)).resize((w, h), Image.BILINEAR), np.float32) / 255
    fib_v = np.asarray(Image.fromarray((rng.random((64, w)) * 255).astype(np.uint8)).resize((w, h), Image.BILINEAR), np.float32) / 255
    blotch = noise((h, w), 300, seed + 1)
    shade = 0.86 + 0.08 * fib_h + 0.06 * fib_v + 0.12 * (blotch - 0.5)
    img = base[None, None, :] * shade[:, :, None]
    for k in range(1, 6):             # sheet joins
        x = int(w * k / 6)
        img[:, x - 6:x + 6] *= 0.93
    return np.clip(img, 0, 255), (fib_h * 0.5 + fib_v * 0.5)


def plaster_ground(seed, tint=(222, 206, 172)):
    h, w = H * SS, W * SS
    n1 = noise((h, w), 220, seed)
    n2 = noise((h, w), 30, seed + 7, 3)
    shade = 0.9 + 0.12 * (n1 - 0.5) + 0.08 * (n2 - 0.5)
    img = np.array(tint, np.float32)[None, None, :] * shade[:, :, None]
    return np.clip(img, 0, 255), n2


def finish(name, cv, ground, grain, relief=1.0, weather=0.35, seed=0, sky=None):
    """Composites the paint over the ground, weathers it, and writes _diff and _nor."""
    h, w = H * SS, W * SS
    paint = np.asarray(cv.colour, np.float32)
    alpha = paint[:, :, 3:4] / 255.0
    # Worn paint: flakes and faded patches let the ground show through.
    wear = noise((h, w), 90, seed + 3, 5)
    flakes = np.clip((wear - (1.0 - weather * 0.55)) * 6.0, 0, 1)[:, :, None]
    fade = 0.86 + 0.14 * noise((h, w), 400, seed + 4)[:, :, None]
    colour = paint[:, :, :3] * fade + (1 - fade) * ground
    a = alpha * (1 - flakes * 0.85)
    img = ground * (1 - a) + colour * a

    # Height map: drawn heights, softened, plus surface grain.
    hm = np.asarray(cv.height.filter(ImageFilter.GaussianBlur(SS * 2.2)), np.float32) / 255.0
    hm = hm * relief + grain * 0.04 - flakes[:, :, 0] * 0.03
    # Gentle ambient occlusion in the recesses, baked into the colour.
    blurred = np.asarray(Image.fromarray((np.clip(hm, 0, 1) * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(SS * 8)), np.float32) / 255
    ao = np.clip(1.0 - (blurred - hm) * 3.0, 0.75, 1.05)
    img = img * ao[:, :, None]
    # Dust and grime toward the bottom.
    grime = np.linspace(0.0, 1.0, h)[:, None] ** 3 * 0.18
    img = img * (1 - grime[:, :, None]) + np.array([120, 96, 70])[None, None, :] * grime[:, :, None]

    diff = Image.fromarray(np.clip(img, 0, 255).astype(np.uint8)).resize((W, H), Image.LANCZOS)
    hsmall = np.asarray(Image.fromarray((np.clip(hm, 0, 1) * 65535).astype(np.uint16)).resize((W, H), Image.BILINEAR), np.float32) / 65535 \
        if False else np.asarray(Image.fromarray((np.clip(hm, 0, 1) * 255).astype(np.uint8)).resize((W, H), Image.LANCZOS), np.float32) / 255
    strength = 9.0
    dx = (np.roll(hsmall, -1, 1) - np.roll(hsmall, 1, 1)) * strength
    dy = (np.roll(hsmall, -1, 0) - np.roll(hsmall, 1, 0)) * strength
    nx, ny, nz = -dx, dy, np.ones_like(dx)        # OpenGL convention: green points up
    length = np.sqrt(nx * nx + ny * ny + nz * nz)
    nor = np.stack([nx / length, ny / length, nz / length], -1) * 0.5 + 0.5
    os.makedirs(OUT, exist_ok=True)
    diff.save(os.path.join(OUT, name + "_diff.png"))
    Image.fromarray((nor * 255).astype(np.uint8)).save(os.path.join(OUT, name + "_nor.png"))
    print("Painted", name)


def border(cv, colours, thickness, h=None, inset=0):
    """Coloured bands framing the picture (top and bottom)."""
    y = inset
    for colour in colours:
        cv.rect(0, y, cv.w, y + thickness, colour + (255,), h)
        cv.rect(0, cv.h - y - thickness, cv.w, cv.h - y, colour + (255,), h)
        y += thickness


def kheker(cv, y, height, h=None):
    """The kheker frieze: a row of tied reed bundles along the top of a tomb wall."""
    step = height * 0.5
    x = 0
    while x < cv.w:
        cv.poly([(x + step * 0.1, y + height), (x + step * 0.1, y + height * 0.35), (x + step * 0.5, y),
                 (x + step * 0.9, y + height * 0.35), (x + step * 0.9, y + height)],
                (GREEN if int(x / step) % 3 == 0 else RED if int(x / step) % 3 == 1 else BLUE) + (255,), h)
        cv.rect(x + step * 0.1, y + height * 0.55, x + step * 0.9, y + height * 0.65, GOLD + (255,), h)
        x += step


def stars(cv, x0, y0, x1, y1, rnd, size, colour=GOLD):
    for _ in range(int((x1 - x0) * (y1 - y0) / (size * size * 18))):
        cx, cy = rnd.uniform(x0, x1), rnd.uniform(y0, y1)
        pts = []
        for k in range(10):
            r = size if k % 2 == 0 else size * 0.38
            a = math.pi / 2 + k * math.pi / 5
            pts.append((cx + r * math.cos(a), cy - r * math.sin(a)))
        cv.poly(pts, colour + (255,), None, outline=False)


# ---------------------------------------------------------------------------
# The murals
# ---------------------------------------------------------------------------

def a(c):
    return c + (255,)


def mural_judgement():
    """Papyrus: Horus leads the scribe to the scale; Thoth records; Osiris waits enthroned."""
    rnd = random.Random(11)
    cv = Canvas(110)
    ground, fibre = papyrus_ground(11)
    S = SS
    # Frame lines.
    for y in (40 * S, 50 * S):
        cv.rect(0, y, cv.w, y + 4 * S, a(BLACK))
    cv.rect(0, 980 * S, cv.w, 992 * S, a(RED))
    cv.rect(0, 996 * S, cv.w, 1000 * S, a(BLACK))
    # Upper register: seated judges facing right, each holding the feather of truth.
    cv.rect(260 * S, 262 * S, 1790 * S, 270 * S, a(WHITE))
    heads = ["human", "falcon", "jackal", "human", "ibis", "human", "falcon", "human", "jackal", "human", "human", "falcon"]
    cloaks = [WHITE, GREEN, OCHRE, WHITE, GREEN, OCHRE, WHITE, GREEN, OCHRE, WHITE, GREEN, OCHRE]
    for k in range(12):
        seated_god(cv, (300 + k * 124) * S, 262 * S, 170 * S, 1, heads[k], cloaks[k], BLUE if k % 2 else BLACK)
    # The scribe kneeling in praise at the left of the top register.
    P = Pose(cv, 120 * S, 262 * S, 190 * S, 1)
    P.poly([(-10, 0), (20, 0), (18, 30), (8, 40), (-8, 34)], (244, 240, 228))
    head_human(P, -30, SKIN_M)
    wig(P, -30, "short")
    collar(P, -30)
    P.limb([(10, 48), (16, 56), (19, 70)], [5, 4, 3], SKIN_M)
    P.ellipse(19.5, 72, 1.6, 3.0, SKIN_M)
    P.limb([(6, 46), (12, 54), (14, 66)], [5, 4, 3], (140, 70, 40))
    P.ellipse(14.5, 68, 1.6, 3.0, (140, 70, 40))
    # Text band between the registers: columns of ink hieroglyphs.
    for k in range(46):
        text_column(cv, (40 + k * 43) * S, 290 * S, 420 * S, 30 * S, rnd, [BLACK, BLACK, BLACK, RED], rule=BLACK)
    cv.rect(0, 430 * S, cv.w, 434 * S, a(BLACK))

    floor = 960 * S
    big = 470 * S
    # Horus leads the deceased by the hand.
    figure(cv, 140 * S, floor, big, 1, skin=SKIN_M, garment="robe", wig_style="short",
           arms={"back": [(-10, 64), (-6, 50)], "front": [(14, 66), (20, 60)]}, held={"back": "fist"})
    figure(cv, 330 * S, floor, big * 1.02, -1, head="falcon", crown_kind="double", garment="god", skin=SKIN_M,
           arms={"back": [(-14, 66), (-22, 58)], "front": [(12, 66), (12, 52)]}, held={"front": "fist"})
    ankh(Pose(cv, 330 * S, floor, big * 1.02, -1), 13, 46, 4.0)
    # The scale, with Anubis checking the plumb line and Ammit waiting beside it.
    scale_of_judgement(cv, 820 * S, floor, big * 0.98, tilt=-2.0)
    figure(cv, 640 * S, floor, big, 1, head="jackal", garment="god", skin=SKIN_M,
           arms={"back": [(-11, 64), (-10, 50)], "front": [(18, 72), (27, 76)]}, held={"back": "fist"})
    ammit(cv, 1060 * S, floor, big * 0.6, -1)
    for k in range(4):
        text_column(cv, (960 + k * 34) * S, 470 * S, 640 * S, 24 * S, rnd, [BLACK, BLACK, RED])
    # Thoth writes the verdict on his palette.
    _, bh, fh = figure(cv, 1220 * S, floor, big * 1.02, 1, head="ibis", garment="god", skin=SKIN_M,
                       arms={"back": [(6, 70), (16, 72)], "front": [(14, 64), (20, 74)]}, held={"back": "fist", "front": "fist"})
    PT = Pose(cv, 1220 * S, floor, big * 1.02, 1)
    PT.poly([(14, 71), (24, 76), (23.4, 77.4), (13.4, 72.4)], WHITE)                  # palette
    PT.ellipse(22, 76.0, 0.8, 0.5, RED, outline=False)
    PT.ellipse(20, 75.0, 0.8, 0.5, BLACK, outline=False)
    PT.stroke([(19, 74), (24, 82)], (120, 90, 50), 0.5)                               # reed pen
    # Osiris enthroned in his shrine, Isis and Nephthys behind him.
    shrine(cv, 1450 * S, 2000 * S, floor, 470 * S)
    cv.rect(1490 * S, floor - 6 * S, 1960 * S, floor + 4 * S, a(GREEN))
    P, _, _ = figure(cv, 1620 * S, floor - 6 * S, big * 0.9, -1, skin=SKIN_GREEN, garment="mummy", head="human", wig_style="none",
                     crown_kind="atef", seated=True, arms={"back": [(6, 74), (8, 76)], "front": [(6, 72), (8, 74)]},
                     held={"back": "fist", "front": "fist"})
    PO = Pose(cv, 1620 * S, floor - 6 * S, big * 0.9, -1)
    PO.stroke([(9.6, 74), (10.8, 66), (12.2, 64)], BLACK, 1.1)                          # divine beard
    crook_flail(PO, 8, 62, 1.4)
    for k, (dx, crownk) in enumerate([(1760, "vulture_disk"), (1870, "vulture_disk")]):
        figure(cv, dx * S, floor - 6 * S, big * 0.86, -1, skin=SKIN_F, female=True, garment="sheath", crown_kind=crownk,
               arms={"back": [(-6, 78), (12, 86)], "front": [(10, 66), (10, 54)]}, held={"front": "fist"}, stride=False)
    for k in range(5):
        text_column(cv, (1520 + k * 30) * S, 560 * S, 700 * S, 20 * S, rnd, [BLACK, RED])
    finish("mural_judgement", cv, ground, fibre, relief=0.25, weather=0.25, seed=11)


def mural_royal():
    """Painted raised relief: a king in the blue crown offers to a goddess, who answers with life."""
    rnd = random.Random(21)
    cv = Canvas(100)
    ground, grain = plaster_ground(21, (214, 198, 160))
    S = SS
    kheker(cv, 0, 80 * S, 112)
    border(cv, [BLUE, GOLD], 10 * S, 110, inset=0) if False else None
    cv.rect(0, 80 * S, cv.w, 92 * S, a(BLUE), 112)
    cv.rect(0, 92 * S, cv.w, 98 * S, a(GOLD), 112)
    cv.rect(0, 990 * S, cv.w, 1024 * S, a(RED), 104)
    cv.rect(0, 982 * S, cv.w, 990 * S, a(BLACK), 104)
    floor = 1400 * S       # the figures are cut off below the waist, like a close view of a great wall
    big = 1160 * S
    _, _, _ = figure(cv, 520 * S, floor, big, 1, skin=SKIN_M, crown_kind="khepresh", wig_style="none", garment="kilt",
                     arms={"back": [(6, 74), (18, 84)], "front": [(18, 80), (25, 90)]}, held={"back": "open", "front": "open"}, h=175)
    figure(cv, 1540 * S, floor, big, -1, skin=SKIN_F, female=True, garment="sheath", crown_kind="vulture_disk",
           arms={"back": [(-9, 66), (-10, 54)], "front": [(18, 78), (26, 84)]}, held={"front": "fist"}, h=175)
    PQ = Pose(cv, 1540 * S, floor, big, -1, 180)
    ankh(PQ, 27.2, 83.4, 2.4, GOLD, rot=0)
    # Text: columns in sunken relief, framed by blue rules, between and above the figures.
    for k in range(3):
        text_column(cv, (1010 + k * 74) * S, 130 * S, 660 * S, 52 * S, rnd, [BLUE, BLUE, RED, GREEN, OCHRE], h=60, rule=BLUE)
    for k in range(4):
        text_column(cv, (90 + k * 70) * S, 130 * S, 560 * S, 46 * S, rnd, [BLUE, RED, GREEN], h=60, rule=BLUE)
        text_column(cv, (1740 + k * 70) * S, 130 * S, 560 * S, 46 * S, rnd, [BLUE, RED, GREEN], h=60, rule=BLUE, flip=True)
    # A cartouche over the king.
    cv.c.rounded_rectangle([880 * S, 130 * S, 970 * S, 440 * S], radius=44 * S, fill=a(GOLD), outline=a(LINE), width=6 * S)
    cv.hd.rounded_rectangle([880 * S, 130 * S, 970 * S, 440 * S], radius=44 * S, fill=150)
    text_column(cv, 925 * S, 150 * S, 420 * S, 52 * S, rnd, [BLUE, RED], h=90)
    cv.rect(870 * S, 444 * S, 980 * S, 456 * S, a(GOLD), 150)
    finish("mural_royal", cv, ground, grain, relief=1.0, weather=0.42, seed=21)


def mural_offering():
    """Painted relief: bearers bring bread, lotus, ducks and jars to an offering table."""
    rnd = random.Random(31)
    cv = Canvas(100)
    ground, grain = plaster_ground(31, (226, 210, 170))
    S = SS
    kheker(cv, 0, 70 * S, 112)
    cv.rect(0, 70 * S, cv.w, 80 * S, a(RED), 110)
    for k in range(int(cv.w / (40 * S)) + 1):      # zigzag water band at the bottom
        x = k * 40 * S
        cv.poly([(x, 990 * S), (x + 20 * S, 962 * S), (x + 40 * S, 990 * S)], a(BLUE), 104, outline=False)
    cv.rect(0, 990 * S, cv.w, 1024 * S, a(BLUE), 104)
    cv.rect(0, 950 * S, cv.w, 958 * S, a(BLACK), 106)
    floor = 940 * S
    big = 640 * S
    # Offering table at the right, piled high.
    T = Pose(cv, 1860 * S, floor, big, 1, 160)
    T.poly([(-3, 0), (3, 0), (2, 30), (-2, 30)], (180, 120, 70))
    T.poly([(-16, 30), (16, 30), (16, 33), (-16, 33)], (180, 120, 70))
    for k in range(6):
        T.ellipse(-12 + k * 5, 37, 2.6, 4.2, OCHRE)
    for k in range(3):
        T.ellipse(-8 + k * 8, 46, 3.6, 2.2, (110, 160, 70))
    lotus(T, 0, 50, 3.0, stem_to=(0, 46))
    T.poly([(10, 33), (14, 33), (16, 40), (14, 46), (13, 49), (11, 49), (10, 46), (8, 40)], RED)
    # Six bearers facing right.
    gifts = ["jar", "lotus", "duck", "bread", "jar", "lotus"]
    for k in range(6):
        female = k % 2 == 1
        x = (150 + k * 270) * S
        P, bh, fh = figure(cv, x, floor, big, 1, skin=SKIN_F if female else SKIN_M, female=female,
                           garment="sheath" if female else "kilt",
                           arms={"back": [(4, 88), (8, 100)], "front": [(16, 68), (22, 64)]},
                           held={"back": "open", "front": "fist"}, h=170)
        gift = gifts[k]
        if gift == "jar":
            P.poly([(4, 102), (14, 102), (15, 108), (12, 114), (11, 118), (7, 118), (6, 114), (3, 108)], RED)
            P.stroke([(4, 110), (14, 110)], BLUE, 0.8)
        elif gift == "bread":
            P.poly([(2, 101), (16, 101), (14, 105), (4, 105)], OCHRE)
            for j in range(4):
                P.ellipse(4 + j * 3.4, 107, 1.8, 2.4, (190, 130, 60))
        elif gift == "duck":
            P.ellipse(10, 104, 5.4, 2.6, WHITE)
            P.ellipse(15, 106, 1.6, 1.4, GREEN)
            P.poly([(16.4, 106), (18.4, 105.4), (16.4, 105.0)], OCHRE)
        else:
            lotus(P, 8, 102, 2.4)
            lotus(P, 12, 101, 2.0)
        P.stroke([(22, 64), (24, 54)], GREEN, 0.6)          # a lotus stem in the lowered hand
        lotus(P, 24, 54, 1.4)
    for k in range(25):
        text_column(cv, (40 + k * 64) * S, 100 * S, 260 * S, 40 * S, rnd, [BLUE, RED, GREEN, BLACK], h=60, rule=BLUE)
    finish("mural_offering", cv, ground, grain, relief=0.9, weather=0.5, seed=31)


def mural_sky():
    """Nut, the sky, arched over the earth god Geb and held up by Shu; she swallows the evening sun and bears the dawn."""
    rnd = random.Random(41)
    cv = Canvas(100)
    ground, grain = plaster_ground(41, (22, 30, 66))
    S = SS
    stars(cv, 0, 0, cv.w, cv.h, rnd, 6 * S, (214, 182, 100)) if False else None
    for _ in range(260):
        x, y = rnd.uniform(0, cv.w), rnd.uniform(0, cv.h)
        r = rnd.uniform(3, 7) * S
        pts = [(x + (r if k % 2 == 0 else r * 0.38) * math.cos(math.pi / 2 + k * math.pi / 5),
                y - (r if k % 2 == 0 else r * 0.38) * math.sin(math.pi / 2 + k * math.pi / 5)) for k in range(10)]
        cv.poly(pts, (214, 182, 100, 255), None, outline=False)
    body_col = (44, 84, 170)
    N = Pose(cv, 1024 * S, 1000 * S, 900 * S, 1, 150)
    # The arched body: back on top, belly below, hips at the right, shoulders at the left.
    back = [(u, 89 + 2.0 * math.cos(u / 80 * math.pi / 2)) for u in np.linspace(-80, 80, 30)]
    belly = [(u, 81 + 1.5 * math.cos(u / 80 * math.pi / 2)) for u in np.linspace(80, -80, 30)]
    N.poly(back + [(84, 86), (86, 80)] + belly + [(-84, 80), (-84, 88)], body_col)
    N.ellipse(-70, 80, 2.6, 2.2, body_col)                                       # breast
    # Arms reaching down to the ground at the west, legs at the east.
    N.limb([(-82, 86), (-88, 46), (-92, 4)], [4.2, 3.2, 2.6], body_col)
    N.limb([(-78, 84), (-82, 46), (-85, 4)], [4.2, 3.2, 2.6], tuple(int(c * 0.85) for c in body_col))
    N.ellipse(-94, 2.2, 4.2, 1.4, body_col)
    N.ellipse(-87, 2.2, 4.2, 1.4, body_col)
    N.limb([(80, 86), (86, 46), (92, 4)], [6.0, 4.0, 2.8], body_col)
    N.limb([(76, 83), (80, 46), (84, 4)], [6.0, 4.0, 2.8], tuple(int(c * 0.85) for c in body_col))
    N.poly([(88, 0), (98, 0), (98, 1.2), (92, 3), (88, 3)], body_col)
    N.poly([(80, 0), (90, 0), (90, 1.2), (84, 3), (80, 3)], body_col)
    # Head hanging below the shoulders, face down toward the evening sun.
    N.poly([(-74, 82), (-73, 72), (-76, 66), (-81, 66), (-84, 70), (-84, 82)], BLACK)     # wig
    N.poly([(-83.5, 74), (-83.6, 69), (-85.6, 66.2), (-84.4, 65.4), (-82.6, 66.2), (-81.4, 65.2), (-79.6, 66.4), (-80, 70)], SKIN_F)
    N.ellipse(-82.4, 69.4, 0.8, 0.4, WHITE)
    # Stars on her body.
    for k in range(70):
        u = rnd.uniform(-78, 78)
        v = rnd.uniform(82.5, 87.5)
        x, y = N.p(u, v)
        r = 4 * S
        pts = [(x + (r if j % 2 == 0 else r * 0.38) * math.cos(math.pi / 2 + j * math.pi / 5),
                y - (r if j % 2 == 0 else r * 0.38) * math.sin(math.pi / 2 + j * math.pi / 5)) for j in range(10)]
        cv.poly(pts, (240, 214, 120, 255), 156, outline=False)
    # The evening sun at her mouth, the morning sun born at her knees, with rays.
    N.ellipse(-82, 60, 3.4, 3.4, RED, dh=10)
    N.ellipse(78, 56, 3.4, 3.4, RED, dh=10)
    for k in range(9):
        N.stroke([(78 - 3 + k * 0.8, 52), (70 + k * 2.2, 30)], GOLD, 0.35)
    # Shu, god of the air, lifts her with raised arms.
    figure(cv, 1010 * S, 960 * S, 612 * S, 1, skin=SKIN_M, garment="kilt", wig_style="short",
           arms={"back": [(-16, 94), (-14, 112)], "front": [(16, 94), (14, 112)]}, held={"back": "open", "front": "open"}, h=160)
    feather(Pose(cv, 1010 * S, 960 * S, 612 * S, 1), -1, 101.5, 1.5)
    # Geb, the earth, reclining green along the ground with one knee raised.
    G = Pose(cv, 1024 * S, 994 * S, 900 * S, 1, 140)
    G.limb([(-56, 7), (-40, 8), (-20, 6), (10, 5), (40, 4), (66, 3)], [7, 8, 8, 6, 4, 3], SKIN_GREEN)
    G.limb([(14, 6), (28, 16), (42, 5)], [5, 4, 3], tuple(int(c * 0.85) for c in SKIN_GREEN))
    G.limb([(-52, 9), (-44, 20), (-36, 25)], [3.4, 2.8, 2.2], SKIN_GREEN)
    G.ellipse(-35, 25.6, 1.8, 1.0, SKIN_GREEN)
    G.ellipse(-62, 9, 4.0, 4.4, SKIN_GREEN)
    G.poly([(-64, 13.6), (-58, 13), (-57, 8), (-60, 4.8), (-66, 6)], BLACK)
    G.poly([(-62, 4.4), (-64, 0.2), (-61, 2.6)], BLACK)                        # divine beard
    G.poly([(-4, 9), (14, 8), (16, 2), (-6, 2)], WHITE)                        # kilt
    for k in range(6):
        x = (230 + k * 320) * S
        if abs(x - 1010 * S) < 200 * S:
            continue
        text_column(cv, x, 380 * S, 740 * S, 36 * S, rnd, [GOLD, (230, 200, 120), WHITE])
    finish("mural_sky", cv, ground, grain, relief=0.6, weather=0.35, seed=41)


def mural_sunboat():
    """The sun boat of Ra sails the sky river; baboons greet the dawn."""
    rnd = random.Random(51)
    cv = Canvas(100)
    ground, grain = plaster_ground(51, (220, 202, 160))
    S = SS
    kheker(cv, 0, 70 * S, 112)
    cv.rect(0, 70 * S, cv.w, 80 * S, a(BLUE), 110)
    stars(cv, 0, 80 * S, cv.w, 150 * S, rnd, 9 * S)
    cv.rect(0, 150 * S, cv.w, 158 * S, a(BLUE), 110)
    # Water.
    for row in range(4):
        y = (860 + row * 36) * S
        pts = [(x * S, y + 10 * S * math.sin(x / 30.0)) for x in range(0, W + 10, 10)]
        cv.line(pts, a(BLUE), 6 * S, 104)
    floor = 860 * S
    # The boat: a long papyrus hull with upturned ends.
    B = Pose(cv, 1150 * S, floor, 700 * S, 1, 160)
    hull = [(-90, 0), (-70, -6), (70, -6), (92, 8), (104, 26), (98, 28), (86, 10), (70, 4), (-70, 4), (-90, 14), (-100, 30), (-104, 28)]
    B.poly(hull, OCHRE)
    for k in range(12):
        B.stroke([(-66 + k * 12, -5), (-66 + k * 12, 3)], RED, 0.5)
    # An open kiosk with a cobra frieze shelters the sun god.
    for pu in (-20, 22):
        B.limb([(pu, 4), (pu, 64)], [1.6, 1.6], GREEN)
        B.ellipse(pu, 64, 2.2, 1.4, GREEN)
    B.poly([(-24, 64), (26, 64), (26, 69), (-24, 69)], GOLD)
    for k in range(10):
        uu = -22 + k * 5
        B.poly([(uu - 1.2, 69), (uu + 1.2, 69), (uu, 73)], RED)
    B.limb([(-86, 6), (-94, 52)], [1.4, 1.4], (120, 80, 40))                    # steering oar
    B.poly([(-96, 4), (-90, 4), (-94, -18), (-98, -16)], (120, 80, 40))
    # Ra, falcon-headed with the sun disc, seated in the cabin; a helmsman and Thoth aboard.
    figure(cv, 1150 * S, floor - 30 * S, 420 * S, 1, head="falcon", crown_kind="disk", garment="god", seated=True,
           arms={"back": [(6, 70), (10, 72)], "front": [(14, 66), (16, 56)]}, held={"back": "fist", "front": "fist"})
    ankh(Pose(cv, 1150 * S, floor - 30 * S, 420 * S, 1), 17, 40, 3.2)
    figure(cv, 540 * S, floor - 30 * S, 380 * S, 1, head="human", garment="kilt",
           arms={"back": [(-14, 70), (-22, 62)], "front": [(-8, 66), (-18, 58)]}, held={"back": "fist", "front": "fist"})
    figure(cv, 1500 * S, floor - 30 * S, 400 * S, -1, head="ibis", garment="god",
           arms={"back": [(16, 76), (24, 86)], "front": [(18, 74), (26, 84)]}, held={"back": "open", "front": "open"})
    # Rising sun with the scarab, at the bow.
    sun = (1900 * S, 420 * S)
    cv.c.ellipse([sun[0] - 110 * S, sun[1] - 110 * S, sun[0] + 110 * S, sun[1] + 110 * S], fill=a(RED), outline=a(LINE), width=6 * S)
    cv.hd.ellipse([sun[0] - 110 * S, sun[1] - 110 * S, sun[0] + 110 * S, sun[1] + 110 * S], fill=170)
    SC = Pose(cv, sun[0], sun[1] + 50 * S, 200 * S, 1, 190)
    SC.ellipse(0, 20, 16, 20, BLACK)
    SC.ellipse(0, 44, 10, 6, BLACK)
    for side in (-1, 1):
        for k in range(3):
            SC.stroke([(side * 12, 30 - k * 10), (side * 24, 34 - k * 12), (side * 28, 24 - k * 12)], BLACK, 2.2)
    # Three baboons with raised paws greet the sun from the left.
    for k in range(3):
        BP = Pose(cv, (90 + k * 120) * S, floor - 120 * S, 240 * S, 1, 160)
        BP.poly([(-10, 0), (16, 0), (18, 30), (10, 50), (-4, 46), (-12, 24)], (140, 150, 120))
        BP.ellipse(10, 54, 9, 8, (140, 150, 120))
        BP.ellipse(18, 52, 5, 4, (200, 130, 110))
        BP.limb([(10, 40), (22, 52), (26, 68)], [5, 4, 3], (140, 150, 120))
        BP.limb([(4, 40), (16, 54), (20, 70)], [5, 4, 3], (120, 130, 104))
        BP.poly([(-14, 0), (20, 0), (20, -8), (-14, -8)], WHITE)
    for k in range(12):
        text_column(cv, (520 + k * 50) * S, 170 * S, 420 * S, 34 * S, rnd, [BLUE, RED, GREEN, BLACK], h=60, rule=BLUE)
    finish("mural_sunboat", cv, ground, grain, relief=0.6, weather=0.45, seed=51)


if __name__ == "__main__":
    mural_judgement()
    mural_royal()
    mural_offering()
    mural_sky()
    mural_sunboat()
