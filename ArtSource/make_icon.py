"""Legacy night-sky tile, for art comparisons only. Run with a build_icon.py render.
Use pack-icon.ps1 for the current player and setup icons.
"""
import math, os, random, sys
from PIL import Image, ImageDraw, ImageFilter, ImageChops

HERE = os.path.dirname(os.path.abspath(__file__))
BRANDING = os.path.join(HERE, "Branding")
SIZE = 1024


def rounded_mask(size, radius):
    mask = Image.new("L", (size, size), 0)
    ImageDraw.Draw(mask).rounded_rectangle((0, 0, size - 1, size - 1), radius, fill=255)
    return mask


def sky():
    # Deep lapis blue at the top, warmer near the horizon.
    image = Image.new("RGB", (SIZE, SIZE))
    pixels = image.load()
    for y in range(SIZE):
        t = y / SIZE
        top, low = (6, 14, 40), (34, 40, 92)
        row = tuple(int(top[i] + (low[i] - top[i]) * t ** 1.4) for i in range(3))
        for x in range(SIZE):
            pixels[x, y] = row
    draw = ImageDraw.Draw(image)
    random.seed(7)
    for _ in range(90):
        x, y = random.randrange(40, SIZE - 40), random.randrange(40, int(SIZE * 0.6))
        r = random.choice((1, 1, 2, 2, 3))
        shade = random.randrange(150, 255)
        draw.ellipse((x - r, y - r, x + r, y + r), fill=(shade, shade, min(255, shade + 30)))
    return image


def glow(base, centre, radius, colour, strength):
    layer = Image.new("RGB", base.size, (0, 0, 0))
    ImageDraw.Draw(layer).ellipse((centre[0] - radius, centre[1] - radius, centre[0] + radius, centre[1] + radius), fill=colour)
    layer = layer.filter(ImageFilter.GaussianBlur(radius * 0.45))
    layer = Image.eval(layer, lambda v: int(v * strength))
    return ImageChops.add(base, layer)


def beam(base, apex, colour):
    # A narrow shaft of light from the capstone to the top of the tile.
    layer = Image.new("RGB", base.size, (0, 0, 0))
    draw = ImageDraw.Draw(layer)
    draw.polygon([(apex[0] - 10, apex[1]), (apex[0] + 10, apex[1]), (apex[0] + 46, 0), (apex[0] - 46, 0)], fill=colour)
    layer = layer.filter(ImageFilter.GaussianBlur(18))
    core = Image.new("RGB", base.size, (0, 0, 0))
    ImageDraw.Draw(core).polygon([(apex[0] - 3, apex[1]), (apex[0] + 3, apex[1]), (apex[0] + 9, 0), (apex[0] - 9, 0)], fill=(255, 236, 190))
    core = core.filter(ImageFilter.GaussianBlur(3))
    return ImageChops.add(ImageChops.add(base, layer), core)


def main(render_path):
    render = Image.open(render_path).convert("RGBA")
    render = render.crop(render.getbbox())
    # Fit the pyramid into the tile: 78% wide, its base resting on the dunes.
    scale = SIZE * 0.78 / render.width
    render = render.resize((int(render.width * scale), int(render.height * scale)), Image.LANCZOS)
    left = (SIZE - render.width) // 2
    top = int(SIZE * 0.86) - render.height
    apex = (left + int(render.width * 0.495), top + 6)

    tile = sky()
    tile = beam(tile, apex, (150, 110, 40))
    tile = glow(tile, apex, 150, (255, 170, 60), 0.9)

    # Dunes in front of and behind the pyramid.
    back = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    ImageDraw.Draw(back).ellipse((-300, int(SIZE * 0.74), SIZE + 200, SIZE * 1.6), fill=(70, 48, 30, 255))
    tile.paste(back, (0, 0), back)
    tile.paste(render, (left, top), render)
    front = Image.new("RGBA", (SIZE, SIZE), (0, 0, 0, 0))
    ImageDraw.Draw(front).ellipse((-200, int(SIZE * 0.83), SIZE + 400, SIZE * 1.7), fill=(150, 98, 46, 255))
    ImageDraw.Draw(front).ellipse((-500, int(SIZE * 0.88), SIZE - 100, SIZE * 1.8), fill=(196, 134, 64, 255))
    tile.paste(front, (0, 0), front)

    # Gold frame and rounded corners.
    radius = 190
    frame = ImageDraw.Draw(tile)
    frame.rounded_rectangle((0, 0, SIZE - 1, SIZE - 1), radius, outline=(224, 176, 74), width=26)
    frame.rounded_rectangle((26, 26, SIZE - 27, SIZE - 27), radius - 26, outline=(120, 84, 30), width=5)
    icon = tile.convert("RGBA")
    icon.putalpha(rounded_mask(SIZE, radius))

    out = os.path.join(HERE, "..", "Builds", "LegacyIcon")
    os.makedirs(out, exist_ok=True)
    icon.save(os.path.join(out, "night-sky.png"))


if __name__ == "__main__":
    main(sys.argv[1])
