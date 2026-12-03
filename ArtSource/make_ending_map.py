"""make_ending_map.py
Version 2.13: draws the old explorer's chart for the ending film (IntroFilm.cs, the flight
home): the Atlantic between Egypt and Oklahoma, in brown ink on stained parchment.

Everything is drawn here from hand-written rough coastlines (longitude, latitude), so there
is nothing downloaded and nothing to license. The lettering uses DejaVu Serif, which comes
with matplotlib (free licence: Bitstream Vera with public domain additions); only the drawn
letters end up in the picture.

The chart covers longitude -115..45 and latitude 5..65. IntroFilm.MapPoint uses the same
numbers to fly the little aeroplane across it.

Run:  python ArtSource/make_ending_map.py
Writes Assets/Resources/Textures/ending_map.png (2048 x 1024).
"""

import math
import os
import random

import matplotlib
import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

W, H = 2048, 1024
LON0, LON1, LAT0, LAT1 = -115.0, 45.0, 5.0, 65.0
HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "Assets", "Resources", "Textures", "ending_map.png")
FONTS = os.path.join(os.path.dirname(matplotlib.__file__), "mpl-data", "fonts", "ttf")

INK = (74, 46, 22)
LAND = (196, 164, 112)
SEA = (226, 206, 160)

random.seed(1936)
np.random.seed(1936)


def xy(lon, lat):
    return ((lon - LON0) / (LON1 - LON0) * W, (LAT1 - lat) / (LAT1 - LAT0) * H)


# ----- Rough coastlines (longitude, latitude) -----

NORTH_AMERICA = [(-115, 65), (-95, 65), (-94, 59), (-92, 57), (-87, 55.5), (-82, 55), (-80, 51.5), (-79, 54), (-77, 58),
                 (-78, 62), (-73, 62), (-70, 60), (-64, 60), (-62, 57), (-60, 55), (-56, 52), (-59, 48), (-64, 49), (-66, 45),
                 (-70, 43.5), (-70, 41.7), (-74, 40.5), (-76, 38), (-76, 35), (-78, 34), (-81, 31.5), (-81, 28), (-80, 25.5),
                 (-81.5, 25), (-82.7, 27.5), (-84, 30), (-87, 30.4), (-89.5, 30), (-90, 29), (-94, 29.5), (-97, 27.5), (-97.5, 25),
                 (-97.7, 22), (-96, 19), (-94, 18.2), (-91, 18.6), (-90.5, 21), (-87, 21.5), (-87.5, 18.5), (-88.5, 16), (-84, 15.8),
                 (-83.2, 15), (-83.5, 11), (-82, 9), (-79, 9.5), (-77.3, 8.6), (-78, 7.5), (-80, 7.5), (-83, 8.5), (-86, 11),
                 (-88, 13.2), (-91.5, 14), (-94.5, 16), (-97, 15.8), (-101, 17.5), (-105, 19.8), (-105.5, 22.5), (-109, 25.5),
                 (-112, 29), (-115, 31.5)]
SOUTH_AMERICA = [(-77.3, 8.6), (-76, 9.5), (-75.5, 10.8), (-72, 12), (-70, 11.5), (-68, 10.5), (-64, 10.6), (-61.5, 10.5),
                 (-60, 8.5), (-57, 6), (-52, 5), (-77.5, 5), (-78, 6.8)]
