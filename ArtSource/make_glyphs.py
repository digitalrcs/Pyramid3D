"""Generate carved Egyptian hieroglyph wall textures for Pyramid 3D.

Signs are REAL hieroglyphs from the Unicode "Egyptian Hieroglyphs" block
(U+13000-U+1342F), rendered with the Noto Sans Egyptian Hieroglyphs font
(SIL Open Font License 1.1, see Fonts/OFL.txt). Each texture is built as a
sunken-relief height map (signs cut INTO the stone), from which we derive:

  *_diff.png  base colour  (scanned sandstone + recess shading/dust/paint)
  *_nor.png   normal map   (OpenGL / Unity convention: green = +Y up)
  *_mask.png  HDRP mask    (R metallic, G ambient occlusion, B detail 0,
                            A smoothness)

Outputs (Assets/Resources/Textures):
  glyphs_wall_*     2048x2048  plain carved panel, tiles horizontally
  glyphs_painted_*  2048x2048  same style with faded tomb pigments
  glyphs_column_*   1024x2048  two text columns for pillars, tiles vertically
  glyphs_frieze_*   2048x512   winged sun disc + cartouches, gold on lapis,
                               tiles horizontally

Run from anywhere:  python ArtSource/make_glyphs.py
The result is deterministic (fixed random seeds).

All blurs and filters use FFT / np.roll, which are periodic, and every stamp
wraps around the canvas edges, so wrapped layouts tile seamlessly.
"""

import os
import sys
import unicodedata

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
FONT_PATH = os.path.join(HERE, "Fonts", "NotoSansEgyptianHieroglyphs-Regular.ttf")
TEX_DIR = os.path.join(HERE, "..", "Assets", "Resources", "Textures")
RENDER_SIZE = 256  # font size used to rasterise signs before scaling down

# ---------------------------------------------------------------------------
# Signs (Gardiner numbers -> Unicode characters)
# ---------------------------------------------------------------------------


def sign(code):
    """Return the Unicode character for a Gardiner code such as 'S34' or 'Aa1'.

    Uses the official Unicode character names ("EGYPTIAN HIEROGLYPH S034"), so
    the mapping is exact rather than hand-typed code points.
    """
    letters = code[:2] if code[:2] == "Aa" else code[0]
    number = code[len(letters):]
    return unicodedata.lookup("EGYPTIAN HIEROGLYPH " + letters.upper() + number.zfill(3))


# Quadrat notation: signs in a row separated by spaces, rows separated by "/".
# A phrase is a list of quadrats; ("CART", [quadrats]) is a royal cartouche.
NSW_BITY = ["M23 L2/X1 X1"]                       # King of Upper & Lower Egypt (sedge + bee)
NB_TAWY = ["V30/N16 N16"]                         # Lord of the Two Lands
SA_RA = ["G39 N5"]                                # Son of Re
NB_KHAU = ["V30/N28"]                             # Lord of appearances (N28 rising sun)
DI_ANKH = ["X8", "S34 R11 S40", "W19 N5", "I10 X1/N17"]   # given life, stability, dominion like Re forever
HTP_DI_NSW = ["M23 X1/N35", "R4 X8"]              # an offering which the king gives
OSIRIS = ["Q1 D4/A40", "V30/R11 R11", "R8 O29/V30 N1"]    # Osiris, lord of Djedu, great god lord of the sky
ANUBIS = ["M17 N35/Q3 G43", "E15"]                # Anubis (with recumbent jackal)
HORUS = ["G5", "R8 O29/V30 N1"]                   # Horus, great god, lord of the sky
OFFERINGS = ["X1 N5/N35", "F34 V28", "D46 D21/G1", "N35 N35 N35"]
EYE = ["D10", "N14 N14 N14"]
MISC = ["G17 M17/D36", "G14 X1/O1", "I9 D21/Z1", "F35 R8", "M4 X1/Z1", "U36 R8"]

# Royal names (prenomen / nomen) used in cartouches.
CART_RAMESSES_PRE = ("CART", ["N5", "F12 C10", "U21/N35 N5"])   # User-maat-re setep-en-re
CART_RAMESSES_NOM = ("CART", ["M17 Y5/N35", "N5 F31", "S29 S29", "U7"])  # Ramesses meri-amun
CART_KHUFU = ("CART", ["Aa1 I9", "G43 I9"])                       # Khufu
CART_TUT = ("CART", ["M17 Y5/N35", "X1 G43 X1", "S34"])          # Tut-ankh-amun

# Colours for the painted variant (faded, earthy tomb pigments, sRGB).
EGYPTIAN_BLUE = (62, 104, 150)
RED_OCHRE = (150, 58, 36)
MALACHITE = (66, 122, 92)
YELLOW_OCHRE = (196, 150, 64)
CARBON_BLACK = (34, 30, 28)

