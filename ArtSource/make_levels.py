# make_levels.py
# Builds Assets/Resources/Levels/level2.json to level6.json from the text
# game's World.cs (room names, descriptions, items, relics, puzzles and
# answers), adding the 3D details: where each puzzle prop stands, how each
# sealed passage looks, choice puzzles, and Mummy placement and strength.
#
#   python ArtSource/make_levels.py
#
# Level 1 is written by hand (level1.json) and is not touched.

import ast
import json
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WORLD = os.path.join(ROOT, "ArtSource", "TextGameReference", "World.cs")
OUT = os.path.join(ROOT, "Assets", "Resources", "Levels")

IDS = ["camp", "hub", "west", "west-shrine", "east", "east-shrine", "gallery", "study", "north-shrine", "gate"]
GRID = {"camp": (0, 0), "hub": (0, 1), "west": (-1, 1), "west-shrine": (-1, 2), "east": (1, 1), "east-shrine": (1, 2),
        "gallery": (0, 3), "study": (-1, 3), "north-shrine": (1, 3), "gate": (0, 4)}
SIZE = {"camp": (14, 12, 7), "hub": (16, 14, 9), "west": (12, 12, 7), "west-shrine": (10, 10, 6), "east": (12, 12, 7),
        "east-shrine": (10, 10, 6), "gallery": (14, 12, 8), "study": (10, 10, 6), "north-shrine": (10, 10, 7), "gate": (14, 12, 9)}

READABLE = {
    "star chart": "The chart marks ORION as the constellation that opens the dome.",
    "lapis tablet": "The archivist's record reads: 'Water may carry away ink, but what is remembered survives. Preserve the words, restore the crossings, and return the offerings to the landing.'",
}

# The 3D details for each level. "puzzles" maps a text-game command to the
# hotspot that performs it, plus optional choice options and answer.
LEVELS_3D = {
    2: {
        "hotspots": [("wheel", "west", "wheel", "w", "Sluice wheel"), ("scales", "east", "scales", "e", "Unbalanced scales"),
                     ("ledge", "gallery", "ledge", "ne", "Broken bridge")],
        "puzzles": {"oil wheel": ("wheel", "Oil the wheel"), "turn wheel": ("wheel", "Turn the wheel"),
                    "place weight": ("scales", "Place the iron weight"), "lay plank": ("ledge", "Lay the cedar plank")},
        "blocks": {"west": ("door", "The flooded stacks are sealed. The sluice works control the water."),
                   "east": ("door", "A gate hangs from the unbalanced scales."),
                   "north": ("chasm", "The bridge is missing its central plank.")},
        "bridge": "plank", "mummies": ["west", "west-shrine", "east-shrine", "gallery", "study", "north-shrine", "gate"],
        "ankhs": ["hub", "east", "study", "gate"], "strength": 1.15,
    },
    3: {
        "hotspots": [("mirror", "west", "mirror", "w", "Tarnished mirror"), ("engine", "east", "engine", "e", "Star engine"),
                     ("dial", "gallery", "dial", "ne", "Mirror dial")],
        "puzzles": {"polish mirror": ("mirror", "Polish the mirror"), "fit cog": ("engine", "Fit the brass cog"),
                    "set orion": ("engine", "Set a constellation", ["Sirius", "Betelgeuse", "Orion", "Rigel"], ["Orion"]),
                    "turn east": ("dial", "Turn the mirror dial", ["North", "East", "South", "West"], ["East"])},
        "blocks": {"west": ("door", "The lunar shrine is shuttered. Its mirror is tarnished."),
                   "east": ("door", "The sapphire dome is closed. The star engine is still."),
                   "north": ("door", "The eastern chamber is dark. The beam does not reach it.")},
        "mummies": ["west", "west-shrine", "east", "east-shrine", "gallery", "study", "north-shrine", "gate"],
        "ankhs": ["hub", "west", "study", "gate", "north-shrine"], "strength": 1.3,
    },
    4: {
        "hotspots": [("bell", "west", "bell", "w", "Bronze bell"), ("reed", "east", "reed", "e", "Reed recess"),
                     ("plate", "gallery", "plate", "ne", "Tuning plate")],
        "puzzles": {"strike sun river moon": ("bell", "Strike a mark on the bell", ["Sun", "River", "Moon"], ["Sun", "River", "Moon"]),
                    "play flute": ("reed", "Play the reed flute"), "sound fork": ("plate", "Sound the tuning fork")},
        "blocks": {"west": ("door", "The mask vault is sealed. The bell above must sound in the right order."),
                   "east": ("door", "The musician's tomb is sealed. Only a reed may answer a reed."),
                   "north": ("chasm", "Nothing but a faint hum spans the ravine. Make the bridge sing before crossing.")},
        "bridge": "light", "mummies": ["west", "west-shrine", "east", "east-shrine", "gallery", "gallery", "study", "north-shrine", "gate"],
        "ankhs": ["hub", "east", "study", "gallery", "gate"], "strength": 1.45,
    },
    5: {
        "hotspots": [("scales", "west", "scales", "w", "Scales of the heart"), ("veil", "east", "veil", "e", "Veiled doorway"),
                     ("serpent", "gallery", "serpent", "e", "Stone serpent")],
        "puzzles": {"place feather": ("scales", "Place the feather"), "reflect name": ("veil", "Hold up the bronze mirror"),
                    "say amen": ("veil", "Speak a name", ["NEMA", "AMEN", "MANE", "MEAN"], ["AMEN"]),
                    "show mirror": ("serpent", "Show the serpent its reflection")},
        "blocks": {"west": ("door", "The jade sanctuary is sealed. The scales must balance first."),
                   "east": ("door", "A stone veil hangs over the crypt. Above it is written NEMA."),
                   "north": ("guard", "A stone serpent blocks the way east. Let the watcher behold itself.")},
        "mummies": ["west", "west-shrine", "east", "east-shrine", "gallery", "gallery", "study", "north-shrine", "gate", "hub"],
        "ankhs": ["hub", "west", "east", "study", "gate", "north-shrine"], "strength": 1.6,
    },
    6: {
        "hotspots": [("scales", "west", "scales", "w", "Scales of eternity"), ("ankh", "east", "ankhmech", "e", "Ankh mechanism"),
                     ("iris", "gallery", "dial", "ne", "Solar iris")],
        "puzzles": {"place cube": ("scales", "Place the stone cube"), "fit rod": ("ankh", "Fit the copper rod"),
                    "turn east": ("iris", "Turn the solar iris", ["North", "East", "South", "West"], ["East"])},
        "blocks": {"west": ("door", "The feather shrine is sealed. The scales want stone."),
                   "east": ("door", "The chamber of ages is sealed. The ankh mechanism lacks a conductor."),
                   "north": ("door", "The solar passage is dark. The iris faces the wrong way.")},
        "mummies": ["west", "west-shrine", "east", "east-shrine", "gallery", "gallery", "study", "north-shrine", "gate", "gate", "hub"],
        "ankhs": ["hub", "west", "east", "study", "gate", "gallery"], "strength": 1.8,
    },
}