CUBA = [(-85, 21.9), (-82, 23.1), (-80, 23.1), (-77, 21.8), (-74.2, 20.2), (-77.5, 19.9), (-81, 22.2), (-84.5, 21.5)]
HISPANIOLA = [(-74.4, 19.8), (-72, 19.9), (-69, 19.5), (-68.4, 18.6), (-71, 18), (-74.4, 18.3)]
GREENLAND = [(-55, 65), (-50, 62), (-44, 59.8), (-42, 61), (-40, 65)]
ICELAND = [(-24, 65), (-22, 64), (-18.5, 63.4), (-14, 64.4), (-13.5, 65)]
OLD_WORLD = [(45, 65), (14, 65), (11, 63), (5, 62), (5, 59.5), (6, 58), (8, 58), (10.5, 57.7), (8, 57), (8.2, 55), (8.6, 53.9),
             (7, 53.5), (4.5, 52.5), (3, 51.3), (1.6, 50.9), (1.5, 50), (-1.5, 49.7), (-2, 48.6), (-4.7, 48.5), (-2.5, 47.3),
             (-1.2, 46), (-1.5, 43.5), (-4, 43.5), (-8, 43.7), (-9.3, 43), (-8.9, 41), (-9.5, 38.8), (-8.8, 37), (-7.5, 37.2),
             (-6.2, 36.4), (-5.6, 36), (-5.9, 35.8), (-6.8, 34), (-9.6, 30.4), (-13, 27.7), (-16, 23.8), (-17, 21), (-16.5, 19),
             (-16.5, 16), (-17.5, 14.7), (-16.8, 12.5), (-15, 11), (-13.3, 9), (-11, 7), (-8, 4.5), (45, 4.5)]
BRITAIN = [(-5.7, 50), (1.4, 51.2), (1.7, 52.7), (0.2, 53.5), (-0.5, 54.5), (-1.6, 55.6), (-2, 57), (-1.8, 57.6), (-4, 57.6),
           (-3, 58.6), (-5, 58.6), (-6.2, 57.5), (-5.6, 56), (-4.9, 55), (-3, 54.9), (-3.2, 53.4), (-4.6, 53.3), (-4.2, 52.3),
           (-5.2, 51.7), (-3.4, 51.4), (-5.3, 50)]
IRELAND = [(-6, 52.2), (-6.2, 53.5), (-5.6, 54.5), (-6, 55.3), (-7.5, 55.3), (-8.5, 54.4), (-10, 54), (-9.6, 52.4), (-10.3, 51.8),
           (-8, 51.6)]
MEDITERRANEAN = [(-5.6, 36), (-4.5, 36.7), (-2, 36.8), (0, 38.8), (0.2, 39.9), (3, 41.9), (3.2, 43.2), (6, 43.1), (8, 43.9),
                 (9.8, 44.1), (10.5, 43), (12.3, 41.7), (14, 40.8), (15.7, 40), (16.2, 38.9), (15.7, 38), (16.6, 38.4),
                 (17.2, 39.3), (16.6, 40.2), (18.5, 40.2), (17, 41), (15.9, 41.9), (14, 42.6), (12.3, 44.2), (12.3, 45.4),
                 (13.7, 45.6), (14.5, 45.2), (15.2, 44.2), (17, 43), (19.5, 42), (19.4, 40.6), (20.3, 39.4), (21.1, 38.3),
                 (21.7, 36.8), (23.2, 36.4), (23.5, 38), (22.7, 38.9), (22.9, 40.4), (23.9, 40.3), (24.6, 40.9), (26, 40.8),
                 (26.2, 40.2), (26.2, 39.4), (27.2, 38.3), (27.3, 37), (28.3, 36.7), (30.5, 36.3), (32.5, 36.1), (34.6, 36.8),
                 (36, 36.6), (35.9, 35.2), (35, 33), (34.5, 31.6), (33, 31.1), (32.3, 31.3), (31, 31.6), (29.9, 31.3), (28, 30.9),
                 (25, 31.6), (23, 32.6), (20, 32), (20, 30.8), (19, 30.3), (15.5, 31.8), (11.2, 33.2), (10.3, 34.6), (11, 35.6),
                 (10, 37.2), (8, 36.9), (5, 36.8), (1, 36.5), (-2.2, 35.1), (-5.3, 35.9)]