# Pigment per sign family, loosely following Theban tomb conventions
# (water/sky blue, sun and flesh red, plants green, snakes/bees yellow).
SIGN_COLOURS = {
    "N35": EGYPTIAN_BLUE, "N1": EGYPTIAN_BLUE, "N37": EGYPTIAN_BLUE, "N14": YELLOW_OCHRE,
    "N5": RED_OCHRE, "N28": RED_OCHRE, "X1": RED_OCHRE, "D21": RED_OCHRE, "F34": RED_OCHRE,
    "M17": MALACHITE, "M23": MALACHITE, "M4": MALACHITE, "V28": MALACHITE, "R4": MALACHITE,
    "I9": YELLOW_OCHRE, "I10": MALACHITE, "I12": MALACHITE, "L2": YELLOW_OCHRE,
    "D10": CARBON_BLACK, "D4": CARBON_BLACK, "G17": CARBON_BLACK, "E15": CARBON_BLACK,
    "A40": YELLOW_OCHRE, "C10": YELLOW_OCHRE, "C2": RED_OCHRE, "G5": EGYPTIAN_BLUE,
    "S34": EGYPTIAN_BLUE, "R11": EGYPTIAN_BLUE, "S40": MALACHITE,
}
DEFAULT_COLOUR = EGYPTIAN_BLUE

# ---------------------------------------------------------------------------
# Rasterising signs and quadrats
# ---------------------------------------------------------------------------

_font = None
_glyph_cache = {}


def font():
    global _font
    if _font is None:
        _font = ImageFont.truetype(FONT_PATH, RENDER_SIZE)
    return _font


