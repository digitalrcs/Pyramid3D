# grand_halls.py
# Version 2.13: the gate chamber of every level becomes a grand hall, four times the floor of
# the old 14 x 12 m room and much taller, where Anubis waits. Level 6's hall, the last room
# before the end, is grander still. Some halls move a few metres so they keep clear of their
# neighbours (at least 8 m of rock between rooms, for the winding passages).
#
# Run after make_levels.py and apply_layouts.py (it edits level1.json to level6.json in place):
#   python ArtSource/grand_halls.py
# Running it twice does no harm: it sets the sizes and moves from the values given here.

import json
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
LEVELS = os.path.join(ROOT, "Assets", "Resources", "Levels")

SIZE = {n: (28, 24, 16) for n in range(1, 6)}
SIZE[6] = (34, 30, 20)
MOVE = {1: (0, 0), 2: (8, -8), 3: (0, 0), 4: (-6, -4), 5: (6, 6), 6: (0, 0)}

for n in range(1, 7):
    path = os.path.join(LEVELS, "level%d.json" % n)
    with open(path, encoding="utf-8-sig") as f:
        level = json.load(f)
    for room in level["rooms"]:
        if room["id"] != "gate":
            continue
        # "hallBase" keeps the offsets from before 2.13, so the move is never applied twice.
        base = room.get("hallBase") or [room.get("offsetX", 0), room.get("offsetZ", 0)]
        room["hallBase"] = base
        room["width"], room["depth"], room["height"] = SIZE[n]
        room["offsetX"] = base[0] + MOVE[n][0]
        room["offsetZ"] = base[1] + MOVE[n][1]
        print("level %d: gate hall %s x %s x %s m at offset %s, %s" % (n, room["width"], room["depth"], room["height"], room["offsetX"], room["offsetZ"]))
    with open(path, "w", encoding="utf-8") as f:
        json.dump(level, f, indent=2, ensure_ascii=False)
