# apply_layouts.py
# Version 1.7: gives every level its own floor plan, instead of the same "H"
# of rooms. Rooms stand on diagonals and at different heights (the passages
# between them become stairways), some walls have two doorways, and the new
# enemies join the levels one kind at a time.
#
# Imported by rebuild_levels.py. Running this file checks the whole campaign.
#
# Positions are in metres (x east, z north) and floor heights in metres.
# Exits list: from, side of "from" room, to, side of "to" room. Trapped
# passages must join doorways that face each other at the same height (the
# game builds those straight); sealed passages start straight and then wind.

import json
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
CELL = 26

STANDARD_EXITS = ["camp>hub", "hub>west", "hub>east", "hub>gallery", "west>west-shrine", "east>east-shrine",
                  "gallery>study", "gallery>gate", "gallery>north-shrine"]

LAYOUTS = {
    1: {"rooms": {"camp": (0, 0, 0), "hub": (0, 28, 0), "west": (-30, 40, 0), "west-shrine": (-30, 76, 0), "east": (28, 20, 0),
                  "east-shrine": (30, 56, 0), "gallery": (0, 62, 0), "study": (-32, 96, 0), "gate": (4, 98, 2.4), "north-shrine": (36, 86, 0)},
        "sides": {"camp>hub": ("north", "south"), "hub>west": ("west", "south"), "hub>east": ("east", "west"), "hub>gallery": ("north", "south"),
                  "west>west-shrine": ("north", "south"), "east>east-shrine": ("north", "south"), "gallery>study": ("west", "south"),
                  "gallery>gate": ("north", "south"), "gallery>north-shrine": ("east", "west")},
        "new": {}},
    2: {"rooms": {"camp": (0, 0, 0), "hub": (0, 30, 0), "west": (-30, 18, -2.4), "west-shrine": (-46, 50, -2.4), "east": (34, 52, 0),
                  "east-shrine": (38, 92, 2.4), "gallery": (0, 66, 0), "study": (-30, 66, 0), "gate": (-2, 100, 0), "north-shrine": (20, 118, 0)},
        "sides": {"camp>hub": ("north", "south"), "hub>west": ("west", "east"), "hub>east": ("north", "south"), "hub>gallery": ("north", "south"),
                  "west>west-shrine": ("north", "south"), "east>east-shrine": ("north", "south"), "gallery>study": ("west", "east"),
                  "gallery>gate": ("north", "south"), "gallery>north-shrine": ("east", "south")},
        "new": {"cobras": ["gallery", "west-shrine"]}},
    3: {"rooms": {"camp": (-6, 0, 0), "hub": (0, 30, 0), "west": (-34, 30, 2.4), "west-shrine": (-34, 64, 2.4), "east": (30, 12, -2.4),
                  "east-shrine": (34, 50, -2.4), "gallery": (0, 64, 0), "study": (-30, 96, 0), "gate": (0, 96, 0), "north-shrine": (42, 84, 0)},
        "sides": {"camp>hub": ("north", "south"), "hub>west": ("west", "east"), "hub>east": ("east", "west"), "hub>gallery": ("north", "south"),
                  "west>west-shrine": ("north", "south"), "east>east-shrine": ("north", "south"), "gallery>study": ("west", "south"),
                  "gallery>gate": ("north", "south"), "gallery>north-shrine": ("east", "west")},
        "new": {"bats": ["east", "west-shrine"], "cobras": ["north-shrine"]}},
    4: {"rooms": {"camp": (8, 0, 0), "hub": (0, 30, 0), "west": (-30, 30, 0), "west-shrine": (-56, 56, -2.4), "east": (30, 44, 2.4),
                  "east-shrine": (36, 80, 2.4), "gallery": (0, 64, 0), "study": (-30, 64, 0), "gate": (10, 98, -2.4), "north-shrine": (50, 66, 0)},
        "sides": {"camp>hub": ("north", "south"), "hub>west": ("west", "east"), "hub>east": ("east", "south"), "hub>gallery": ("north", "south"),
                  "west>west-shrine": ("north", "south"), "east>east-shrine": ("north", "south"), "gallery>study": ("west", "east"),
                  "gallery>gate": ("north", "west"), "gallery>north-shrine": ("east", "west")},
        "new": {"scorpion": ["east", "study"], "bats": ["gallery"], "cobras": ["west"]}},
    5: {"rooms": {"camp": (0, 0, 0), "hub": (0, 30, 0), "west": (-30, 46, 2.4), "west-shrine": (-40, 84, 2.4), "east": (30, 30, 0),
                  "east-shrine": (40, 66, 0), "gallery": (0, 64, 0), "study": (-28, 104, 0), "gate": (-4, 100, 0), "north-shrine": (40, 96, 0)},
        "sides": {"camp>hub": ("north", "south"), "hub>west": ("west", "south"), "hub>east": ("east", "west"), "hub>gallery": ("north", "south"),
                  "west>west-shrine": ("north", "south"), "east>east-shrine": ("north", "south"), "gallery>study": ("west", "south"),
                  "gallery>gate": ("north", "south"), "gallery>north-shrine": ("east", "west")},
        "new": {"wraith": ["west", "gallery"], "scorpion": ["east-shrine"], "bats": ["study"]}},
    6: {"rooms": {"camp": (0, 0, 0), "hub": (0, 30, 0), "west": (-30, 30, 0), "west-shrine": (-56, 50, -2.4), "east": (32, 12, 2.4),
                  "east-shrine": (40, 46, 2.4), "gallery": (0, 64, 0), "study": (-30, 64, 0), "gate": (0, 98, 2.4), "north-shrine": (34, 96, 0)},
        "sides": {"camp>hub": ("north", "south"), "hub>west": ("west", "east"), "hub>east": ("east", "west"), "hub>gallery": ("north", "south"),
                  "west>west-shrine": ("north", "south"), "east>east-shrine": ("north", "south"), "gallery>study": ("west", "east"),
                  "gallery>gate": ("north", "south"), "gallery>north-shrine": ("east", "south")},
        "new": {"priest": ["gallery", "east"], "wraith": ["north-shrine"], "scorpion": ["hub"], "bats": ["west-shrine"]}},
}


