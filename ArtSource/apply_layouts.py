# apply_layouts.py
# Version 1.7: gives every level its own floor plan, instead of the same "H"
# of rooms. Rooms stand on diagonals and at different heights (the passages
# between them become stairways), some walls have two doorways, and the new
# enemies join the levels one kind at a time.
#
# Run after make_levels.py (it edits level1.json to level6.json in place):
#
#   python ArtSource/make_levels.py
#   python ArtSource/apply_layouts.py
#
# Positions are in metres (x east, z north) and floor heights in metres.
# Exits list: from, side of "from" room, to, side of "to" room. Trapped
# passages must join doorways that face each other at the same height (the
# game builds those straight); sealed passages start straight and then wind.

import json
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LEVELS = os.path.join(ROOT, "Assets", "Resources", "Levels")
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
                  "gallery>gate": ("north", "south"), "gallery>north-shrine": ("north", "south")},
        "new": {"priest": ["gallery", "east"], "wraith": ["north-shrine"], "scorpion": ["hub"], "bats": ["west-shrine"]}},
}


def apply(number):
    path = os.path.join(LEVELS, "level%d.json" % number)
    data = json.load(open(path, encoding="utf-8"))
    layout = LAYOUTS[number]
    for room in data["rooms"]:
        x, z, floor = layout["rooms"][room["id"]]
        room["gridX"], room["gridZ"] = round(x / CELL), round(z / CELL)
        room["offsetX"], room["offsetZ"] = x - room["gridX"] * CELL, z - room["gridZ"] * CELL
        room["floor"] = floor
    for exit in data["exits"]:
        key = exit["from"] + ">" + exit["to"]
        exit["direction"], exit["toSide"] = layout["sides"][key]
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
    with open(path, "w", encoding="utf-8") as file:
        json.dump(data, file, indent=2)
    print("Level", number, "laid out:", len(data["rooms"]), "rooms,", len(spawns), "spawns")


if __name__ == "__main__":
    for n in LAYOUTS:
        apply(n)