def load_world():
    text = open(WORLD, encoding="utf-8").read()
    start = text.index("return [") + len("return ")
    end = text.index("];", start) + 1
    return ast.literal_eval(text[start:end].replace("Make(", "(").replace("new(", "("))


def riddle_from(study_description):
    # The riddle is the quoted sentence in the study's description.
    first = study_description.find(": '")
    last = study_description.rfind("'")
    return study_description[first + 3:last] if 0 <= first < last else ""


def build(level):
    number, name, objective, word, relics, names, descriptions, camp, west, east, study, puzzles = level
    extra = LEVELS_3D[number]
    items = {"camp": camp, "west": west, "west-shrine": [relics[0]], "east": east, "east-shrine": [relics[1]],
             "study": study, "north-shrine": [relics[2]]}
    rooms = []
    for i, room_id in enumerate(IDS):
        w, d, h = SIZE[room_id]
        rooms.append({"id": room_id, "name": names[i], "description": descriptions[i], "art": "room%d" % ((number - 1) * 10 + i + 1),
                      "gridX": GRID[room_id][0], "gridZ": GRID[room_id][1], "width": w, "depth": d, "height": h,
                      "lit": False, "items": items.get(room_id, [])})

    flags = {"west": "west-open", "east": "east-open", "north": "north-open"}
    exits = [{"from": "camp", "direction": "north", "to": "hub"}, {"from": "hub", "direction": "west", "to": "west"},
             {"from": "hub", "direction": "east", "to": "east"}, {"from": "hub", "direction": "north", "to": "gallery"},
             {"from": "gallery", "direction": "west", "to": "study"}, {"from": "gallery", "direction": "north", "to": "gate"}]
    for side, (source, direction, target) in {"west": ("west", "north", "west-shrine"), "east": ("east", "north", "east-shrine"),
                                              "north": ("gallery", "east", "north-shrine")}.items():
        block, text = extra["blocks"][side]
        exits.append({"from": source, "direction": direction, "to": target, "requiresFlag": flags[side], "block": block,
                      "blockedText": text, "bridge": extra.get("bridge", "plank")})

    hotspots = [{"id": "altar", "room": "camp", "kind": "altar", "slot": "w", "label": "Relic altar"}]
    hotspots += [{"id": h, "room": r, "kind": k, "slot": s, "label": l} for h, r, k, s, l in extra["hotspots"]]
    if number < 6:
        hotspots.append({"id": "tablet", "room": "study", "kind": "tablet", "slot": "w", "label": "Inscribed tablet"})
        hotspots.append({"id": "gate", "room": "gate", "kind": "gate", "slot": "n", "label": names[9]})
    else:
        hotspots.append({"id": "tablet", "room": "study", "kind": "archive", "slot": "w", "label": "Divine archive"})
        hotspots.append({"id": "gate", "room": "gate", "kind": "throne", "slot": "c", "label": "Throne of the gods"})
        for n in range(1, 6):
            hotspots.append({"id": "niche%d" % n, "room": "gate", "kind": "niche", "slot": "n", "label": "Niche %d" % n})

    puzzle_list = []
    for room, command, needs, requires, flag, response, hints in puzzles:
        spec = extra["puzzles"][command]
        entry = {"hotspot": spec[0], "action": spec[1], "needs": needs, "requires": requires, "flag": flag,
                 "response": response, "hints": hints, "command": command}
        if len(spec) > 2:
            entry["options"], entry["answer"] = spec[2], spec[3]
        puzzle_list.append(entry)

    spawns = [{"kind": "mummy", "room": r} for r in extra["mummies"]] + [{"kind": "ankh", "room": r} for r in extra["ankhs"]]
    readables = [{"item": item, "text": text} for item, text in READABLE.items() if item in sum(items.values(), [])]
    return {"number": number, "name": name, "objective": objective, "word": word, "riddle": riddle_from(descriptions[7]),
            "relics": relics, "mummyStrength": extra["strength"], "rooms": rooms, "exits": exits, "hotspots": hotspots,
            "puzzles": puzzle_list, "spawns": spawns, "readables": readables}


if __name__ == "__main__":
    for level in load_world()[1:]:
        data = build(level)
        path = os.path.join(OUT, "level%d.json" % data["number"])
        with open(path, "w", encoding="utf-8") as file:
            json.dump(data, file, indent=2)
        print("Wrote", path, "-", data["name"], "- riddle:", data["riddle"])
