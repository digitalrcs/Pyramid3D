# build_shop.py
# Version 2.8: the trader's stall and the three weapons sold only there, made with the
# same detail and textured materials as the 2.7 weapons (ArtSource/build_weapons.py).
# Run from the Game3D folder:
#
#   blender -b --factory-startup --python ArtSource/build_shop.py
#
# Exports to Assets/Resources/Models:
#   weapon_mace      bronze flanged mace; grip at the origin, pointing up Blender +Z (like the axe)
#   weapon_rifle     heavy hunting rifle; origin under the action, barrel toward Blender -Y (like the shotgun)
#   weapon_dynamite  three sticks of dynamite tied with cord, fuse on top; origin in the middle (like the flask)
#   shop_stall       a trader's stall: posts, counter, striped awning, shelves, crates and sacks;
#                    origin on the floor at the middle, the counter's front toward Blender -Y

import math
import os
import sys

import bpy

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_models  # noqa: E402
from build_models import box, cylinder, lathe, sphere, tube  # noqa: E402
import build_weapons as bw  # noqa: E402
from build_weapons import assemble, band, flat, grain, loft, ship, wrap  # noqa: E402

build_models.COLOURS.update({"dyn_paper": (0.62, 0.12, 0.08), "w_redlinen": (0.62, 0.10, 0.08), "clay": (0.62, 0.36, 0.22)})
bw.TILE.update({"w_redlinen": 0.12, "dyn_paper": 0.1})


def build_mace():
    # A haft of old wood with a leather grip; a pear-shaped bronze head with six flanges.
    parts = [cylinder("Haft", "w_oldwood", (0, 0, -0.14), (0, 0, 0.5), 0.017, 0.016, segments=14),
             lathe("Knob", "w_bronze", [(0, -0.19), (0.016, -0.186), (0.025, -0.172), (0.024, -0.155), (0.018, -0.14), (0, -0.14)], 16),
             cylinder("Sleeve", "w_leather", (0, 0, -0.12), (0, 0, 0.12), 0.0185, segments=14),
             lathe("Head", "w_bronze", [(0, 0.46), (0.024, 0.47), (0.04, 0.5), (0.046, 0.54), (0.042, 0.58), (0.03, 0.605), (0.014, 0.618), (0, 0.62)], 24),
             lathe("Collar", "w_bronze", [(0.017, 0.44), (0.024, 0.445), (0.025, 0.46), (0.019, 0.47), (0, 0.47)], 16)]
    parts += wrap("Grip", "w_leather", 0, 0, -0.11, 0.11, 0.0195, 9)
    parts += [band("Ring%d" % i, "w_gold", (0, 0, z), 0.0175, 0.0028) for i, z in enumerate((0.13, 0.42))]
    # Six flanges: thin bronze blades standing out from the head, each with a bevelled edge.
    for k in range(6):
        fin = flat("Flange%d" % k, "w_bronze", [(0.0, 0.47), (0.045, 0.49), (0.068, 0.53), (0.07, 0.57), (0.05, 0.605), (0.0, 0.615)], 0.008, 0.002)
        fin.rotation_euler = (0, 0, math.radians(90 + k * 60))
        parts.append(grain(fin, "z"))
    parts.append(lathe("Spike", "w_bronze", [(0, 0.615), (0.012, 0.618), (0.006, 0.645), (0, 0.66)], 12))
    ship("weapon_mace", assemble("Mace", parts))


