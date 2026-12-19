# build_shop.py
# Build the shop separately from its updated display items. From Game3D run:
#
#   blender -b --factory-startup --python-exit-code 1 --python ArtSource/build_shop.py -- --stage Builds/Stall --stall
#
# Review the result before copying it into Assets/Resources/Models.
# Omit --stall to also export these legacy stock meshes into the staging folder:
#   weapon_dynamite  three sticks of dynamite tied with cord, fuse on top; origin in the middle (like the flask)
#   shop_stall       a trader's stall: posts, counter, scalloped awning, shelves, crates and sacks;
#                    origin on the floor at the middle, the counter's front toward Blender -Y

import argparse
from pathlib import Path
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
build_models.COLOURS.update({"canopy": (.055, .23, .31), "hem": (.91, .54, .14),
                             "faience": (.08, .56, .52), "gilt": (.97, .67, .24)})
bw.TILE.update({"w_redlinen": 0.12, "dyn_paper": 0.1, "canopy": .18, "hem": .14})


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


def canopy(parts):
    """One woven sheet, hemmed along the load-bearing selvedges.

    Fold over the rail, hang in scallops, then stitch a pair of gold bands
    following that curve. The reverse side is visible from inside the shop.
    """
    lobes, divisions = 5, 24
    nx = lobes * divisions
    rows = []
    for j in range(16):
        t = j / 15
        rows.append((.59 - t * 1.32, 2.64 - .298 * t - .094 * math.sin(math.pi * t), 0))
    rows.extend([(-.748, 2.327, 0), (-.753, 2.305, 0)])
    rows.extend([(-.754, 2.305, p) for p in (.12, .23, .36, .53, .66, .71, .78, .86, .97, 1)])
    verts, faces, brocade = [], [], []
    for j, (y, z, drop) in enumerate(rows):
        for i in range(nx + 1):
            x = 2.86 * (i / nx - .5)
            wave = math.sin(math.pi * i / divisions)
            pleat = .015 * math.cos(4 * math.pi * i / divisions + y * .79) + .008 * math.sin(13 * x + y * 3)
            sag = .019 * (1 - (x / 1.43) ** 2)
            edge = min(j * .2, (17 - j) * .4)
            verts.append((x, y + pleat * (1.0 - max(0, edge)) - .022 * drop * wave ** 2,
                          z - drop * (.109 + .16 * abs(wave) ** 1.32) - sag + pleat * max(0, edge)))
            if not i or not j:
                continue
            v = len(verts) - 1
            faces.append((v - nx - 2, v - 1, v, v - nx - 1))
            brocade.append(j in (16, 24, 26) or min(i, nx - i + 1) in (1, 3, 4))
    mesh = bpy.data.meshes.new("Woven canopy")
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    cloth = build_models.link(bpy.data.objects.new("Canopy", mesh))
    build_models.finish(cloth, "canopy")
    cloth.data.materials.append(build_models.material("hem"))
    for poly, accent in zip(mesh.polygons, brocade):
        poly.material_index = int(accent)
    bpy.context.view_layer.objects.active = cloth
    wall = cloth.modifiers.new("Cloth lining", "SOLIDIFY")
    wall.thickness = .006
    wall.offset = 0
    bpy.ops.object.modifier_apply(modifier=wall.name)
    parts.append(grain(cloth, "x"))
    for i in range(lobes + 1):
        x, y, z = verts[-nx - 1 + i * divisions]
        parts.append(lathe("Drop", "hem", [(0, -.155), (.034, -.15), (.02, -.11), (.008, -.076),
                                            (.016, -.06), (.008, -.031), (.006, .012), (0, .013)], 14, (x, y, z)))
        parts.append(sphere("Bead", "faience", (x, y, z - .045), (.021, .021, .028), 12, 8))


