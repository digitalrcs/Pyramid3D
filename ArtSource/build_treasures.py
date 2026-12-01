# build_treasures.py
# Hidden-chamber treasure: five gold coins, each struck with a real Egyptian
# hieroglyph (from the Noto Sans Egyptian Hieroglyphs font in ArtSource/Fonts),
# and a golden Horus idol. Run from the Game3D folder:
#
#   blender -b --factory-startup --python ArtSource/build_treasures.py
#
# Exports Assets/Resources/Models/coin_1.fbx ... coin_5.fbx and golden_idol.fbx.

import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_models import box, cylinder, export, finish, lathe, select_only, sphere, torus, join, jackal_head  # noqa: E402

FONT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "Fonts", "NotoSansEgyptianHieroglyphs-Regular.ttf")

# Ankh, Eye of Horus, sun disc, djed pillar, Horus falcon.
GLYPHS = ["\U000132F9", "\U00013080", "\U000131F3", "\U000132BD", "\U00013143"]


def glyph_relief(char, depth, size, z_face):
    """A raised hieroglyph standing up from the coin face (the coin faces -Y)."""
    font = bpy.data.fonts.load(FONT, check_existing=True)
    curve = bpy.data.curves.new("Glyph", "FONT")
    curve.font = font
    curve.body = char
    curve.align_x = "CENTER"
    curve.align_y = "CENTER"
    curve.size = size
    curve.extrude = depth
    obj = bpy.data.objects.new("Glyph", curve)
    bpy.context.scene.collection.objects.link(obj)
    obj.rotation_euler = (math.pi / 2, 0, 0)
    obj.location = (0, z_face, 0)
    select_only([obj])
    bpy.ops.object.convert(target="MESH")
    obj = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    return finish(obj, "gold", smooth=False)


def build_coin(index, char):
    # A thick coin standing upright (it spins in the game), 16 cm across.
    radius, thickness = 0.08, 0.012
    parts = [cylinder("Disc", "gold", (0, -thickness / 2, 0), (0, thickness / 2, 0), radius, segments=48),
             torus("RimFront", "gold", (0, -thickness / 2, 0), radius - 0.004, 0.004, rotation=(90, 0, 0), segments=48),
             torus("RimBack", "gold", (0, thickness / 2, 0), radius - 0.004, 0.004, rotation=(90, 0, 0), segments=48),
             glyph_relief(char, 0.003, 0.09, -thickness / 2 - 0.002)]
    back = glyph_relief(GLYPHS[(index + 2) % len(GLYPHS)], 0.003, 0.07, thickness / 2 + 0.002)
    back.rotation_euler = (0, 0, math.pi)
    parts.append(back)
    export("coin_%d" % (index + 1), [join("Coin", parts)])


def build_idol():
    # Horus seated on a throne block, gold with lapis eyes and inlay; about 45 cm tall.
    parts = [box("Base", "lapis", (0, 0, 0.03), (0.24, 0.28, 0.06), 0.01),
             box("Throne", "gold", (0, 0.03, 0.12), (0.2, 0.22, 0.14), 0.01),
             box("ThroneBack", "gold", (0, 0.13, 0.22), (0.2, 0.04, 0.3), 0.01),
             lathe("Body", "gold", [(0, 0.18), (0.06, 0.18), (0.07, 0.26), (0.06, 0.34), (0.045, 0.38), (0, 0.39)], 24, (0, 0.02, 0)),
             cylinder("ShinL", "gold", (-0.035, -0.06, 0.06), (-0.035, -0.06, 0.18), 0.018),
             cylinder("ShinR", "gold", (0.035, -0.06, 0.06), (0.035, -0.06, 0.18), 0.018),
             box("Lap", "gold", (0, -0.03, 0.19), (0.1, 0.1, 0.03), 0.01),
             sphere("Head", "gold", (0, 0.015, 0.42), (0.045, 0.05, 0.045)),
             lathe("Beak", "gold", [(0, 0), (0.014, 0), (0, 0.05)], 12, (0, -0.02, 0.41)),
             sphere("EyeL", "lapis", (-0.025, -0.02, 0.43), (0.01, 0.006, 0.008)),
             sphere("EyeR", "lapis", (0.025, -0.02, 0.43), (0.01, 0.006, 0.008)),
             lathe("Crown", "gold", [(0, 0.46), (0.03, 0.46), (0.025, 0.53), (0.01, 0.56), (0, 0.56)], 16, (0, 0.015, 0)),
             box("Collar", "lapis", (0, -0.01, 0.35), (0.1, 0.06, 0.02), 0.005)]
    parts[8].rotation_euler = (math.radians(100), 0, 0)
    export("golden_idol", [join("GoldenIdol", parts)])


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for i, char in enumerate(GLYPHS):
        build_coin(i, char)
    build_idol()
    print("Treasures exported")