def build_rifle():
    # A heavy single-shot hunting rifle: long octagonal barrel, steel falling-block action
    # worked by a lever under the wrist, walnut stock with a raised cheek piece.
    zb, r = 0.058, 0.0145
    parts = [grain(cylinder("Barrel", "w_blued", (0, -0.03, zb), (0, -0.82, zb), r, r * 0.85, segments=8), "y"),
             grain(cylinder("Muzzle", "w_blued", (0, -0.81, zb), (0, -0.822, zb), r * 0.9, segments=8), "y"),
             cylinder("Bore", "black", (0, -0.8215, zb), (0, -0.8235, zb), r * 0.45, segments=14),
             grain(box("Rib", "w_blued", (0, -0.42, zb + r * 0.95), (0.009, 0.78, 0.004), 0.0012), "y"),
             box("FrontSight", "w_steel", (0, -0.79, zb + r + 0.006), (0.003, 0.014, 0.01), 0.001),
             sphere("Bead", "w_brass", (0, -0.792, zb + r + 0.012), (0.0028, 0.0028, 0.0028), 10, 5),
             box("RearSight", "w_blued", (0, -0.22, zb + r + 0.006), (0.024, 0.008, 0.012), 0.0015),
             box("Leaf", "w_steel", (0, -0.22, zb + r + 0.015), (0.016, 0.003, 0.01), 0.001),
             # Receiver: a block of case-hardened steel with screws on its side.
             grain(box("Receiver", "w_steel", (0, 0.015, 0.045), (0.046, 0.11, 0.07), 0.006), "y"),
             grain(box("Breech", "w_blued", (0, -0.045, zb), (0.04, 0.025, 0.04), 0.005), "y"),
             grain(box("Block", "w_blued", (0, 0.03, 0.025), (0.036, 0.05, 0.03), 0.004), "y"),
             box("Hammer", "w_blued", (0, 0.07, 0.088), (0.008, 0.02, 0.018), 0.002),
             # Lever and trigger, and the guard the lever is shaped into.
             tube("Lever", "w_blued", [(0, 0.0, 0.01), (0, 0.02, -0.03), (0, 0.075, -0.045), (0, 0.13, -0.035), (0, 0.15, -0.015)], 0.0035),
             tube("Trigger", "w_blued", [(0, 0.04, 0.012), (0, 0.045, -0.006), (0, 0.053, -0.016)], 0.0032)]
    for side in (-1, 1):
        for y, z in ((-0.01, 0.06), (0.04, 0.03)):
            parts.append(cylinder("Screw%d%d" % (side, y * 100), "w_brass", (side * 0.023, y, z), (side * 0.0245, y, z), 0.004, segments=10))
    # Walnut fore-end, ending in a rounded schnabel tip, with a steel band.
    parts.append(grain(loft("ForeEnd", "w_walnut", [(-0.07, 0.034, 0.034, 0.024), (-0.09, 0.036, 0.04, 0.03), (-0.36, 0.038, 0.038, 0.03),
                                                     (-0.42, 0.036, 0.034, 0.03), (-0.44, 0.03, 0.028, 0.022), (-0.45, 0.032, 0.02, 0.012)]), "y"))
    parts.append(grain(box("Band", "w_blued", (0, -0.38, 0.046), (0.04, 0.012, 0.045), 0.002), "y"))
    # Stock: wrist, comb with a cheek piece on the left, deep butt, leather recoil pad.
    parts.append(grain(loft("Stock", "w_walnut", [(0.07, 0.04, 0.042, 0.06), (0.1, 0.028, 0.036, 0.05), (0.15, 0.012, 0.034, 0.046),
                                                   (0.2, 0.002, 0.042, 0.072), (0.28, -0.012, 0.05, 0.104), (0.38, -0.026, 0.054, 0.126),
                                                   (0.45, -0.032, 0.054, 0.132)]), "y"))
    parts.append(grain(loft("Cheek", "w_walnut", [(0.22, 0.03, 0.02, 0.03), (0.26, 0.032, 0.03, 0.04), (0.36, 0.028, 0.03, 0.04), (0.39, 0.025, 0.02, 0.03)]), "y"))
    parts[-1].location = (-0.022, 0, 0)
    parts.append(loft("ButtPad", "w_leather", [(0.45, -0.032, 0.055, 0.133), (0.47, -0.032, 0.056, 0.134)]))
    parts.append(build_models.torus("SwivelA", "w_steel", (0, 0.36, -0.1), 0.008, 0.0018, rotation=(0, 90, 0), segments=14))
    parts.append(build_models.torus("SwivelB", "w_steel", (0, -0.4, 0.016), 0.008, 0.0018, rotation=(0, 90, 0), segments=14))
    # Three spare cartridges in leather loops on the right of the butt.
    for k in range(3):
        y = 0.27 + k * 0.03
        parts.append(cylinder("Shell%d" % k, "w_brass", (0.03, y, -0.05), (0.03, y, -0.0), 0.0075, segments=12))
        parts.append(box("Loop%d" % k, "w_leather", (0.029, y, -0.028), (0.01, 0.02, 0.018), 0.002))
    ship("weapon_rifle", assemble("Rifle", parts, default_axis="y"))


