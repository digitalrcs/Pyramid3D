# Export the Crystal of Thoth. build_temple.py uses the shared glyph relief
# below for the five coins and also builds the Horus idol and scale armour.
# blender -b --factory-startup --python ArtSource/build_treasures.py

import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_models import export, finish, lathe, select_only, join  # noqa: E402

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


def build_crystal():
    # The Crystal of Thoth: a tall hexagonal crystal glowing blue-green, with smaller shards.
    parts = [lathe("Main", "teal_glow", [(0, 0), (0.07, 0.05), (0.08, 0.32), (0, 0.48)], 6),
             lathe("ShardA", "crystal", [(0, 0), (0.035, 0.03), (0.04, 0.16), (0, 0.25)], 6, (0.09, 0.02, 0)),
             lathe("ShardB", "crystal", [(0, 0), (0.03, 0.03), (0.035, 0.12), (0, 0.2)], 6, (-0.08, -0.03, 0)),
             lathe("Base", "gold", [(0, -0.02), (0.13, -0.02), (0.11, 0.04), (0, 0.04)], 24)]
    parts[1].rotation_euler = (0.3, 0.2, 0)
    parts[2].rotation_euler = (-0.25, -0.3, 0)
    export("answer_crystal", [join("Crystal", parts)])


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    build_crystal()
    print("Crystal exported")