# ----- Version 2.4: six more rooms on every level, with new ways to open them -----
#   x-store     a store room crowded with breakable jars (open)
#   x-levers    the mechanism chamber (open)
#   x-treasury  behind the mechanism hall's sealed door; holds one of the level's puzzle tools
#   x-guard     a guard post; its tomb guardian carries the bronze key
#   x-vault     opened with that key at the keyhole in the guard post
#   x-chamber   odd levels: a stone weight on the plate in the gallery opens it;
#               even levels: turn the sun mirror in the gallery the right way.
# Rooms are placed automatically clear of everything else; text comes from
# ArtSource/extra_rooms.json (written with help from a local language model, checked by hand).

EXTRA = [  # id, role index, parent, width, depth, height, sealed by
    ("x-store", 0, "hub", 12, 10, 6, None),
    ("x-levers", 1, "west", 12, 12, 7, None),
    ("x-treasury", 2, "x-levers", 10, 10, 6, "levers-open"),
    ("x-guard", 3, "east", 12, 12, 7, None),
    ("x-vault", 4, "x-guard", 10, 10, 6, "vault-open"),
    ("x-chamber", 5, "gallery", 10, 10, 7, "chamber-open"),
]


def rect_gap(a, b):
    """Gap in metres between two room rectangles (x, z, w, d) including walls; negative when overlapping."""
    gx = abs(a[0] - b[0]) - (a[2] + b[2]) / 2 - 2
    gz = abs(a[1] - b[1]) - (a[3] + b[3]) / 2 - 2
    return max(gx, gz)


def segments_cross(p1, p2, p3, p4):
    def side(a, b, c): return (b[0] - a[0]) * (c[1] - a[1]) - (b[1] - a[1]) * (c[0] - a[0])
    d1, d2, d3, d4 = side(p3, p4, p1), side(p3, p4, p2), side(p1, p2, p3), side(p1, p2, p4)
    return (d1 > 0) != (d2 > 0) and (d3 > 0) != (d4 > 0)


def line_hits_rect(a, b, r, pad=3):
    # Samples the straight line from a to b against a room rectangle grown by pad metres.
    for i in range(1, 40):
        t = i / 40
        x, z = a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t
        if abs(x - r[0]) < r[2] / 2 + pad and abs(z - r[1]) < r[3] / 2 + pad: return True
    return False


def clear_path(rooms, links, parent, cand):
    a = rooms[parent][:2]
    for rid, r in rooms.items():
        if rid != parent and line_hits_rect(a, cand[:2], r): return False
    for f, t in links:
        if parent in (f, t): continue
        if segments_cross(a, cand[:2], rooms[f][:2], rooms[t][:2]): return False
    return True