def build_stall():
    parts = []
    canopy(parts)
    # Turned bronze sockets and gilt bands support the canopy on cedar poles.
    for x in (-1.26, 1.26):
        for y, h in ((-.49, 2.31), (.476, 2.54)):
            parts.append(cylinder("Cedar", "w_walnut", (x, y, .01), (x, y, h), .066, .046, 24))
            parts.append(lathe("Shoe", "w_bronze", [(0, 0), (.105, 0), (.105, .046), (.089, .064),
                                                    (.079, .31), (.097, .32), (.097, .36), (.068, .39)], 28, (x, y, 0)))
            for z in (.103, .289, .876, 1.063, h - .28, h - .2):
                r = .086 if z < .4 else .065 if z < 1.1 else .056
                parts.append(lathe("Fillet", "gilt", [(r - .013, -.024), (r, -.015), (r, .015),
                                                        (r - .013, .024)], 20, (x, y, z)))
            parts.append(lathe("Cap", "faience", [(.045, -.19), (.076, -.09), (.087, -.055),
                                                  (.079, -.028), (.042, -.018)], 24, (x, y, h)))
        parts.append(cylinder("Strut", "w_walnut", (x, .49, 2.515), (x, -.73, 2.29), .034))
    for y, z in ((-.706, 2.278), (.51, 2.557)):
        parts.append(cylinder("Rail", "w_walnut", (-1.47, y, z), (1.47, y, z), .04))
        for x in (-1.476, 1.476):
            parts.append(sphere("Finial", "gilt", (x, y, z), (.061, .055, .055), 18, 10))
    # The hook under the centre of the roof takes the hanging lamp in Shop.cs.
    parts.append(cylinder("Lamp rail", "w_walnut", (-1.26, -.10, 2.36), (1.26, -.10, 2.36), .028))
    parts.append(band("Hook", "gilt", (0, -.10, 2.33), .049, .009, (90, 0, 0)))
    parts.append(grain(box("Counter", "w_walnut", (0, -.261, .934), (2.45, .62, .092), .016), "x"))
    parts.append(grain(box("Case", "w_oldwood", (0, -.232, .47), (2.41, .612, .89), .015), "z"))
    for z, height in ((.077, .09), (.851, .079), (.944, .024)):
        parts.append(box("Lip", "w_bronze", (0, -.242, z), (2.453, .677, height), .009))
    for z in (.13, .80):
        parts.append(box("Cornice", "gilt", (0, -.56, z), (2.365, .05, .024), .005))
    for x in (-1.13, 1.13):
        parts.append(box("Inlay", "faience", (x, -.553, .465), (.096, .036, .66), .007))
        for dx in (-.056, .056):
            parts.append(box("Fillet", "gilt", (x + dx, -.56, .465), (.019, .05, .666), .004))
        for z in (.225, .465, .705):
            parts.append(sphere("Boss", "gilt", (x, -.578, z), (.034, .017, .034), 14, 8))
    # Raised shelves with a retaining rail. No floating or intersecting stock.
    for z in (1.11, 1.52):
        parts.append(grain(box("Shelf", "w_walnut", (0, .367, z), (2.45, .302, .048), .007), "x"))
        parts.append(box("Trim", "gilt", (0, .215, z + .006), (2.43, .012, .025), .003))
    for i in range(9):
        parts.append(grain(box("Back", "w_oldwood", ((i - 4) * .27, .525, 1.168),
                               (.266, .036, 1.96), .005), "z"))
    for k, x in enumerate([-1, -.758, -.53, -.29, .36, .614, .842, 1.058]):
        typ = (0, 1, 1, 2, 1, 0, 2, 0)[k]
        h = (.385, .28, .225)[typ]
        r = (.101, .085, .092)[typ]
        shape = [(0, 0), (.54, 0), (.57, .04), (.45, .09), (.84, .31), (1, .59),
                 (.94, .71), (.67, .78), (.32, .84), (.34, .95), (.5, .969),
                 (.5, 1), (.35, 1), (.23, .95), (.22, .75), (0, .71)]
        loc = (x, .36, 1.544)
        parts.append(lathe("Unguent", ("faience", "clay", "lapis")[typ],
                           [(u * r, v * h) for u, v in shape], 24, loc))
        for v, u in ((.586, 1.003), (.696, .958), (.98, .49)):
            parts.append(band("Kin", "gilt", (x, .36, loc[2] + v * h), r * u, .005))
    for i, x in enumerate((-.876, -.294, .252, .838)):
        for n, (y, z) in enumerate(((.301, 1.194), (.43, 1.194), (.369, 1.30))):
            mat = ("canopy", "w_linen", "hem", "w_redlinen")[(i + n) % 4]
            parts.append(grain(cylinder("Bolt", mat, (x - .212, y, z), (x + .212, y, z), .06, segments=20), "x"))
            for dx in (-.15, .15):
                parts.append(band("Tie", "w_cord", (x + dx, y, z), .061, .005, (0, 90, 0)))
    # Cargo trunks and cinched sacks within the stall's blocking volume.
    for x, y, z, size in ((-1.698, -.11, 0, .567), (-1.682, -.063, .568, .42), (1.72, .23, 0, .516)):
        parts.append(grain(box("Chest", "w_oldwood", (x, y, z + size / 2), (size, size, size), .018), "x"))
        for off in (-.327, .327):
            parts.append(box("Binding", "w_bronze", (x + off * size, y, z + size / 2),
                             (.041, size + .016, size + .016), .007))
        parts.append(box("Latch", "gilt", (x, y - size / 2, z + size * .71), (.071, .025, .103), .007))
    for x, y, h in ((1.578, -.277, .58), (1.922, -.337, .46)):
        shape = [(0, 0), (.137, .005), (.168, .155), (.173, .58), (.153, .747),
                 (.058, .86), (.045, .903), (.085, .995), (.073, 1), (.022, .872), (0, .849)]
        parts.append(lathe("Sack", "w_linen", [(r, t * h) for r, t in shape], 20, (x, y, 0)))
        parts.append(band("Twine", "w_cord", (x, y, .89 * h), .051, .008))
    ship("shop_stall", assemble("Stall", parts))


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--stage", type=Path, required=True, help="Fresh output directory outside Assets")
    parser.add_argument("--stall", action="store_true", help="Only the trader's booth")
    args = parser.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
    stage = args.stage.resolve()
    if stage.is_relative_to(Path(__file__).resolve().parents[1] / "Assets"):
        parser.error("Choose an output directory outside Assets")
    stage.mkdir(parents=True, exist_ok=False)
    build_models.OUT = str(stage)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    for build in ((build_stall,) if args.stall else (build_dynamite, build_stall)):
        print("Building", build.__name__)
        build()
    print("Shop models exported")