BLACK_SEA = [(28, 41.3), (28, 43.4), (28.6, 44.3), (30, 45.8), (31.6, 46.6), (33.5, 46), (32.5, 45.4), (33.5, 44.5), (35, 45),
             (36.5, 45.2), (38.2, 47.1), (39.3, 47), (38, 45.5), (37.5, 44.7), (39.5, 43.5), (41.5, 41.5), (39, 41), (36, 41.7),
             (33, 42), (31, 41.2), (29, 41.2)]
RED_SEA = [(32.6, 30), (33.5, 27.9), (35.5, 26.5), (37.2, 24), (38.8, 21.5), (40.8, 18), (42.6, 15), (43.5, 12.7), (45, 13.1),
           (45, 11), (43.3, 11.5), (42.6, 12.5), (41.5, 13.8), (39.7, 15.5), (38.5, 18), (37.3, 21), (36.5, 23.5), (35.5, 24),
           (34, 26.6), (32.6, 29.3)]
BALTIC = [(10.6, 58.6), (11.5, 58.3), (12.5, 56.2), (12.6, 55.5), (10.9, 54.4), (11, 54), (14, 54), (18, 54.7), (21, 55),
          (21, 56.8), (23.5, 57.2), (24.3, 57.9), (23.4, 59.2), (28, 59.6), (30, 60), (28, 60.6), (23, 60.4), (21.5, 61),
          (21.2, 63), (25, 65), (21, 65), (18, 62.6), (17, 61), (18.8, 60), (18.5, 59), (16.5, 57.2), (16, 56.2), (14.2, 55.4),
          (12.8, 56.8), (11.8, 58.5)]
ISLANDS = [[(12.4, 38.1), (15.6, 38.3), (15.1, 36.7), (12.6, 37.6)],        # Sicily
           [(8.4, 41), (9.8, 41), (9.6, 39), (8.4, 38.9)],                  # Sardinia
           [(8.6, 42.9), (9.5, 43), (9.5, 41.4), (8.8, 41.6)],              # Corsica
           [(23.5, 35.6), (26.3, 35.3), (26, 35), (24, 35.1)],              # Crete
           [(32.3, 35), (34.6, 35.7), (33.9, 34.6), (32.4, 34.7)]]          # Cyprus
LAKES = [[(-92, 46.7), (-84.5, 46.5), (-84.8, 47.5), (-88, 48.8), (-90, 48)],
         [(-87.8, 42), (-86.5, 42.2), (-85.7, 45.5), (-87, 45.8), (-88, 44.5)],
         [(-84.5, 45.8), (-82.5, 43), (-81.7, 43.5), (-81.6, 45.3), (-80.6, 46), (-84, 46.2)],
         [(-83.3, 41.7), (-78.9, 42.8), (-79.5, 43), (-83, 42.2)],
         [(-79.8, 43.3), (-76.3, 43.5), (-76.4, 44.2), (-79, 43.7)]]
DOTS = [(-28, 38.6), (-25.5, 37.8), (-27.2, 38.7), (-15.5, 28), (-14, 28.4), (-17, 32.7), (-64.8, 32.3)]   # Azores, Canaries, Madeira, Bermuda
RIVERS = [[(31.2, 30), (31, 27), (32.9, 24), (32.5, 20), (32.5, 15.6), (33, 12), (33.5, 8)],                # Nile
          [(-91, 47), (-91, 43), (-90.2, 38.6), (-89.5, 35), (-91, 32), (-89.3, 29.2)],                    # Mississippi
          [(-105, 38.5), (-100, 37.8), (-97.3, 37.6), (-95.5, 35.8), (-93, 35.2), (-91, 34)]]              # Arkansas