def build_dynamite():
    # Three paper-wrapped sticks bound with cord; one long fuse curls up from the middle.
    parts = []
    for k, (x, y) in enumerate(((-0.0145, 0.008), (0.0145, 0.008), (0.0, -0.017))):
        parts.append(grain(cylinder("Stick%d" % k, "dyn_paper", (x, y, -0.1), (x, y, 0.1), 0.0145, segments=18), "z"))
        parts.append(cylinder("EndA%d" % k, "w_linen", (x, y, 0.1), (x, y, 0.103), 0.0135, segments=18))
        parts.append(cylinder("EndB%d" % k, "w_linen", (x, y, -0.103), (x, y, -0.1), 0.0135, segments=18))
        # A paper label band near each end.
        parts.append(cylinder("Label%d" % k, "w_linen", (x, y, 0.045), (x, y, 0.07), 0.0148, segments=18))
    for z in (-0.06, 0.03):
        parts += wrap("Tie%d_" % int(z * 100), "w_cord", 0, 0, z - 0.008, z + 0.008, 0.031, 3, 0.0025, lean=0)
    parts.append(tube("Fuse", "w_cord", [(0.0, -0.017, 0.1), (0.004, -0.02, 0.13), (0.02, -0.01, 0.155), (0.03, 0.01, 0.16), (0.022, 0.03, 0.15)], 0.0022))
    ship("weapon_dynamite", assemble("Dynamite", parts))


