# build_relics.py
# Royal burial treasures and judgement statues, in the style of New Kingdom
# tomb goods (original models built from simple shapes, not scanned or traced).
# Run from the Game3D folder:
#
#   blender -b --factory-startup --python ArtSource/build_relics.py
#
# Exports into Assets/Resources/Models:
#   gold_mask        a gold funerary mask with a striped nemes headcloth (0.55 m)
#   gold_coffin      a gold anthropoid coffin with feathered wings (1.9 m)
#   canopic_jar      one alabaster canopic jar with a royal head lid (0.45 m)
#   papyrus_scroll   a rolled papyrus tied with cord (0.3 m)
#   decor_mask       the gold mask on a basalt pedestal (wall decor)
#   decor_coffin     the gold coffin standing on a plinth (wall decor)
#   decor_judgement  the great balance of judgement with heart and feather (wall decor)
#   decor_ammit      a statue of Ammit the Devourer on a plinth (wall decor)
#
# Same conventions as build_models.py: metres, +Z up, floor at z = 0, fronts face
# Blender -Y. Materials are matched by name in Unity (Art.Named): gold, lapis,
# carnelian, turquoise, obsidian, white, basalt, ivory, ...

import math
import os
import sys

import bmesh
import bpy
from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import build_models as bm_  # noqa: E402
from build_models import box, cylinder, export, finish, join, lathe, link, sphere, torus, tube  # noqa: E402

bm_.COLOURS.update({"carnelian": (0.62, 0.16, 0.08), "turquoise": (0.2, 0.62, 0.6), "alabaster": (0.9, 0.86, 0.74)})


# ----- Helpers -----

def grid_object(name, cols, rows, position, materials, material_of, smooth=True):
    """A quad grid. position(i, j) -> (x, y, z); material_of(i + 0.5, j + 0.5) -> index into materials."""
    b = bmesh.new()
    verts = [[b.verts.new(position(i, j)) for i in range(cols + 1)] for j in range(rows + 1)]
    for j in range(rows):
        for i in range(cols):
            f = b.faces.new((verts[j][i], verts[j][i + 1], verts[j + 1][i + 1], verts[j + 1][i]))
            f.material_index = material_of(i + 0.5, j + 0.5)
            f.smooth = smooth
    bmesh.ops.remove_doubles(b, verts=b.verts[:], dist=1e-5)
    bmesh.ops.recalc_face_normals(b, faces=b.faces[:])
    mesh = bpy.data.meshes.new(name)
    b.to_mesh(mesh)
    b.free()
    for m in materials:
        mesh.materials.append(bm_.material(m))
    return link(bpy.data.objects.new(name, mesh))


