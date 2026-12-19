# build_labels.py
# Carved 3D lettering for signs in the game (dial points, the NEMA veil,
# niche numbers and the gods' names). HDRP cannot draw Unity's old 3D text,
# so each label is a small model instead. Run from the Game3D folder:
#
#   blender -b --factory-startup --python ArtSource/build_labels.py
#
# Letters are 1 unit tall, standing upright and facing -Y like every model;
# the game scales them. Exported as Assets/Resources/Models/label_<WORD>.fbx.

import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from build_models import export, finish, select_only  # noqa: E402

WORDS = ["N", "E", "S", "W", "NEMA", "AMEN", "1", "2", "3", "4", "5", "SUN   RIVER   MOON",
         "RA", "ISIS", "THOTH", "ANUBIS", "OSIRIS", "WEST", "MIDDLE", "EAST"]


def file_name(word):
    return "label_" + word.replace(" ", "")


def build_label(word):
    curve = bpy.data.curves.new(file_name(word), "FONT")
    curve.body = word
    curve.align_x = "CENTER"
    curve.align_y = "CENTER"
    curve.size = 1.0
    curve.extrude = 0.06
    curve.bevel_depth = 0.01
    obj = bpy.data.objects.new(file_name(word), curve)
    bpy.context.scene.collection.objects.link(obj)
    obj.rotation_euler = (1.5708, 0, 0)          # Stand the letters up, facing -Y.
    select_only([obj])
    bpy.ops.object.convert(target="MESH")
    obj = bpy.context.view_layer.objects.active
    bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
    finish(obj, "gold", smooth=False)
    export(file_name(word), [obj])


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for word in WORDS:
        build_label(word)
    print("Labels exported")