def fill_outline(ink):
    """Turn an outline-drawn sign into a solid silhouette.

    Noto's hieroglyphs are line drawings (outlines plus interior detail).
    Sunken relief cuts the whole body of the sign, so we label the enclosed
    background regions and use even-odd nesting: regions one ink line away
    from the outside are the sign's body (filled), regions inside those are
    real openings (e.g. the loop of the ankh) and stay as stone, and so on.
    Returns a bool silhouette.
    """
    # .copy(): an image made by fromarray is read-only and floodfill would
    # silently write to a private copy
    lab = Image.fromarray(np.where(ink, 255, 0).astype(np.uint8), "L").copy()
    n = 0
    labels = np.asarray(lab)
    while True:  # label background regions with floodfill
        free = np.argwhere(labels == 0)
        if len(free) == 0 or n >= 250:
            break
        n += 1
        y, x = free[0]
        ImageDraw.floodfill(lab, (int(x), int(y)), n)
        labels = np.asarray(lab)
    # adjacency across one ink line: dilate each region by ~a stroke width
    reach = max(3, RENDER_SIZE // 28) | 1
    depth = {int(labels[0, 0]): 0}
    frontier = [int(labels[0, 0])]
    while frontier:
        nxt = []
        for k in frontier:
            grown = np.asarray(Image.fromarray(((labels == k) * 255).astype(np.uint8))
                               .filter(ImageFilter.MaxFilter(reach))) > 0
            for j in np.unique(labels[grown]):
                j = int(j)
                if j not in (255, k) and j not in depth:
                    depth[j] = depth[k] + 1
                    nxt.append(j)
        frontier = nxt
    solid = ink.copy()
    for k, d in depth.items():
        if d % 2 == 1:
            solid |= labels == k
    return solid


def glyph_image(code):
    """Render one sign at RENDER_SIZE; return an 'RGB' image cropped to its
    ink with R = solid silhouette (the cut) and G = the font's line work
    (used as deeper incised detail inside the cut)."""
    if code not in _glyph_cache:
        ch = sign(code)
        f = font()
        l, t, r, b = f.getbbox(ch)
        img = Image.new("L", (r - l + 16, b - t + 16), 0)
        ImageDraw.Draw(img).text((8 - l, 8 - t), ch, font=f, fill=255)
        a = np.asarray(img)
        solid = fill_outline(a > 110)
        # keep the antialiased outer edge, fill everything inside the outline
        sil = np.where(solid, 255, a).astype(np.uint8)
        rgb = Image.merge("RGB", (Image.fromarray(sil), img, Image.new("L", img.size, 0)))
        bbox = img.getbbox()
        _glyph_cache[code] = rgb.crop(bbox) if bbox else rgb
    return _glyph_cache[code]


def quadrat_image(quadrat):
    """Compose a quadrat ('M23 L2/X1 X1') into one 'RGB' image at render scale.

    Signs keep their relative font proportions (flat signs stay flat); each
    row is centred horizontally and rows are stacked with a small gap.
    """
    gap = RENDER_SIZE // 14
    rows = []
    for row_text in quadrat.split("/"):
        imgs = [glyph_image(c) for c in row_text.split()]
        w = sum(i.width for i in imgs) + gap * (len(imgs) - 1)
        h = max(i.height for i in imgs)
        row = Image.new("RGB", (w, h), 0)
        x = 0
        for i in imgs:
            row.paste(i, (x, h - i.height))  # signs sit on a common baseline
            x += i.width + gap
        rows.append(row)
    w = max(r.width for r in rows)
    h = sum(r.height for r in rows) + gap * (len(rows) - 1)
    out = Image.new("RGB", (w, h), 0)
    y = 0
    for r in rows:
        out.paste(r, ((w - r.width) // 2, y))
        y += r.height + gap
    return out


def fit(img, box_w, box_h, em_px, mirror=False):
    """Scale a render-scale image to fit (box_w, box_h) without exceeding one
    em of em_px pixels.  Returns float (h, w, 2): silhouette, line detail."""
    s = min(box_w / img.width, box_h / img.height, em_px / RENDER_SIZE)
    w, h = max(1, round(img.width * s)), max(1, round(img.height * s))
    out = img.resize((w, h), Image.LANCZOS)
    if mirror:
        out = out.transpose(Image.FLIP_LEFT_RIGHT)
    return np.asarray(out, np.float32)[..., :2] / 255.0


def quadrat_codes(quadrat):
    return quadrat.replace("/", " ").split()


# ---------------------------------------------------------------------------
# Canvas: carve mask + paint layer, stamped with wrap-around
# ---------------------------------------------------------------------------


class Canvas:
    def __init__(self, w, h):
        self.w, self.h = w, h
        self.cut = np.zeros((h, w), np.float32)         # 1 = carved recess
        self.detail = np.zeros((h, w), np.float32)      # incised line detail
        self.paint = np.zeros((h, w, 3), np.float32)    # pigment colour 0..1
        self.paint_a = np.zeros((h, w), np.float32)     # pigment coverage

    def stamp(self, mask, x, y, colour=DEFAULT_COLOUR):
        """Max-stamp a float mask with top-left at (x, y), wrapping edges.
        mask is (h, w) or (h, w, 2) = (silhouette, incised detail)."""
        detail = None
        if mask.ndim == 3:
            mask, detail = mask[..., 0], mask[..., 1]
        h, w = mask.shape
        rows = (np.arange(h) + int(round(y))) % self.h
        cols = (np.arange(w) + int(round(x))) % self.w
        ix = np.ix_(rows, cols)
        self.cut[ix] = np.maximum(self.cut[ix], mask)
        if detail is not None:
            self.detail[ix] = np.maximum(self.detail[ix], detail)
        c = np.asarray(colour, np.float32) / 255.0
        self.paint[ix] = self.paint[ix] * (1 - mask[..., None]) + c * mask[..., None]
        self.paint_a[ix] = np.maximum(self.paint_a[ix], mask)

    def stamp_centered(self, mask, cx, cy, colour=DEFAULT_COLOUR):
        self.stamp(mask, cx - mask.shape[1] / 2, cy - mask.shape[0] / 2, colour)

    def rect(self, x0, y0, x1, y1, colour=DEFAULT_COLOUR):
        """Carve an axis-aligned groove (register line, border); wraps."""
        m = np.ones((max(1, int(y1 - y0)), max(1, int(x1 - x0))), np.float32)
        self.stamp(m, x0, y0, colour)

    def hline(self, y, thick, colour=RED_OCHRE):
        """Full-width carved register line (seamless horizontally)."""
        self.rect(0, y - thick / 2, self.w, y + thick / 2, colour)

    def vline(self, x, thick, colour=RED_OCHRE, y0=0, y1=None):
        """Vertical carved line, full height (seamless vertically) by default."""
        self.rect(x - thick / 2, y0, x + thick / 2, self.h if y1 is None else y1, colour)

    def draw_pil(self, draw_fn, x, y, w, h, colour, ss=3):
        """Draw arbitrary shapes with PIL (supersampled) into a w*h patch."""
        img = Image.new("L", (w * ss, h * ss), 0)
        draw_fn(ImageDraw.Draw(img), ss)
        m = np.asarray(img.resize((w, h), Image.LANCZOS), np.float32) / 255.0
        self.stamp(m, x, y, colour)


def colour_for(quadrat, mono=None):
    if mono is not None:
        return mono
    for c in quadrat_codes(quadrat):
        if c in SIGN_COLOURS:
            return SIGN_COLOURS[c]
    return DEFAULT_COLOUR


def place_quadrat(cv, quadrat, cx, cy, box_w, box_h, em, mirror=False, mono=None):
    m = fit(quadrat_image(quadrat), box_w, box_h, em, mirror)
    cv.stamp_centered(m, cx, cy, colour_for(quadrat, mono))


def cartouche(cv, quadrats, cx, cy, vertical, cell, mirror=False, mono=None,
              ring_colour=YELLOW_OCHRE):
    """Royal cartouche: oval ring (a shen-rope loop) with a bar at its end,
    the king's name inside.  Returns the (w, h) of the cartouche."""
    n = len(quadrats)
    pad = cell * 0.16
    stroke = max(3, int(cell * 0.07))
    if vertical:
        w, h = int(cell * 0.78 + 2 * pad), int(cell * n * 0.82 + 2 * pad)
    else:
        w, h = int(cell * n * 0.82 + 2 * pad), int(cell * 0.78 + 2 * pad)
    bar = stroke * 3
    tw, th = (w, h + bar) if vertical else (w + bar, h)
    x0, y0 = cx - tw / 2, cy - th / 2

    def ring(d, ss):
        r = min(w, h) * ss / 2
        d.rounded_rectangle([stroke * ss / 2, stroke * ss / 2, w * ss - stroke * ss / 2,
                             h * ss - stroke * ss / 2], radius=r, outline=255,
                            width=stroke * ss)
        if vertical:   # bar across the foot of a vertical cartouche
            d.rectangle([0, h * ss + stroke * ss * 0.6, w * ss, (h + bar) * ss], fill=255)
        elif mirror:   # bar at the start when the text faces the other way
            pass
        else:
            d.rectangle([w * ss + stroke * ss * 0.6, 0, (w + bar) * ss, h * ss], fill=255)

    if not vertical and mirror:
        # mirrored horizontal cartouche: bar on the left
        def ring_m(d, ss):
            r = min(w, h) * ss / 2
            d.rounded_rectangle([bar * ss + stroke * ss / 2, stroke * ss / 2,
                                 (w + bar) * ss - stroke * ss / 2, h * ss - stroke * ss / 2],
                                radius=r, outline=255, width=stroke * ss)
            d.rectangle([0, 0, bar * ss - stroke * ss * 0.6, h * ss], fill=255)
        cv.draw_pil(ring_m, int(x0), int(y0), tw, th, ring_colour)
        ix0 = x0 + bar
    else:
        cv.draw_pil(ring, int(x0), int(y0), tw, th, ring_colour)
        ix0 = x0
    iy0 = y0
    inner = cell * 0.66
    step = (h - 2 * pad) / n if vertical else (w - 2 * pad) / n
    order = list(reversed(quadrats)) if (mirror and not vertical) else quadrats
    for i, q in enumerate(order):
        if vertical:
            qx, qy = ix0 + w / 2, iy0 + pad + step * (i + 0.5)
            place_quadrat(cv, q, qx, qy, inner, step * 0.92, inner, mirror, mono)
        else:
            qx, qy = ix0 + pad + step * (i + 0.5), iy0 + h / 2
            place_quadrat(cv, q, qx, qy, step * 0.92, inner, inner, mirror, mono)
    return tw, th


def text_column(cv, phrases, cx, y0, y1, cell, wrap=False, mono=None, mirror=False):
    """Fill a vertical column with phrases (top-to-bottom), cartouches included.

    With wrap=True the column runs over the canvas edge (y1 may exceed the
    height) and the quadrat pitch is stretched so that the sequence fills the
    span exactly, which makes vertical tiling seamless.
    """
    items = []
    for ph in phrases:
        for q in ph if isinstance(ph, list) else [ph]:
            items.append(q)
    # measure
    sizes = []
    for it in items:
        if isinstance(it, tuple):
            n = len(it[1])
            sizes.append(cell * n * 0.82 + cell * 0.44 + cell * 0.21 + cell * 0.15)
        else:
            sizes.append(cell * 1.0)
    if not wrap:
        # drop whatever does not fit in the column
        while len(sizes) > 1 and sum(sizes) > (y1 - y0):
            items.pop()
            sizes.pop()
    total = sum(sizes)
    scale = (y1 - y0) / total if wrap else 1.0
    if scale < 1:
        # wrapped column too long: shrink the signs to fit the span exactly
        cell *= scale
    y = y0 + ((y1 - y0) - total * scale) / 2
    for it, s in zip(items, sizes):
        s *= scale
        if isinstance(it, tuple):
            cartouche(cv, it[1], cx, y + s / 2, True, cell, mirror, mono)
        else:
            place_quadrat(cv, it, cx, y + s / 2, cell, s * 0.9, cell, mirror, mono)
        y += s


def text_row(cv, phrases, x0, x1, cy, cell, mono=None, mirror=False):
    """Fill a horizontal register (left-to-right) with phrases and cartouches."""
    items = []
    for ph in phrases:
        for q in ph if isinstance(ph, list) else [ph]:
            items.append(q)
    sizes = []
    for it in items:
        if isinstance(it, tuple):
            sizes.append(cell * len(it[1]) * 0.82 + cell * 0.65 + cell * 0.25)
        else:
            sizes.append(cell * 0.95)
    scale = (x1 - x0) / sum(sizes)
    if scale < 1:
        # too long: shrink the signs, then the register fills the span exactly
        cell *= scale
        sizes = [z * scale for z in sizes]
        scale = 1.0
    x = x0
    order = list(zip(items, sizes))
    if mirror:
        order.reverse()
    for it, s in order:
        s *= scale
        if isinstance(it, tuple):
            cartouche(cv, it[1], x + s / 2, cy, False, cell, mirror, mono)
        else:
            place_quadrat(cv, it, x + s / 2, cy, s * 0.9, cell, cell, mirror, mono)
        x += s


# ---------------------------------------------------------------------------
# Winged sun disc (drawn, there is no single hieroglyph for it)
# ---------------------------------------------------------------------------


def winged_sun_disc(cv, cx, cy, span, colour=YELLOW_OCHRE):
    """Behdety winged sun disc: central disc, two pendant uraei and two
    outstretched wings made of three tiers of feathers.  span = full width."""
    w, h = int(span), int(span * 0.32)
    disc_r = h * 0.30
    half = span / 2

    def draw(d, ss):
        ox, oy = w * ss / 2, h * ss * 0.42  # disc centre in patch coords
        for side in (-1, 1):
            x_in = ox + side * disc_r * ss * 0.9
            x_out = ox + side * (half - 4 - h * 0.12) * ss
            n = 26
            for tier, (f0, f1, cnt) in enumerate(((0.00, 0.28, 34), (0.30, 0.55, 26), (0.57, 1.0, n))):
                for i in range(cnt):
                    t0, t1 = i / cnt, (i + 0.82) / cnt
                    pts = []
                    for t, f in ((t0, f0), (t1, f0), (t1, f1), (t0, f1)):
                        x = x_in + (x_out - x_in) * t
                        top = oy - h * ss * 0.24 + h * ss * 0.08 * t ** 1.6
                        hh = h * ss * 0.66 * (1 - 0.70 * t ** 1.3)  # wing tapers
                        y = top + hh * f
                        if tier == 2:
                            # long primaries slant outward toward the wing tip
                            x += side * (f - f0) * h * ss * 0.22
                        pts.append((x, y))
                    if tier == 0:
                        # small rounded coverts
                        xs = [p[0] for p in pts]
                        ys = [p[1] for p in pts]
                        d.ellipse([min(xs), min(ys), max(xs), max(ys)], fill=255)
                    else:
                        d.polygon(pts, fill=255)
        # disc
        r = disc_r * ss
        d.ellipse([ox - r, oy - r, ox + r, oy + r], fill=255)
        # a carved inner ring leaves a rim of stone inside the disc
        r2 = r * 0.78
        d.ellipse([ox - r2, oy - r2, ox + r2, oy + r2], outline=0, width=int(ss * 3))

    cv.draw_pil(draw, int(cx - w / 2), int(cy - h * 0.42), w, h, colour)
    # pendant uraei (erect cobra I12) either side of the disc, facing out
    cobra = glyph_image("I12")
    for side in (-1, 1):
        m = fit(cobra, h * 0.45, h * 0.55, h * 0.55, mirror=(side == 1))
        cv.stamp_centered(m, cx + side * (disc_r + m.shape[1] * 0.45), cy + disc_r * 1.05, colour)


# ---------------------------------------------------------------------------
# Image filters (all periodic)
# ---------------------------------------------------------------------------


def blur(a, sigma):
    """Periodic Gaussian blur via FFT."""
    if sigma <= 0:
        return a
    h, w = a.shape
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.rfftfreq(w)[None, :]
    g = np.exp(-2 * (np.pi * sigma) ** 2 * (fx ** 2 + fy ** 2))
    return np.fft.irfft2(np.fft.rfft2(a) * g, s=a.shape).astype(np.float32)


def fbm(shape, seed, beta=1.8, lo=0.0):
    """Periodic fractal noise in 0..1 (power-law filtered white noise)."""
    rng = np.random.default_rng(seed)
    h, w = shape
    fy = np.fft.fftfreq(h)[:, None]
    fx = np.fft.rfftfreq(w)[None, :]
    f = np.sqrt(fx ** 2 + fy ** 2)
    f[0, 0] = 1.0
    amp = f ** (-beta / 1.0)
    amp[f < lo] = 0
    amp[0, 0] = 0
    n = np.fft.irfft2(np.fft.rfft2(rng.standard_normal(shape)) * amp, s=shape)
    n = (n - n.mean()) / (n.std() + 1e-8)
    return np.clip(0.5 + n * 0.18, 0, 1).astype(np.float32)


def sobel(h):
    """Periodic Sobel gradients (d/dx along columns, d/dy along rows down)."""
    def sh(a, dy, dx):
        return np.roll(np.roll(a, dy, 0), dx, 1)
    gx = (sh(h, 1, -1) + 2 * sh(h, 0, -1) + sh(h, -1, -1)
          - sh(h, 1, 1) - 2 * sh(h, 0, 1) - sh(h, -1, 1)) / 8.0
    gy = (sh(h, -1, 1) + 2 * sh(h, -1, 0) + sh(h, -1, -1)
          - sh(h, 1, 1) - 2 * sh(h, 1, 0) - sh(h, 1, -1)) / 8.0
    return gx, gy


# ---------------------------------------------------------------------------
# Height -> maps
# ---------------------------------------------------------------------------


def carve_height(cut, detail):
    """Sunken relief: steep cut walls, slightly rounded ('modelled') floor.

    Returns height in 0 (cut floor) .. 1 (wall surface) plus the soft wall
    profile used for shading/occlusion.
    """
    wall = np.clip(blur(cut, 0.9), 0, 1)
    broad = np.clip(blur(cut, 5.0), 0, 1)
    depth = wall * (1.0 - 0.35 * broad ** 2)   # centre of broad signs is shallower
    depth = depth + 0.30 * blur(detail, 0.8) * wall  # incised inner detail
    return 1.0 - depth, wall


def height_normal(height, strength):
    """Normal (x, y, z) from height, OpenGL convention (+Y = up in texture)."""
    gx, gy = sobel(blur(height, 0.7))
    nx = -gx * strength
    ny = gy * strength  # rows go down, texture V goes up -> sign flip
    nz = np.ones_like(nx)
    n = np.stack([nx, ny, nz], -1)
    return n / np.linalg.norm(n, axis=-1, keepdims=True)


def combine_normals(base_rgb, detail):
    """UDN blend of a tangent-space base normal map with detail normals."""
    b = base_rgb.astype(np.float32) / 255.0 * 2 - 1
    n = np.stack([b[..., 0] + detail[..., 0], b[..., 1] + detail[..., 1],
                  b[..., 2] * detail[..., 2]], -1)
    n /= np.linalg.norm(n, axis=-1, keepdims=True)
    return np.clip((n * 0.5 + 0.5) * 255 + 0.5, 0, 255).astype(np.uint8)


def load_base(w, h, x_off=0, y_off=0):
    """Crop the 2k sandstone set (wraps, the source tiles both ways)."""
    def get(name):
        a = np.asarray(Image.open(os.path.join(TEX_DIR, name)))
        a = np.roll(np.roll(a, -y_off, 0), -x_off, 1)
        return a[:h, :w]
    return get(BASE + "_diff.jpg"), get(BASE + "_nor.jpg"), get(BASE + "_mask.png")


def lerp(a, b, t):
    return a + (b - a) * t


def build_maps(cv, seed, style, x_off=0, y_off=0, strength=8.0):
    """Turn a stamped canvas into (diff, nor, mask) uint8 arrays.

    style: 'plain'   carved stone with dust in the recesses
           'painted' faded pigment in the cuts, worn and chipped
           'gold'    gold leaf in the cuts on a dark lapis/black painted ground
    """
    H, W = cv.h, cv.w
    base_d, base_n, base_m = load_base(W, H, x_off, y_off)
    height, wall = carve_height(cv.cut, cv.detail)
    # recess occlusion: strong in narrow strokes and near the cut walls,
    # mild on the open floor of large figures
    broad = np.clip(blur(cv.cut, 7.0), 0, 1)
    occl = np.clip(blur(cv.cut, 2.0) * 1.15, 0, 1) * (1 - 0.6 * broad ** 2)
    detail = np.clip(blur(cv.detail, 0.6), 0, 1) * wall       # incised inner lines
    inner_edge = np.clip(wall - blur(wall, 3.0), 0, 1)       # just inside the cut
    # dust settles on the lower floor of each cut: inside here, stone just below
    below = np.roll(wall, -4, axis=0)
    ledge = np.clip(wall * (1 - below) * 2.0, 0, 1)

    diff = base_d.astype(np.float32) / 255.0
    n1 = fbm((H, W), seed + 1, 1.6)
    n2 = fbm((H, W), seed + 2, 1.0)                           # fine grain
    sand = np.array([0.80, 0.68, 0.50], np.float32)

    # recess shading (cuts read darker and a little warmer)
    diff = diff * (1 - 0.12 * wall[..., None]) * (1 - 0.22 * occl[..., None])
    diff = diff * (1 - 0.22 * detail[..., None])
    dust = np.clip(wall * (n1 - 0.35) * 1.4 + ledge * 0.55, 0, 0.6)
    diff = lerp(diff, sand, dust[..., None] * 0.5)

    metal = np.zeros((H, W), np.float32)
    smooth_add = np.zeros((H, W), np.float32)

    if style == "painted":
        wear = np.clip((n1 - 0.18) * 3.0, 0, 1) * np.clip((n2 - 0.22) * 4.0, 0, 1)
        chips = (fbm((H, W), seed + 3, 0.6) > 0.70).astype(np.float32)
        cov = cv.paint_a * wall * wear * (1 - chips) * 0.85
        pig = cv.paint
        pig = lerp(pig, pig.mean(-1, keepdims=True), 0.15)    # faded
        pig = pig * (0.90 + 0.25 * n2[..., None])              # uneven application
        shade = 1 - 0.20 * occl[..., None]
        diff = lerp(diff, pig * shade, cov[..., None])
        # painted inner detail lines (red-brown outline work), also worn
        line = np.array(RED_OCHRE, np.float32) / 255 * 0.6
        diff = lerp(diff, line, (detail * cv.paint_a * wear * 0.6)[..., None])
        smooth_add += cov * 0.08
    elif style == "gold":
        # dark ground paint on the flat surface, flaking to show stone
        n3 = fbm((H, W), seed + 7, 1.2)                       # mid-scale flaking
        ground_keep = np.clip((n3 - 0.22) * 4.0, 0, 1) * np.clip((n2 - 0.15) * 5, 0, 1)
        ground_keep *= (fbm((H, W), seed + 4, 0.7) < 0.80)
        lapis = np.array([0.08, 0.11, 0.24], np.float32)
        black = np.array([0.05, 0.045, 0.045], np.float32)
        gnd = lerp(lapis, black, np.clip((fbm((H, W), seed + 5, 2.2) - 0.35) * 2.5, 0, 1)[..., None])
        gnd = gnd * (0.85 + 0.3 * n2[..., None])
        flat = (1 - wall) * ground_keep * 0.92
        diff = lerp(diff, gnd, flat[..., None])
        # gold leaf in the cuts, worn through in places to red bole/stone
        gold_keep = np.clip((n1 - 0.18) * 4.0, 0, 1) * (fbm((H, W), seed + 6, 0.5) < 0.80)
        gold = np.array([0.83, 0.64, 0.26], np.float32) * (0.80 + 0.4 * n2[..., None])
        bole = np.array([0.55, 0.28, 0.16], np.float32)
        gcov = wall * gold_keep
        diff = lerp(diff, bole, (wall * (1 - gold_keep) * 0.45)[..., None])
        diff = lerp(diff, gold * (1 - 0.2 * occl[..., None]) * (1 - 0.3 * detail[..., None]),
                    gcov[..., None])
        metal = gcov * 0.55
        smooth_add += gcov * 0.25 + flat * 0.10

    diff_u8 = np.clip(diff * 255 + 0.5, 0, 255).astype(np.uint8)

    nor = combine_normals(base_n[..., :3], height_normal(height, strength))

    m = base_m.astype(np.float32) / 255.0
    ao = m[..., 1] * (1 - 0.55 * occl) * (1 - 0.25 * inner_edge) * (1 - 0.3 * detail)
    sm = np.clip(m[..., 3] * (1 - 0.25 * dust) + smooth_add, 0, 1)
    mask = np.stack([metal, ao, np.zeros_like(ao), sm], -1)
    mask_u8 = np.clip(mask * 255 + 0.5, 0, 255).astype(np.uint8)
    return diff_u8, nor, mask_u8


def save_set(name, maps):
    diff, nor, mask = maps
    paths = []
    for suffix, arr, mode in (("diff", diff, "RGB"), ("nor", nor, "RGB"), ("mask", mask, "RGBA")):
        p = os.path.join(TEX_DIR, f"{name}_{suffix}.png")
        Image.fromarray(arr, mode).save(p, optimize=True)
        paths.append(p)
        print(f"wrote {os.path.relpath(p, HERE)}  {os.path.getsize(p) // 1024} KB")
    return paths


# ---------------------------------------------------------------------------
# Layouts
# ---------------------------------------------------------------------------


def layout_wall(seed, mono=None):
    """2048x2048 panel: border, a horizontal register, vertical text columns,
    a large scene (seated god, Horus falcon, Anubis) and a lower register with
    cartouches.  Everything spans the full width so it tiles horizontally."""
    W = H = 2048
    cv = Canvas(W, H)
    rng = np.random.default_rng(seed)
    lc = None if mono is None else mono

    # top border: double carved line + kheker-like row of reeds
    cv.hline(28, 10, RED_OCHRE)
    cv.hline(52, 5, EGYPTIAN_BLUE)
    for i in range(32):  # 2048 / 64 -> seamless
        place_quadrat(cv, "M17", i * 64 + 32, 100, 40, 70, 80, mono=lc or MALACHITE)
    cv.hline(150, 6, RED_OCHRE)

    # upper horizontal register of text
    upper = [NSW_BITY, NB_TAWY, CART_RAMESSES_PRE, SA_RA, CART_RAMESSES_NOM, DI_ANKH,
             NSW_BITY, CART_TUT, EYE, DI_ANKH]
    text_row(cv, upper, 0, W, 250, 150, mono=mono)
    cv.hline(350, 6, RED_OCHRE)

    # middle: 10 text columns of 128 px, then a 768 px scene (= 2048)
    col_w = 128
    pool = [HTP_DI_NSW, OSIRIS, ANUBIS, DI_ANKH, OFFERINGS, MISC, HORUS, NB_KHAU,
            [CART_KHUFU], [CART_TUT], [CART_RAMESSES_PRE], EYE, NSW_BITY, SA_RA]
    y0, y1 = 360, 1500
    for c in range(10):
        x = c * col_w
        cv.vline(x, 5, EGYPTIAN_BLUE if c % 2 else RED_OCHRE, 350, 1500)
        picks = [pool[i] for i in rng.permutation(len(pool))[:5]]
        text_column(cv, picks, x + col_w / 2, y0 + 15, y1 - 15, 104, mono=mono)
    cv.vline(10 * col_w, 5, RED_OCHRE, 350, 1500)

    # scene: Horus falcon above a seated god on his throne facing the columns
    sx = 10 * col_w
    place_quadrat(cv, "G5", sx + 250, 530, 260, 260, 300, mono=mono or EGYPTIAN_BLUE)
    place_quadrat(cv, "A40", sx + 330, 1040, 520, 640, 680, mono=mono or YELLOW_OCHRE)
    # labels in front of the god: "Osiris, great god" and di ankh
    text_column(cv, [OSIRIS[:1], ["R8 O29"], ["V30/N1"]], sx + 650, 400, 960, 150, mono=mono)
    place_quadrat(cv, "S34", sx + 625, 1120, 120, 220, 260, mono=mono or EGYPTIAN_BLUE)
    place_quadrat(cv, "S40", sx + 725, 1150, 90, 300, 320, mono=mono or MALACHITE)
    # ground line under the scene
    cv.rect(sx, 1380, W, 1392, RED_OCHRE)
    cv.hline(1500, 6, RED_OCHRE)

    # lower register: Anubis jackals guarding cartouches
    lower = [ANUBIS, CART_KHUFU, HTP_DI_NSW, CART_RAMESSES_NOM, OSIRIS, ANUBIS[1:],
             CART_TUT, DI_ANKH]
    text_row(cv, lower, 0, W, 1625, 170, mono=mono)
    cv.hline(1750, 6, RED_OCHRE)

    # dado: carved vertical panels like the base of a tomb wall
    cv.hline(1800, 10, RED_OCHRE)
    for i in range(16):
        cv.rect(i * 128 + 60, 1840, i * 128 + 68, 1990, EGYPTIAN_BLUE)
    cv.hline(2010, 10, RED_OCHRE)
    return cv


def layout_column(seed):
    """1024x2048 pillar face: two vertical text columns between carved border
    lines; the text wraps over the top/bottom edge so it tiles vertically."""
    W, H = 1024, 2048
    cv = Canvas(W, H)
    for x, t in ((40, 14), (66, 6), (512, 10), (958, 6), (984, 14)):
        cv.vline(x, t)
    left = [NSW_BITY, [CART_RAMESSES_PRE], SA_RA, DI_ANKH[:2]]
    right = [HTP_DI_NSW, OSIRIS[:1], [CART_TUT], EYE[:1]]
    text_column(cv, left, 289, 0, H, 300, wrap=True)
    text_column(cv, right, 735, 150, H + 150, 300, wrap=True)
    return cv


def layout_frieze(seed):
    """2048x512 lintel band: winged sun disc in the centre, cartouches facing
    it on both sides, ankh-djed-was group across the seam (tiles in X)."""
    W, H = 2048, 512
    cv = Canvas(W, H)
    gold = YELLOW_OCHRE
    for y, t in ((22, 12), (46, 5), (466, 5), (490, 12)):
        cv.hline(y, t, gold)
    winged_sun_disc(cv, W / 2, 250, 740, gold)
    # cartouches either side face the disc (left one mirrored)
    cartouche(cv, CART_RAMESSES_PRE[1], 388, 256, False, 140, mirror=True)
    cartouche(cv, CART_TUT[1], W - 388, 256, False, 140, mirror=False)
    # seam group: ankh between djed and was, centred on x = 0 (wraps)
    for q, dx in (("R11", -95), ("S34", 0), ("S40", 95)):
        place_quadrat(cv, q, dx % W, 256, 90, 330, 340, mirror=dx > 0)
    return cv


# The stone the carvings are cut into: "wall" (first set) or "wall2" (second
# set, for even levels). Run "python ArtSource/make_glyphs.py 2" for the second set.
BASE = "wall"
SUFFIX = ""


def main():
    global BASE, SUFFIX
    if len(sys.argv) > 1 and sys.argv[1] == "2":
        BASE, SUFFIX = "wall2", "2"
    os.makedirs(TEX_DIR, exist_ok=True)
    print("font:", FONT_PATH, "stone:", BASE)
    save_set("glyphs_wall" + SUFFIX, build_maps(layout_wall(11, mono=DEFAULT_COLOUR), 11, "plain"))
    save_set("glyphs_painted" + SUFFIX, build_maps(layout_wall(23), 23, "painted", x_off=700))
    save_set("glyphs_column" + SUFFIX, build_maps(layout_column(5), 5, "plain", x_off=300))
    save_set("glyphs_frieze" + SUFFIX, build_maps(layout_frieze(7), 7, "gold", y_off=820))


if __name__ == "__main__":
    main()