def smoothstep(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def gauss(x, z, cx, cz, sx, sz):
    return math.exp(-(((x - cx) / sx) ** 2 + ((z - cz) / sz) ** 2))


# ----- The royal face (shared by the mask and the coffin) -----
# Face coordinates: x across (-1..1), z up (-1.25 chin .. 1 brow line). Depth in face units.

def face_depth(x, z):
    shell = math.sqrt(max(0.0, 1 - (x / 1.05) ** 2 - (max(z, -0.2) / 1.7) ** 2)) * 0.62
    d = shell
    d += 0.22 * gauss(x, z, 0, -0.32, 0.13, 0.42) * smoothstep(0.35, -0.25, z)   # nose ridge, growing to the tip
    d += 0.08 * gauss(x, z, 0, -0.55, 0.26, 0.10)                                   # nostrils and wings
    d -= 0.08 * gauss(x, z, 0.36, 0.12, 0.22, 0.12) + 0.08 * gauss(x, z, -0.36, 0.12, 0.22, 0.12)   # eye sockets
    d += 0.05 * gauss(x, z, 0.36, 0.12, 0.15, 0.07) + 0.05 * gauss(x, z, -0.36, 0.12, 0.15, 0.07)   # eyeballs
    d += 0.04 * gauss(x, z, 0.36, 0.33, 0.3, 0.06) + 0.04 * gauss(x, z, -0.36, 0.33, 0.3, 0.06)     # brows
    d += 0.07 * gauss(x, z, 0, -0.8, 0.26, 0.07) - 0.03 * gauss(x, z, 0, -0.86, 0.3, 0.015)          # lips and their parting
    d += 0.05 * gauss(x, z, 0, -1.08, 0.24, 0.12)                                                   # chin
    d += 0.04 * gauss(x, z, 0.55, -0.25, 0.22, 0.3) + 0.04 * gauss(x, z, -0.55, -0.25, 0.22, 0.3)   # cheeks
    # Taper the jaw toward the chin.
    if z < -0.3:
        d -= 0.25 * (abs(x) ** 2) * smoothstep(-0.3, -1.25, z)
    return d


def face_region(x, z):
    """Inlay regions: 0 gold, 1 lapis (brows, kohl), 2 white (eyes), 3 obsidian (pupils)."""
    for sx in (-1, 1):
        ex, ez = x * sx - 0.36, z - 0.12
        if (ex / 0.17) ** 2 + (ez / 0.06) ** 2 < 1:
            return 3 if (ex / 0.05) ** 2 + (ez / 0.055) ** 2 < 1 else 2
        if 0.2 < x * sx < 0.68 and abs(z - (0.12 + 0.0)) < 0.09 and (ex / 0.24) ** 2 + (ez / 0.09) ** 2 < 1:
            return 1                                                                   # kohl rim
        if ex > 0.1 and ex < 0.42 and abs(ez - 0.01 + (ex - 0.1) * 0.08) < 0.022:
            return 1                                                                   # cosmetic line
        if abs(z - (0.33 - 0.12 * (x * sx - 0.36) ** 2 * 4)) < 0.035 and 0.12 < x * sx < 0.7:
            return 1                                                                   # brow
    return 0


def royal_face(scale, centre, cols=150, rows=170, material="gold"):
    """The front of the face as a smooth shell. centre = (x, y, z) of the brow-line centre."""
    cx, cy, cz = centre
    s = scale

    def pos(i, j):
        x = -1.05 + 2.1 * i / cols
        z = -1.25 + 1.9 * j / rows
        x2 = 0.9 * x * (1 - 0.24 * smoothstep(-0.3, -1.25, z))          # narrower jaw
        return (cx + x2 * s, cy - face_depth(x, z) * s, cz + z * s)

    def mat(fi, fj):
        x = -1.05 + 2.1 * fi / cols
        z = -1.25 + 1.9 * fj / rows
        return face_region(x, z)

    return grid_object("Face", cols, rows, pos, [material, "lapis", "white", "obsidian"], mat)


def nemes(scale, centre, stripe_mats=("gold", "lapis"), lappet_length=1.9):
    """The striped royal headcloth: a cap over the head, flaring wings beside the face, lappets on the chest."""
    cx, cy, cz = centre
    s = scale
    rows, cols = 80, 64
    top, bottom = 1.25, -1.35

    def half_width(z):
        if z > 0.55:
            return 1.12 * math.sqrt(max(0.0, 1 - ((z - 0.55) / 0.72) ** 2)) + 0.02
        if z > -0.2:
            return 1.12 + 0.55 * smoothstep(0.55, -0.2, z)
        return 1.67 - 0.15 * smoothstep(-0.2, bottom, z)

    def pos(i, j):
        z = top - (top - bottom) * j / rows
        phi = math.radians(-12 + 204 * i / cols)        # around the sides and back
        w = half_width(z)
        depth_back = 1.05 * (0.6 + 0.4 * smoothstep(1.25, 0.4, z))
        x = w * math.cos(phi)
        y = 0.18 + depth_back * math.sin(phi) * (0.95 if z > -0.2 else 0.75)
        # Flatten the wings a little so they read as cloth panels.
        if z < 0.4:
            y = 0.18 + (y - 0.18) * 0.82
        return (cx + x * s, cy + y * s, cz + z * s)

    def mat(fi, fj):
        z = top - (top - bottom) * fj / rows
        return int((z + 4) / 0.11) % 2

    parts = [grid_object("Nemes", cols, rows, pos, list(stripe_mats), mat)]

    # The front of the cap, over the forehead, closing the headcloth above the brow band.
    def cap_pos(i, j):
        z = top - (top - 0.56) * j / 24
        phi = math.radians(180 + 192 * i / 48)
        w = half_width(z)
        x = w * math.cos(phi)
        y = 0.18 + 0.82 * math.sin(phi) * (0.35 + 0.65 * smoothstep(top, 0.56, z))
        return (cx + x * s, cy + y * s, cz + z * s)

    parts.append(grid_object("Cap", 48, 24, cap_pos, list(stripe_mats), lambda fi, fj: int(((top - (top - 0.56) * fj / 24) + 4) / 0.11) % 2))
    # Gold brow band across the forehead.
    parts.append(cylinder("Band", "gold", (cx - 1.13 * s, cy - 0.12 * s, cz + 0.58 * s), (cx + 1.13 * s, cy - 0.12 * s, cz + 0.58 * s), 0.07 * s, segments=12))
    # Lappets hanging in front of the shoulders.
    for sx in (-1, 1):
        lrows = 28

        def lpos(i, j, sx=sx):
            t = j / lrows
            z = -0.15 - lappet_length * t
            x = sx * (0.98 + 0.5 * i / 3 - 0.12 * t)
            y = 0.02 - 0.22 * t + 0.04 * i
            return (cx + x * s, cy + y * s, cz + z * s)

        parts.append(grid_object("Lappet", 3, lrows, lpos, list(stripe_mats), lambda fi, fj: int(fj / 2.0) % 2))
    return parts


def uraeus_and_vulture(scale, centre):
    cx, cy, cz = centre
    s = scale
    parts = [tube("Cobra", "gold", [(cx + 0.12 * s, cy - 0.15 * s, cz + 0.55 * s), (cx + 0.05 * s, cy - 0.32 * s, cz + 0.72 * s),
                                    (cx, cy - 0.38 * s, cz + 0.95 * s), (cx, cy - 0.32 * s, cz + 1.12 * s)], 0.05 * s,
                  [0.7, 1.0, 1.1, 0.9]),
             sphere("Hood", "gold", (cx, cy - 0.31 * s, cz + 1.12 * s), (0.11 * s, 0.04 * s, 0.13 * s)),
             sphere("HoodInlay", "carnelian", (cx, cy - 0.35 * s, cz + 1.1 * s), (0.05 * s, 0.015 * s, 0.07 * s)),
             sphere("VultureHead", "gold", (cx - 0.12 * s, cy - 0.36 * s, cz + 0.8 * s), (0.07 * s, 0.09 * s, 0.07 * s)),
             lathe("VultureBeak", "obsidian", [(0, 0), (0.03 * s, 0), (0, 0.08 * s)], 8, (cx - 0.12 * s, cy - 0.43 * s, cz + 0.77 * s))]
    return parts


def broad_collar(scale, centre, rings=7, width=1.9, depth=0.9):
    """A wesekh collar of bead rows, as a curved plate across the chest."""
    cx, cy, cz = centre
    s = scale
    cols, rows = 48, rings * 3
    mats = ["gold", "lapis", "turquoise", "carnelian"]

    def pos(i, j):
        a = math.radians(200 + 140 * i / cols)
        r = 0.45 + (width / 2) * j / rows
        x = r * math.cos(a) * 1.05
        z = r * math.sin(a) * 0.55
        y = -0.02 - 0.25 * (1 - (x / (width * 0.6)) ** 2) * 0.4 - 0.08 * j / rows
        return (cx + x * s, cy + y * s, cz + z * s)

    return grid_object("Collar", cols, rows, pos, mats, lambda fi, fj: [0, 1, 0, 2, 0, 3][int(fj / 3) % 6] if int(fj) % 3 else 0)


def false_beard(scale, centre, mat="lapis"):
    cx, cy, cz = centre
    s = scale
    parts = [tube("Beard", mat, [(cx, cy - 0.32 * s, cz - 1.2 * s), (cx, cy - 0.36 * s, cz - 1.5 * s), (cx, cy - 0.3 * s, cz - 1.85 * s)],
                  0.09 * s, [0.9, 1.0, 1.1])]
    for k in range(6):
        parts.append(torus("BeardBand%d" % k, "gold", (cx, cy - 0.34 * s, cz - (1.27 + k * 0.1) * s), 0.09 * s, 0.015 * s, rotation=(10, 0, 0)))
    parts.append(sphere("BeardTip", "gold", (cx, cy - 0.3 * s, cz - 1.9 * s), (0.11 * s, 0.07 * s, 0.05 * s)))
    return parts


# ----- Gold funerary mask -----

def mask_parts(s=0.12, base=0.0):
    """The mask, about 0.55 m tall when s = 0.12, standing on z = base."""
    centre = (0, 0, base + 2.6 * s)
    parts = [royal_face(s, centre)]
    parts += nemes(s, centre)
    parts += uraeus_and_vulture(s, centre)
    parts += false_beard(s, centre)
    parts.append(broad_collar(s, (0, 0.05 * s, base + 1.35 * s)))
    # Ears (gold), at the sides of the face under the headcloth edge.
    for sx in (-1, 1):
        parts.append(sphere("Ear", "gold", (sx * 1.0 * s, 0.05 * s, base + 2.55 * s), (0.08 * s, 0.14 * s, 0.24 * s)))
    # A back plate closes the shell so the mask reads solid from any side.
    parts.append(sphere("Back", "gold", (0, 0.35 * s, base + 2.3 * s), (1.0 * s, 0.8 * s, 1.3 * s)))
    return parts


# ----- Gold anthropoid coffin -----

def coffin_parts(height=1.9, base=0.0):
    """Standing coffin: head and nemes at the top, crossed arms with crook and flail, feathered wings below."""
    s = height / 1.9
    face_s = 0.15 * s
    head_z = base + 1.62 * s
    centre = (0, -0.07 * s, head_z)
    parts = [royal_face(face_s, centre, 70, 90)]
    parts += nemes(face_s, centre, lappet_length=2.2)
    parts += uraeus_and_vulture(face_s, centre)
    parts += false_beard(face_s, centre, "lapis")

    # Body: an elongated rounded shell, wide at the shoulders, narrow at the ankles, with a foot box.
    rows, cols = 200, 140
    mats = ["gold", "lapis", "turquoise", "carnelian"]

    def half_width(z):    # z in metres above base
        t = z / (1.5 * s)
        w = 0.15 + 0.08 * smoothstep(0.0, 0.55, t) + 0.03 * smoothstep(0.75, 0.92, t)
        if t > 0.92:
            w = 0.09 + (w - 0.09) * math.sqrt(max(0.0, 1 - ((t - 0.92) / 0.08) ** 2))
        return s * w

    def pos(i, j):
        z = 1.5 * s * j / rows
        a = 2 * math.pi * i / cols
        w = half_width(z)
        d = w * (0.75 if math.sin(a) < 0 else 0.62)
        return (w * math.cos(a), d * math.sin(a), base + z)

    def mat(fi, fj):
        a = 2 * math.pi * fi / cols
        z = 1.5 * fj / rows
        if math.sin(a) > 0.2:
            return 0                                           # back: plain gold
        x = math.cos(a)
        if z < 0.12:
            return 0                                           # foot band
        if 0.58 < z < 0.66 or 0.3 < z < 0.34:
            return 1                                           # bands across the legs
        if abs(x) < 0.12:
            return 0                                           # the central text column
        # Rishi feathers: overlapping rows of feathers in lapis, turquoise and carnelian, outlined in gold.
        row = int(z / 0.055)
        fz = (z / 0.055) % 1.0
        col = a * 14 / (2 * math.pi) + (0.5 if row % 2 else 0.0)
        fc = col % 1.0
        if fz < 0.14 + 0.5 * ((fc - 0.5) * 2) ** 2 or fc < 0.08 or fc > 0.92:
            return 0
        return [1, 2, 3][row % 3]

    parts.append(grid_object("Body", cols, rows, pos, mats, mat))
    parts.append(box("FootBox", "gold", (0, -0.03 * s, base + 0.04 * s), (0.36 * s, 0.32 * s, 0.08 * s)))
    # A column of hieroglyphs down the front (raised gold signs on lapis).
    parts.append(box("TextColumn", "lapis", (0, -0.18 * s, base + 0.7 * s), (0.06 * s, 0.02 * s, 0.9 * s)))
    for k in range(9):
        parts.append(box("Sign%d" % k, "gold", (0, -0.192 * s, base + (0.3 + k * 0.095) * s), (0.04 * s, 0.01 * s, 0.05 * s)))

    # Crossed arms with crook (left) and flail (right), over a wide collar.
    parts.append(broad_collar(face_s, (0, -0.06 * s, base + 1.36 * s), rings=7, width=2.8))
    for sx, tool in ((-1, "crook"), (1, "flail")):
        shoulder = Vector((sx * 0.19 * s, -0.17 * s, base + 1.28 * s))
        hand = Vector((-sx * 0.06 * s, -0.22 * s, base + 1.12 * s))
        parts.append(cylinder("Forearm", "gold", tuple(shoulder), tuple(hand), 0.04 * s, 0.035 * s))
        parts.append(sphere("Fist", "gold", tuple(hand), (0.045 * s, 0.04 * s, 0.05 * s)))
        if tool == "crook":
            parts.append(tube("Crook", "lapis", [(hand.x, hand.y - 0.02 * s, hand.z - 0.12 * s), (hand.x, hand.y - 0.03 * s, hand.z + 0.18 * s),
                                                 (hand.x + 0.03 * s, hand.y - 0.03 * s, hand.z + 0.3 * s), (hand.x + 0.1 * s, hand.y - 0.03 * s, hand.z + 0.3 * s),
                                                 (hand.x + 0.12 * s, hand.y - 0.03 * s, hand.z + 0.24 * s)], 0.014 * s))
        else:
            top = (hand.x - 0.05 * s, hand.y - 0.03 * s, hand.z + 0.26 * s)
            parts.append(cylinder("FlailHandle", "gold", (hand.x, hand.y - 0.03 * s, hand.z - 0.08 * s), top, 0.012 * s))
            for k in range(3):
                end = (top[0] - 0.06 * s - k * 0.02 * s, top[1] - 0.01 * s, top[2] - 0.2 * s)
                parts.append(tube("FlailStrand", "carnelian" if k % 2 else "lapis", [top, (top[0] - 0.05 * s, top[1], top[2] - 0.08 * s), end], 0.01 * s))
    return parts


# ----- Canopic jar and papyrus scroll -----

def canopic_parts(base=0.0, s=1.0):
    profile = [(0, 0), (0.07 * s, 0)]
    for k in range(13):
        t = k / 12
        profile.append(((0.085 + 0.045 * math.sin(math.pi * (0.15 + 0.75 * t)) - 0.01 * t) * s, (0.01 + 0.29 * t) * s))
    profile += [(0.075 * s, 0.31 * s), (0, 0.31 * s)]
    jar = lathe("Jar", "alabaster", profile, 48, (0, 0, base))
    parts = [jar, torus("Band", "lapis", (0, 0, base + 0.2 * s), 0.124 * s, 0.005 * s), box("Inscription", "lapis", (0, -0.116 * s, base + 0.14 * s), (0.04 * s, 0.012 * s, 0.13 * s))]
    lid_s = 0.055 * s
    centre = (0, 0, base + 0.38 * s)
    parts.append(royal_face(lid_s, centre, 40, 50, "alabaster"))
    parts += nemes(lid_s, centre, ("alabaster", "carnelian"), lappet_length=1.1)
    return parts


def scroll_parts():
    parts = [cylinder("Roll", "papyrus", (-0.15, 0, 0.035), (0.15, 0, 0.035), 0.035, segments=24),
             cylinder("Edge", "papyrus", (-0.15, -0.035, 0.004), (0.15, -0.07, 0.004), 0.004, segments=6)]
    parts.append(box("Sheet", "papyrus", (0, -0.08, 0.003), (0.29, 0.1, 0.004)))
    for x in (-0.07, 0.07):
        parts.append(torus("Tie", "rope", (x, 0, 0.035), 0.037, 0.004, rotation=(0, 90, 0)))
    for k in range(5):
        parts.append(box("Ink%d" % k, "black", (-0.1 + k * 0.05, -0.085, 0.0055), (0.012, 0.07, 0.001)))
    parts.append(box("Vignette", "carnelian", (0.08, -0.08, 0.0055), (0.04, 0.05, 0.001)))
    return parts


# ----- Balance of judgement -----

def judgement_parts():
    parts = [box("Base", "basalt", (0, 0, 0.08), (0.9, 0.6, 0.16), 0.02),
             box("Step", "white", (0, 0, 0.2), (0.6, 0.4, 0.08)),
             cylinder("Post", "basalt", (0, 0, 0.24), (0, 0, 2.05), 0.045, segments=16)]
    for k in range(5):
        parts.append(torus("PostBand%d" % k, "gold", (0, 0, 0.5 + k * 0.32), 0.05, 0.01))
    # A baboon of Thoth on the top, with the moon disc.
    parts += [sphere("BaboonBody", "jade", (0, 0.02, 2.17), (0.09, 0.08, 0.12)),
              sphere("BaboonHead", "jade", (0, -0.05, 2.32), (0.07, 0.07, 0.07)),
              sphere("Muzzle", "jade", (0, -0.11, 2.3), (0.04, 0.04, 0.035)),
              cylinder("Moon", "silver", (0, -0.01, 2.45), (0, 0.01, 2.45), 0.07, segments=24)]
    # Beam and pans.
    parts.append(cylinder("Beam", "basalt", (-0.75, 0, 2.0), (0.75, 0, 2.0), 0.025, segments=12))
    for sx in (-1, 1):
        parts.append(lathe("Cap%d" % sx, "gold", [(0, 0), (0.035, 0), (0.035, 0.03), (0, 0.06)], 12, (sx * 0.77, 0, 1.985)))
        pan_z = 1.1
        for k in range(3):
            a = math.radians(90 + k * 120)
            parts.append(cylinder("Cord", "carnelian", (sx * 0.75, 0, 1.98), (sx * 0.75 + 0.16 * math.cos(a), 0.16 * math.sin(a), pan_z + 0.03), 0.004, segments=6))
        parts.append(lathe("Pan%d" % sx, "gold", [(0, pan_z - 0.02), (0.12, pan_z - 0.01), (0.18, pan_z + 0.04), (0.17, pan_z + 0.045), (0, pan_z)], 24, (sx * 0.75, 0, 0)))
    # The heart (a vase-shaped heart, as in the papyri) and the feather of Maat.
    parts.append(lathe("Heart", "carnelian", [(0, 0), (0.04, 0.0), (0.06, 0.05), (0.05, 0.09), (0.03, 0.1), (0.035, 0.12), (0, 0.12)], 16, (-0.75, 0, 1.12)))
    feather = tube("Feather", "white", [(0.75, 0, 1.12), (0.76, 0, 1.25), (0.79, 0, 1.36), (0.84, 0, 1.4)], 0.02, [1.4, 1.6, 1.3, 0.6])
    feather.scale = (1, 0.25, 1)
    parts.append(feather)
    # Plumb bob.
    parts.append(cylinder("Plumb", "carnelian", (0.0, -0.05, 2.0), (0.0, -0.05, 1.7), 0.003, segments=6))
    parts.append(sphere("Bob", "gold", (0, -0.05, 1.68), (0.025, 0.025, 0.035)))
    return parts


# ----- Ammit -----

def ammit_parts():
    lion, hippo, croc = "gold", "bronze", "jade"
    parts = [box("Plinth", "basalt", (0, 0, 0.15), (0.7, 1.5, 0.3), 0.02),
             box("PlinthBand", "gold", (0, 0, 0.27), (0.72, 1.52, 0.03))]
    z0 = 0.3
    # Hippopotamus hindquarters (rear, +Y) and legs.
    parts.append(sphere("Hind", hippo, (0, 0.35, z0 + 0.38), (0.24, 0.3, 0.24)))
    for sx in (-1, 1):
        parts.append(cylinder("HindLeg", hippo, (sx * 0.15, 0.4, z0 + 0.3), (sx * 0.15, 0.42, z0), 0.09, 0.08))
        parts.append(cylinder("ForeLeg", lion, (sx * 0.12, -0.25, z0 + 0.45), (sx * 0.12, -0.3, z0), 0.06, 0.045))
        parts.append(sphere("Paw", lion, (sx * 0.12, -0.36, z0 + 0.03), (0.06, 0.09, 0.035)))
    parts.append(tube("Tail", hippo, [(0, 0.62, z0 + 0.42), (0, 0.72, z0 + 0.3), (0.03, 0.72, z0 + 0.12)], 0.025))
    # Lion chest and mane.
    parts.append(sphere("Chest", lion, (0, -0.15, z0 + 0.52), (0.2, 0.28, 0.24)))
    parts.append(sphere("Mane", "carnelian", (0, -0.28, z0 + 0.72), (0.22, 0.16, 0.22)))
    for k in range(10):
        a = math.radians(-90 + k * 20)
        parts.append(sphere("Tuft%d" % k, "lapis" if k % 2 else "carnelian", (0.2 * math.cos(math.radians(k * 36)), -0.28, z0 + 0.72 + 0.2 * math.sin(math.radians(k * 36))), (0.06, 0.05, 0.08)))
    # Crocodile head with open jaws.
    head = (0, -0.42, z0 + 0.82)
    parts.append(sphere("Skull", croc, head, (0.12, 0.14, 0.09)))
    parts.append(box("UpperJaw", croc, (0, -0.68, z0 + 0.84), (0.13, 0.42, 0.05), 0.02))
    lower = box("LowerJaw", croc, (0, -0.66, z0 + 0.74), (0.12, 0.38, 0.04), 0.02)
    lower.rotation_euler = (math.radians(-12), 0, 0)
    parts.append(lower)
    for k in range(8):
        for sx in (-1, 1):
            parts.append(lathe("Tooth", "ivory", [(0, 0), (0.008, 0), (0, -0.025)], 6, (sx * 0.055, -0.52 - k * 0.045, z0 + 0.815)))
    for sx in (-1, 1):
        parts.append(sphere("Eye", "amber", (sx * 0.07, -0.47, z0 + 0.9), (0.025, 0.025, 0.02)))
        parts.append(sphere("Pupil", "obsidian", (sx * 0.075, -0.49, z0 + 0.905), (0.008, 0.008, 0.016)))
    # A striped royal headcloth behind the head, as in the papyri.
    parts.append(sphere("Headcloth", "lapis", (0, -0.36, z0 + 0.86), (0.15, 0.1, 0.12)))
    return parts


# ----- Displays -----

def pedestal(height, top_size, mat="basalt"):
    return [box("Pedestal", mat, (0, 0, height / 2), (top_size, top_size, height), 0.015),
            box("PedestalCap", "gold", (0, 0, height + 0.015), (top_size + 0.06, top_size + 0.06, 0.03)),
            box("PedestalFoot", mat, (0, 0, 0.04), (top_size + 0.1, top_size + 0.1, 0.08), 0.01)]


def build_all():
    export("gold_mask", [join("GoldMask", mask_parts())])
    export("decor_mask", [join("MaskDisplay", pedestal(0.95, 0.5) + mask_parts(0.13, 0.98))])
    export("gold_coffin", [join("GoldCoffin", coffin_parts())])
    export("decor_coffin", [join("CoffinDisplay", [box("Plinth", "basalt", (0, 0, 0.06), (0.8, 0.7, 0.12), 0.02),
                                                   box("PlinthBand", "gold", (0, 0, 0.125), (0.82, 0.72, 0.02))] + coffin_parts(1.9, 0.13))])
    export("canopic_jar", [join("CanopicJar", canopic_parts())])
    export("papyrus_scroll", [join("PapyrusScroll", scroll_parts())])
    export("decor_judgement", [join("Judgement", judgement_parts())])
    export("decor_ammit", [join("Ammit", ammit_parts())])


if __name__ == "__main__":
    bpy.ops.wm.read_factory_settings(use_empty=True)
    build_all()