def place_extra(rooms, parent, w, d, avoid, links=(), used=()):
    import math
    px, pz = rooms[parent][0], rooms[parent][1]
    cx = sum(r[0] for r in rooms.values()) / len(rooms)
    cz = sum(r[1] for r in rooms.values()) / len(rooms)
    out = math.atan2(pz - cz, px - cx)       # Prefer the side away from the middle of the level.
    best = None
    for gap, free_wall in ((12, True), (10, True), (12, False), (10, False), (8, False)):
        for dist in (30, 34, 38, 44, 50, 58, 66, 76):
            for k in range(24):
                for sign in (1, -1):
                    a = out + sign * k * math.pi / 12
                    x, z = round(px + math.cos(a) * dist), round(pz + math.sin(a) * dist)
                    cand = (x, z, w, d)
                    if all(rect_gap(cand, r) >= gap for r in rooms.values()) and all(rect_gap(cand, r) >= 4 for r in avoid) and clear_path(rooms, links, parent, cand) and (not free_wall or sides_between(rooms[parent], cand)[0] not in used):
                        return x, z
    raise SystemExit("No room for an extra room next to " + parent)


OPPOSITE = {"north": "south", "south": "north", "east": "west", "west": "east"}


def sides_between(a, b):
    dx, dz = b[0] - a[0], b[1] - a[1]
    if abs(dx) >= abs(dz):
        return ("east", "west") if dx > 0 else ("west", "east")
    return ("north", "south") if dz > 0 else ("south", "north")