def build_stall():
    w, d = 2.6, 1.1                        # Width along X, depth along Y (front at -Y).
    front, back = -d / 2, d / 2
    parts = []
    # Four posts, the back ones taller so the awning slopes toward the customer.
    for x in (-w / 2 + 0.06, w / 2 - 0.06):
        parts.append(grain(box("PostF%d" % (x > 0), "w_oldwood", (x, front + 0.06, 1.05), (0.09, 0.09, 2.1), 0.012), "z"))
        parts.append(grain(box("PostB%d" % (x > 0), "w_oldwood", (x, back - 0.06, 1.2), (0.09, 0.09, 2.4), 0.012), "z"))
    # The counter: a thick top, a front of upright planks, a lower shelf.
    parts.append(grain(box("Counter", "w_oldwood", (0, front + 0.25, 0.95), (w - 0.1, 0.5, 0.06), 0.01), "x"))
    for i in range(11):
        x = -w / 2 + 0.17 + i * (w - 0.34) / 10
        parts.append(grain(box("Plank%d" % i, "w_oldwood", (x, front + 0.04, 0.47), (0.22, 0.035, 0.9), 0.008), "z"))
    parts.append(grain(box("LowShelf", "w_oldwood", (0, front + 0.3, 0.2), (w - 0.2, 0.45, 0.04), 0.008), "x"))
    # A back rack with two shelves for goods.
    for z in (1.15, 1.55):
        parts.append(grain(box("Shelf%d" % int(z * 100), "w_oldwood", (0, back - 0.16, z), (w - 0.2, 0.26, 0.035), 0.006), "x"))
    parts.append(grain(box("BackBoard", "w_oldwood", (0, back - 0.03, 1.35), (w - 0.2, 0.03, 0.9), 0.006), "x"))
    # Rails holding up the awning.
    parts.append(grain(box("RailF", "w_oldwood", (0, front + 0.06, 2.08), (w, 0.07, 0.07), 0.01), "x"))
    parts.append(grain(box("RailB", "w_oldwood", (0, back - 0.06, 2.38), (w, 0.07, 0.07), 0.01), "x"))
    # The awning: striped linen sloping from the back rail out past the front, with a hanging fringe.
    stripes = 12
    for i in range(stripes):
        x0 = -w / 2 - 0.05 + i * (w + 0.1) / stripes
        x1 = x0 + (w + 0.1) / stripes
        mat = "w_linen" if i % 2 == 0 else "w_redlinen"
        z_back, z_front, y_front = 2.43, 2.05, front - 0.35
        cloth = bw.loft("Awning%d" % i, mat, [(y, z + (0.05 * math.sin(math.pi * (y - back) / (y_front - back))), x1 - x0, 0.012)
                                              for y, z in ((back, z_back), ((back + y_front) / 2, (z_back + z_front) / 2), (y_front, z_front))], corner=0.3, steps=1)
        cloth.location = ((x0 + x1) / 2, 0, 0)
        parts.append(grain(cloth, "y"))
        # A fringe flap hanging at the front edge of each stripe.
        parts.append(grain(box("Flap%d" % i, mat, ((x0 + x1) / 2, y_front + 0.005, z_front - 0.12), (x1 - x0 - 0.01, 0.01, 0.22), 0.003), "z"))
    # A sign board above the counter with a gold coin painted in the middle.
    parts.append(grain(box("Sign", "w_oldwood", (0, front - 0.02, 1.82), (1.0, 0.04, 0.32), 0.012), "x"))
    disc = cylinder("SignCoin", "w_gold", (0, front - 0.045, 1.82), (0, front - 0.035, 1.82), 0.11, segments=32)
    parts.append(disc)
    parts.append(cylinder("SignHole", "w_brass", (0, front - 0.05, 1.82), (0, front - 0.044, 1.82), 0.03, segments=4))
    for x in (-0.4, 0.4):
        parts.append(tube("SignRope%d" % (x > 0), "w_cord", [(x, front - 0.02, 1.98), (x, front + 0.02, 2.05)], 0.008))
    # Goods on the back shelves: clay jars and cord-bound bundles.
    for k in range(7):
        x = -w / 2 + 0.3 + k * 0.33
        h = 0.18 + 0.06 * (k % 3)
        parts.append(lathe("Jar%d" % k, "clay", [(0, 0), (0.06, 0.005), (0.08, h * 0.45), (0.06, h * 0.85), (0.035, h * 0.92), (0.04, h), (0, h)], 16, (x, back - 0.16, 1.57)))
    for k in range(4):
        x = -w / 2 + 0.4 + k * 0.6
        roll = cylinder("Roll%d" % k, "w_linen", (x - 0.18, back - 0.16, 1.24), (x + 0.18, back - 0.16, 1.24), 0.07, segments=14)
        parts.append(grain(roll, "x"))
        parts += [band("RollTie%d%d" % (k, j), "w_cord", (x + dx, back - 0.16, 1.24), 0.071, 0.004, (0, 90, 0)) for j, dx in enumerate((-0.1, 0.1))]
    # Crates and grain sacks beside the counter.
    for k, (x, y, s) in enumerate(((-w / 2 - 0.45, -0.1, 0.5), (-w / 2 - 0.4, 0.3, 0.42), (w / 2 + 0.45, 0.1, 0.48))):
        parts.append(grain(box("Crate%d" % k, "w_oldwood", (x, y, s / 2), (s, s, s), 0.015), "x"))
        for z in (0.06, s - 0.06):
            parts.append(grain(box("CrateBand%d%d" % (k, z * 100), "w_iron", (x, y, z), (s + 0.01, s + 0.01, 0.03), 0.004), "x"))
    parts.append(grain(box("CrateTop", "w_oldwood", (-w / 2 - 0.45, -0.1, 0.5 + 0.21), (0.42, 0.42, 0.42), 0.015), "x"))
    for k, (x, y) in enumerate(((w / 2 + 0.35, -0.45), (w / 2 + 0.75, -0.3))):
        sack = sphere("Sack%d" % k, "w_linen", (x, y, 0.3), (0.24, 0.22, 0.32), 16, 10)
        parts.append(grain(sack, "z"))
        parts.append(band("SackTie%d" % k, "w_cord", (x, y, 0.56), 0.06, 0.006))
    ship("shop_stall", assemble("Stall", parts))


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for build in (build_mace, build_rifle, build_dynamite, build_stall):
        print("Building", build.__name__)
        build()
    print("Shop models exported")
