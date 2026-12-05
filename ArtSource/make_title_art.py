"""Make the ankh drawn on each side of the game's title (version 2.15).

The ankh is the real hieroglyph S34 (U+132F9) from Noto Sans Egyptian Hieroglyphs
(SIL Open Font License, see Fonts/OFL.txt). It is drawn white on a clear background,
so the game can tint it: dark ink on the menu tablet, gold in the intro film.

Output: Assets/Resources/Title/ankh.png (128 x 192)
Run from anywhere:  python ArtSource/make_title_art.py
"""

import os
from PIL import Image, ImageChops, ImageDraw, ImageFont

HERE = os.path.dirname(os.path.abspath(__file__))
FONT = os.path.join(HERE, "Fonts", "NotoSansEgyptianHieroglyphs-Regular.ttf")
OUT = os.path.join(HERE, "..", "Assets", "Resources", "Title", "ankh.png")
ANKH = "\U000132F9"

# Draw large, then shrink, for smooth edges.
BIG = 4
W, H = 128, 192
font = ImageFont.truetype(FONT, 200 * BIG)
image = Image.new("L", (W * BIG, H * BIG), 0)
draw = ImageDraw.Draw(image)
left, top, right, bottom = draw.textbbox((0, 0), ANKH, font=font)
# Fit the sign in the image with a small margin, keeping its shape.
margin = 6 * BIG
fit = min((W * BIG - 2 * margin) / (right - left), (H * BIG - 2 * margin) / (bottom - top))
font = ImageFont.truetype(FONT, int(200 * BIG * fit))
left, top, right, bottom = draw.textbbox((0, 0), ANKH, font=font)
x = (W * BIG - (right - left)) / 2 - left
y = (H * BIG - (bottom - top)) / 2 - top
draw.text((x, y), ANKH, font=font, fill=255)
# The font draws the ankh as an outline; fill the inside so it reads at small sizes,
# leaving the loop's hole clear.
solid = image.copy()
ImageDraw.floodfill(solid, (0, 0), 128)
# Keep the hole of the loop open: it is the clear area in the middle of the top third.
hole = (W * BIG // 2, int(y + top + (bottom - top) * 0.22))
if image.getpixel(hole) == 0:
    ImageDraw.floodfill(solid, hole, 128)
inside = solid.point(lambda v: 0 if v == 128 else 255)
alpha = ImageChops.lighter(image, inside).resize((W, H), Image.LANCZOS)

result = Image.new("RGBA", (W, H), (255, 255, 255, 0))
result.putalpha(alpha)
os.makedirs(os.path.dirname(OUT), exist_ok=True)
result.save(OUT)
print("wrote", OUT)