def add_extras(data, number):
    with open(os.path.join(ROOT, "ArtSource", "extra_rooms.json"), encoding="utf-8") as source:
        texts = {entry["level"]: entry for entry in json.load(source)["levels"]}
    text = texts[number]
    # Undo an earlier run (put a moved tool back first).
    for room in data["rooms"]:
        if room["id"] == "x-treasury" and room.get("movedFrom"):
            for r in data["rooms"]:
                if r["id"] == room["movedFrom"]:
                    r["items"] = r["items"] + [i for i in room["items"] if i == room.get("movedTool")]
    data["rooms"] = [r for r in data["rooms"] if not r["id"].startswith("x-")]
    for r in data["rooms"]:
        r["items"] = [i for i in r["items"] if i != "stone weight"]
    data["exits"] = [e for e in data["exits"] if not e["to"].startswith("x-")]
    data["hotspots"] = [h for h in data["hotspots"] if h["id"] not in ("levers", "keyhole", "weightplate", "sunmirror")]
    data["puzzles"] = [p for p in data["puzzles"] if p["flag"] not in ("levers-open", "vault-open", "chamber-open")]
    data["spawns"] = [s for s in data["spawns"] if not s["room"].startswith("x-")]

    rooms = {r["id"]: (r["gridX"] * CELL + r.get("offsetX", 0), r["gridZ"] * CELL + r.get("offsetZ", 0), r["width"], r["depth"]) for r in data["rooms"]}
    floors = {r["id"]: r.get("floor", 0) for r in data["rooms"]}
    # Keep clear of the stair to the portal behind the gate (north of the gate room) and of the sealed stubs.
    g = rooms["gate"]
    avoid = [(g[0], g[1] + g[3] / 2 + 12, 12, 24)]
    arts = [r["art"] for r in data["rooms"]]
    sealed_targets = {e["to"] for e in data["exits"] if e.get("requiresFlag")}
    for index, (rid, role, parent, w, d, h, flag) in enumerate(EXTRA):
        links = [(e["from"], e["to"]) for e in data["exits"] if e["from"] in rooms and e["to"] in rooms]
        if rid == "x-chamber":
            # The sealed chamber joins the gallery if a gallery wall is free, otherwise another
            # open room with a free wall (the plate or mirror in the gallery still opens it).
            def walls_used(room_id):
                return {e["direction"] for e in data["exits"] if e["from"] == room_id} | {e.get("toSide") or OPPOSITE[e["direction"]] for e in data["exits"] if e["to"] == room_id}
            options = [r["id"] for r in data["rooms"] if r["id"] not in sealed_targets and not r["id"].startswith("x-") and r["id"] not in ("camp", "hub", "gate")]
            options.sort(key=lambda r: (len(walls_used(r)) >= 4, r != "gallery", len(walls_used(r)), abs(rooms[r][0] - rooms["gallery"][0]) + abs(rooms[r][1] - rooms["gallery"][1])))
            parent = options[0]
        used = {e["direction"] for e in data["exits"] if e["from"] == parent} | {e.get("toSide") or OPPOSITE[e["direction"]] for e in data["exits"] if e["to"] == parent}
        x, z = place_extra(rooms, parent, w, d, avoid, links, used)
        rooms[rid] = (x, z, w, d)
        info = text["rooms"][role]
        gx, gz = round(x / CELL), round(z / CELL)
        data["rooms"].append({"id": rid, "name": info["name"], "description": info["description"], "art": arts[(index * 3 + number) % len(arts)],
                              "gridX": gx, "gridZ": gz, "offsetX": x - gx * CELL, "offsetZ": z - gz * CELL, "floor": floors[parent],
                              "width": w, "depth": d, "height": h, "lit": False, "items": []})
        floors[rid] = floors[parent]
        side, to_side = sides_between(rooms[parent], rooms[rid])
        # Use a wall of the parent room that has no doorway yet, if the room lies that way.
        used = {e["direction"] for e in data["exits"] if e["from"] == parent} | {e.get("toSide") or OPPOSITE[e["direction"]] for e in data["exits"] if e["to"] == parent}
        if side in used:
            dx, dz = rooms[rid][0] - rooms[parent][0], rooms[rid][1] - rooms[parent][1]
            other = (("east", "west") if dx > 0 else ("west", "east")) if abs(dx) < abs(dz) else (("north", "south") if dz > 0 else ("south", "north"))
            if other[0] not in used: side, to_side = other
            # Some hub walls have two doors. Layout.cs separates them in the game.
        exit = {"from": parent, "direction": side, "to": rid, "toSide": to_side}
        if flag:
            exit.update({"requiresFlag": flag, "block": "door",
                         "blockedText": {"levers-open": "A stone door with no handle. Three bronze levers stand in the hall.",
                                         "vault-open": "A heavy door with a bronze keyhole. The guard post's tomb guardian carries the key.",
                                         "chamber-open": "A sealed door. Something in the gallery must open it."}[flag]})
        data["exits"].append(exit)

    room = {r["id"]: r for r in data["rooms"]}
    # Keep the same room and flag IDs so older expeditions retain opened doors.
    if "mechanism" in text:
        title = room["x-levers"]["name"]
        device = text["mechanism"]
        door = next(e for e in data["exits"] if e["to"] == "x-treasury")
        door["blockedText"] = f"The stone bolts are held by {title}. Study the mechanism in the adjoining hall."
        data["hotspots"].append({"id": "levers", "room": "x-levers", "kind": "mechanism", "slot": "c", "label": title})
        data["puzzles"].append({"hotspot": "levers", "action": device["action"], "needs": [], "requires": [], "flag": "levers-open",
                                "response": "The bolts slide back. The treasury passage opens to the left of the mechanism.",
                                "hints": device["hints"], "options": [], "answer": []})
    else:
        # The final hall still teaches the gods' lever verse.
        order = [o.capitalize() + " lever" for o in text["order"]]
        data["hotspots"].append({"id": "levers", "room": "x-levers", "kind": "levers", "slot": "c", "label": "Three bronze levers"})
        data["puzzles"].append({"hotspot": "levers", "action": "Pull a lever", "needs": [], "requires": [], "flag": "levers-open",
                                "response": "The last lever thuds home. Behind you a stone door grinds open.",
                                "hints": ["The scratched verse in the lever hall gives the order.", "Read the hall's description again: it names the levers in order.",
                                          "Pull the " + ", then the ".join(o.lower() for o in order) + "."],
                                "options": ["West lever", "Middle lever", "East lever"], "answer": order})
    # The guard post: the key is carried by its guardian; the keyhole opens the vault.
    data["hotspots"].append({"id": "keyhole", "room": "x-guard", "kind": "keyhole", "slot": "c", "label": "Bronze keyhole"})
    data["puzzles"].append({"hotspot": "keyhole", "action": "Turn the bronze key", "needs": ["bronze key"], "requires": [], "flag": "vault-open",
                            "response": "The bronze key turns with a heavy clunk, and the vault door sinks into the floor.",
                            "hints": ["The tomb guardian of the guard post carries a key.", "Defeat the guardian and take the bronze key it drops.",
                                      "Carry the bronze key to the keyhole in the guard post."]})
    # The gallery: a weight plate (odd levels) or a sun mirror (even levels) opens the last chamber.
    if number % 2 == 1:
        data["hotspots"].append({"id": "weightplate", "room": "gallery", "kind": "weightplate", "slot": "sw", "label": "Pressure plate"})
        data["puzzles"].append({"hotspot": "weightplate", "action": "Set the stone weight on the plate", "needs": ["stone weight"], "requires": [], "flag": "chamber-open",
                                "response": "The plate sinks under the stone weight. A sealed door nearby slides open.",
                                "hints": ["A pressure plate needs something heavy.", "A stone weight lies somewhere on this level.", "Carry the stone weight to the plate in the gallery."]})
        data["rooms"][[r["id"] for r in data["rooms"]].index("x-store")]["items"].append("stone weight")
    else:
        direction = text["direction"].capitalize()
        data["hotspots"].append({"id": "sunmirror", "room": "gallery", "kind": "sunmirror", "slot": "sw", "label": "Sun mirror"})
        data["puzzles"].append({"hotspot": "sunmirror", "action": "Turn the sun mirror", "needs": [], "requires": [], "flag": "chamber-open",
                                "response": "Sunlight strikes the gilded lotus overhead. The gallery fills with light and the sealed door slides open.",
                                "hints": ["The sun chamber's door wants light from a certain direction.", "The words on the chamber door say which way.",
                                          "Turn the mirror to face " + direction.lower() + "."],
                                "options": ["North", "East", "South", "West"], "answer": [direction]})
        # The clue: written on the sealed door.
        for e in data["exits"]:
            if e["to"] == "x-chamber": e["blockedText"] = "A sealed door. Words in gold: 'Turn the sun's eye to the " + direction.lower() + ", and I will open.' A mirror stands in the gallery."

    # One puzzle tool now waits in the treasury, so the mechanism must be solved.
    moved = None
    for puzzle in data["puzzles"]:
        for need in puzzle["needs"]:
            if need in ("lamp", "bronze key", "stone weight"): continue
            for r in data["rooms"]:
                if need in r["items"] and r["id"] not in sealed_targets and not r["id"].startswith("x-"):
                    moved = (need, r["id"]); break
            if moved: break
        if moved: break
    if moved:
        room[moved[1]]["items"].remove(moved[0])
        room["x-treasury"]["items"].append(moved[0])
        room["x-treasury"]["movedFrom"], room["x-treasury"]["movedTool"] = moved[1], moved[0]
        room["x-treasury"]["keepItems"] = True
    room["x-vault"]["items"].append("magic armor" if number % 2 == 1 else "fire flasks")
    room["x-chamber"]["items"].append("arrows")
    for rid in ("x-treasury", "x-vault", "x-chamber"): room[rid]["keepItems"] = True

    # Who lives there.
    newest = {2: "cobras", 3: "bats", 4: "scorpion", 5: "wraith", 6: "priest"}.get(number, "mummy")
    data["spawns"] += [{"kind": "scarabs", "room": "x-store"}, {"kind": "skeletons", "room": "x-levers"},
                       {"kind": "keyguard", "room": "x-guard"}, {"kind": "mummy", "room": "x-vault"},
                       {"kind": newest, "room": "x-chamber"}, {"kind": "ankh", "room": "x-treasury"}]


def apply(data):
    number = data["number"]
    layout = LAYOUTS[number]
    for room in data["rooms"]:
        if room["id"] not in layout["rooms"]: continue
        x, z, floor = layout["rooms"][room["id"]]
        room["gridX"], room["gridZ"] = round(x / CELL), round(z / CELL)
        room["offsetX"], room["offsetZ"] = x - room["gridX"] * CELL, z - room["gridZ"] * CELL
        room["floor"] = floor
    for exit in data["exits"]:
        key = exit["from"] + ">" + exit["to"]
        if key in layout["sides"]: exit["direction"], exit["toSide"] = layout["sides"][key]
    # New enemies replace a Mummy in the same room where there is one, so levels do not get more crowded.
    spawns = [s for s in data["spawns"] if s["kind"] not in ("cobras", "bats", "scorpion", "wraith", "priest")]
    for kind, rooms in layout["new"].items():
        for room in rooms:
            for s in spawns:
                if s["kind"] == "mummy" and s["room"] == room:
                    spawns.remove(s)
                    break
            spawns.append({"kind": kind, "room": room})
    data["spawns"] = spawns
    add_extras(data, number)


if __name__ == "__main__":
    from rebuild_levels import main
    main()