LABELS = [("ATLANTIC  OCEAN", -42, 31, 46, "Italic"), ("AFRICA", 10, 18, 40, "Bold"), ("EUROPE", 16, 50.5, 34, "Bold"),
          ("EGYPT", 28.6, 26.3, 26, "Bold"), ("Mediterranean Sea", 18, 34.6, 20, "Italic"),
          ("AMERICA", -100, 46, 40, "Bold"), ("Gulf of Mexico", -90, 25.2, 20, "Italic"),
          ("Cairo", 32.2, 30.6, 20, "Italic"), ("Oklahoma", -97.5, 38.0, 24, "BoldItalic"),
          ("Azores", -27, 40.2, 16, "Italic"), ("Bermuda", -64.5, 33.8, 16, "Italic"), ("Gibraltar", -8.5, 37.3, 16, "Italic")]
CITIES = [(31.2, 30.05), (-97.5, 35.5)]


def poly(draw, points, fill, outline=INK, width=3):
    pts = [xy(*p) for p in points]
    draw.polygon(pts, fill=fill)
    draw.line(pts + [pts[0]], fill=outline, width=width, joint="curve")


def parchment():
    """Stained, uneven parchment with darker, scorched edges."""
    noise = np.zeros((H, W))
    for scale, weight in ((8, 1.0), (32, 0.5), (128, 0.25)):
        small = np.random.rand(H // scale + 2, W // scale + 2)
        big = np.array(Image.fromarray((small * 255).astype(np.uint8)).resize((W + scale * 2, H + scale * 2), Image.BICUBIC))[:H, :W] / 255.0
        noise += weight * big
    noise /= 1.75
    yy, xx = np.mgrid[0:H, 0:W]
    edge = np.minimum(np.minimum(xx, W - 1 - xx) / W, np.minimum(yy, H - 1 - yy) / H * 0.5)
    burn = np.clip(1 - edge / 0.06, 0, 1) ** 2
    shade = 0.86 + 0.18 * noise - 0.55 * burn
    base = np.array(SEA, dtype=float)
    image = np.clip(base[None, None, :] * shade[:, :, None], 0, 255).astype(np.uint8)
    return Image.fromarray(image, "RGB")


def main():
    image = parchment()
    land = Image.new("RGB", (W, H))
    land.paste(image)
    draw = ImageDraw.Draw(image)

    # Sea lines: faint parallel strokes following the coast are too fiddly by hand, so the
    # sea gets the cartographer's even hatching instead.
    for y in range(0, H, 14):
        draw.line([(0, y), (W, y)], fill=(204, 182, 136), width=1)

    for shape in [NORTH_AMERICA, SOUTH_AMERICA, OLD_WORLD, GREENLAND, ICELAND, BRITAIN, IRELAND, CUBA, HISPANIOLA]:
        poly(draw, shape, LAND)
    for water in [MEDITERRANEAN, BLACK_SEA, RED_SEA, BALTIC] + LAKES:
        poly(draw, water, SEA, width=2)
    for island in ISLANDS:
        poly(draw, island, LAND, width=2)
    for lon, lat in DOTS:
        x, y = xy(lon, lat)
        draw.ellipse((x - 5, y - 5, x + 5, y + 5), fill=LAND, outline=INK, width=2)
    for river in RIVERS:
        draw.line([xy(*p) for p in river], fill=(96, 70, 40), width=2, joint="curve")

    # Ink texture on the land: a little speckle, as if drawn with a dry pen.
    speck = Image.effect_noise((W, H), 40).convert("L")
    mask = Image.eval(speck, lambda v: 255 if v > 205 else 0)
    image.paste((150, 118, 74), mask=Image.composite(mask, Image.new("L", (W, H), 0), Image.new("L", (W, H), 255)).point(lambda v: v // 3))

    # Lines of latitude and longitude, every 10 degrees.
    for lon in range(-110, 46, 10):
        x, _ = xy(lon, 0)
        for y in range(0, H, 12):
            draw.line([(x, y), (x, y + 5)], fill=(140, 110, 70), width=1)
    for lat in range(10, 66, 10):
        _, y = xy(0, lat)
        for x in range(0, W, 12):
            draw.line([(x, y), (x + 5, y)], fill=(140, 110, 70), width=1)

    # Lettering.
    for text, lon, lat, size, style in LABELS:
        font = ImageFont.truetype(os.path.join(FONTS, "DejaVuSerif-%s.ttf" % style), size)
        x, y = xy(lon, lat)
        w = draw.textlength(text, font=font)
        draw.text((x - w / 2, y - size / 2), text, font=font, fill=INK)
    for lon, lat in CITIES:
        x, y = xy(lon, lat)
        draw.ellipse((x - 7, y - 7, x + 7, y + 7), outline=INK, width=3)
        draw.ellipse((x - 3, y - 3, x + 3, y + 3), fill=INK)

    # A compass rose in the southern Atlantic.
    cx, cy = xy(-48, 14)
    for k in range(16):
        a = k * math.pi / 8
        r = 80 if k % 4 == 0 else 52 if k % 2 == 0 else 34
        tip = (cx + r * math.sin(a), cy - r * math.cos(a))
        left = (cx + 10 * math.sin(a - math.pi / 2), cy - 10 * math.cos(a - math.pi / 2))
        right = (cx + 10 * math.sin(a + math.pi / 2), cy - 10 * math.cos(a + math.pi / 2))
        draw.polygon([tip, left, (cx, cy)], fill=INK)
        draw.polygon([tip, right, (cx, cy)], fill=(170, 132, 80), outline=INK)
    draw.ellipse((cx - 92, cy - 92, cx + 92, cy + 92), outline=INK, width=2)
    font = ImageFont.truetype(os.path.join(FONTS, "DejaVuSerif-Bold.ttf"), 26)
    draw.text((cx - 9, cy - 128), "N", font=font, fill=INK)

    # A double border with a degree scale.
    draw.rectangle((10, 10, W - 11, H - 11), outline=INK, width=4)
    draw.rectangle((24, 24, W - 25, H - 25), outline=INK, width=2)
    for i in range(0, W, 32):
        draw.rectangle((i, 12, i + 15, 22), fill=INK if (i // 32) % 2 == 0 else None)
        draw.rectangle((i, H - 23, i + 15, H - 13), fill=INK if (i // 32) % 2 == 0 else None)

    # A title cartouche in the lower right.
    font = ImageFont.truetype(os.path.join(FONTS, "DejaVuSerif-BoldItalic.ttf"), 30)
    small = ImageFont.truetype(os.path.join(FONTS, "DejaVuSerif-Italic.ttf"), 20)
    bx, by = W - 600, H - 170
    draw.rectangle((bx, by, bx + 550, by + 110), fill=(222, 198, 150), outline=INK, width=3)
    draw.rectangle((bx + 8, by + 8, bx + 542, by + 102), outline=INK, width=1)
    draw.text((bx + 30, by + 20), "Chart of the Atlantic Passage", font=font, fill=INK)
    draw.text((bx + 30, by + 64), "drawn for the expedition of O. Smith, 1936", font=small, fill=INK)

    # Age it: a slight blur, then darker stains here and there.
    image = image.filter(ImageFilter.GaussianBlur(0.7))
    stains = Image.new("L", (W, H), 0)
    sd = ImageDraw.Draw(stains)
    for _ in range(14):
        x, y, r = random.uniform(0, W), random.uniform(0, H), random.uniform(40, 160)
        sd.ellipse((x - r, y - r, x + r, y + r), outline=random.randint(30, 70), width=random.randint(3, 9))
    stains = stains.filter(ImageFilter.GaussianBlur(6))
    image = Image.composite(Image.new("RGB", (W, H), (120, 86, 46)), image, stains)

    os.makedirs(os.path.dirname(OUT), exist_ok=True)
    image.save(OUT)
    print("wrote", os.path.normpath(OUT))


if __name__ == "__main__":
    main()
