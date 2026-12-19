# make_levels.py
# Builds Assets/Resources/Levels/level2.json to level6.json from the text
# game's World.cs (room names, descriptions, items, relics, puzzles and
# answers), adding the 3D details: where each puzzle prop stands, how each
# sealed passage looks, choice puzzles, and Mummy placement and strength.
# The hand-authored opening level is in level1_base.json. Run this script or
# rebuild_levels.py to check the complete campaign without changing live data.

import ast
import os

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
WORLD = os.path.join(ROOT, "ArtSource", "TextGameReference", "World.cs")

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
# hotspot and action. Choice puzzles add options and an answer. Tool puzzles
# also supply a visible clue and a final hint for the 3D interaction.
LEVELS_3D = {
    2: {
        "hotspots": [("wheel", "west", "wheel", "w", "Sluice wheel"), ("scales", "east", "scales", "e", "Unbalanced scales"),
                     ("ledge", "gallery", "ledge", "ne", "Broken bridge")],
        "puzzles": {"oil wheel": ("wheel", "Free the rusted wheel",
                        ["Oil the rim", "Oil the axle", "Oil the handle"], ["Oil the axle"],
                        "Only the central axle is rusted. Oil must reach the bearing.",
                        "Oil the axle before turning the wheel."),
                    "turn wheel": ("wheel", "Turn the wheel"),
                    "place weight": ("scales", "Place the iron weight"),
                    "lay plank": ("ledge", "Span the gap with cedar",
                        ["Lower board", "Line up slots", "Slide across"], ["Line up slots", "Slide across", "Lower board"],
                        "The board must slide out level before its ends can rest in the slots.",
                        "Line up the slots, slide the board across, then lower it into place.")},
        "blocks": {"west": ("door", "The flooded stacks are sealed. The sluice works control the water."),
                   "east": ("door", "A gate hangs from the unbalanced scales."),
                   "north": ("chasm", "The bridge is missing its central plank.")},
        "bridge": "plank", "mummies": ["west", "west-shrine", "east-shrine", "gallery", "study", "north-shrine", "gate"],
        "ankhs": ["hub", "east", "study", "gate"], "strength": 1.15,
    },
    3: {
        "hotspots": [("mirror", "west", "mirror", "w", "Tarnished mirror"), ("engine", "east", "engine", "e", "Star engine"),
                     ("dial", "gallery", "dial", "ne", "Mirror dial")],
        "puzzles": {"polish mirror": ("mirror", "Polish the mirror"),
                    "fit cog": ("engine", "Engage the brass cog",
                        ["Engage teeth", "Align marks", "Turn crank"], ["Align marks", "Engage teeth"],
                        "The marks on the two wheels must meet before the teeth can mesh.",
                        "Align the marks and engage the teeth of the brass cog."),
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
                    "play flute": ("reed", "Echo the reed door",
                        ["High note", "Low note", "Middle note"], ["Low note", "High note", "Low note"],
                        "The reed carving rises from the water to the sun, then returns to the water.",
                        "Play low, high, then low on the reed flute."),
                    "sound fork": ("plate", "Make the bridge sing",
                        ["Touch plate", "Mute fork", "Strike fork"], ["Strike fork", "Touch plate"],
                        "Strike the fork, then let the stone carry its vibration.",
                        "Strike the tuning fork, then touch its stem to the plate beside the shaft.")},
        "blocks": {"west": ("door", "The mask vault is sealed. The bell above must sound in the right order."),
                   "east": ("door", "The musician's tomb is sealed. Only a reed may answer a reed."),
                   "north": ("chasm", "Nothing but a faint hum spans the ravine. Make the bridge sing before crossing.")},
        "bridge": "light", "mummies": ["west", "west-shrine", "east", "east-shrine", "gallery", "study", "north-shrine", "gate"],
        "ankhs": ["hub", "east", "study", "gallery", "gate"], "strength": 1.45,
    },
    5: {
        "hotspots": [("scales", "west", "scales", "w", "Scales of the heart"), ("veil", "east", "veil", "e", "Veiled doorway"),
                     ("serpent", "gallery", "serpent", "e", "Cobra guardian")],
        "puzzles": {"place feather": ("scales", "Place the feather"), "reflect name": ("veil", "Hold up the bronze mirror"),
                    "say amen": ("veil", "Speak a name", ["NEMA", "AMEN", "MANE", "MEAN"], ["AMEN"]),
                    "show mirror": ("serpent", "Turn the bronze mirror",
                        ["Face the sun", "Face the floor", "Face the eyes"], ["Face the eyes"],
                        "The inscription reads “Let the watcher behold itself.”",
                        "Turn the bronze mirror towards the serpent’s eyes.")},
        "blocks": {"west": ("door", "The jade sanctuary is sealed. The scales must balance first."),
                   "east": ("door", "A stone veil hangs over the crypt. Above it is written NEMA."),
                   "north": ("guard", "A cobra guards the passage. Let the watcher behold itself.")},
        "mummies": ["west", "west-shrine", "east", "east-shrine", "gallery", "study", "north-shrine", "gate", "hub"],
        "ankhs": ["hub", "west", "east", "study", "gate", "north-shrine"], "strength": 1.6,
    },
    6: {
        "hotspots": [("scales", "west", "scales", "w", "Scales of eternity"), ("ankh", "east", "ankhmech", "e", "Ankh mechanism"),
                     ("iris", "gallery", "dial", "ne", "Solar iris")],
        "puzzles": {"place cube": ("scales", "Place the stone cube"),
                    "fit rod": ("ankh", "Connect the ankh",
                        ["Close clasp", "Join contacts", "Touch stone"], ["Join contacts", "Close clasp"],
                        "The copper must touch both gold contacts before the circuit closes.",
                        "Join both contacts with the rod, then close the clasp."),
                    "turn east": ("iris", "Turn the solar iris", ["North", "East", "South", "West"], ["East"])},
        "blocks": {"west": ("door", "The feather shrine is sealed. The scales want stone."),
                   "east": ("door", "The chamber of ages is sealed. The ankh mechanism lacks a conductor."),
                   "north": ("door", "The solar passage is dark. The iris faces the wrong way.")},
        "mummies": ["west", "west-shrine", "east", "east-shrine", "gallery", "study", "north-shrine", "gate", "gate", "hub"],
        "ankhs": ["hub", "west", "east", "study", "gate", "gallery"], "strength": 1.8,
    },
}


# Version 1.1: weapons and supplies, extra enemies and traps for each level.
COMBAT = {
    2: {"items": {"hub": ["shotgun"]},
        "guardians": ["gallery", "east-shrine"], "scarabs": ["west"],
        "traps": [("spikes", "hub"), ("darts", "camp", "hub"), ("floor", "gallery", "study")]},
    3: {"items": {"study": ["bow", "arrows"]},
        "guardians": ["gallery", "north-shrine"], "scarabs": ["west-shrine", "study"],
        "traps": [("firejet", "hub"), ("spikes", "gallery"), ("boulder", "hub", "gallery"), ("darts", "gallery", "gate")]},
    4: {"items": {"hub": ["war axe"], "camp": ["arrows"], "study": ["fire flasks"]},
        "guardians": ["west-shrine", "gallery", "gate"], "scarabs": ["east", "north-shrine"],
        "traps": [("floor", "hub", "west"), ("firejet", "east"), ("spikes", "study"), ("darts", "gallery", "study"), ("boulder", "hub", "gallery")]},
    5: {"items": {"hub": ["fire flasks"], "camp": ["arrows"]},
        "guardians": ["gallery", "study", "east-shrine"], "scarabs": ["west", "north-shrine", "hub"],
        "traps": [("spikes", "hub"), ("firejet", "west"), ("floor", "hub", "east"), ("boulder", "hub", "gallery"), ("darts", "camp", "hub")]},
    6: {"items": {"camp": ["arrows", "fire flasks"]},
        "guardians": ["west", "east", "gallery", "north-shrine"], "scarabs": ["west-shrine", "east-shrine", "study"],
        "traps": [("spikes", "hub"), ("firejet", "gallery"), ("floor", "hub", "west"), ("darts", "gallery", "study"), ("boulder", "hub", "gallery")]},
}


# Rooms held by skeleton warriors instead of Mummies (the two never share a room).
SKELETONS = {2: ["east", "study"], 3: ["west", "study"], 4: ["hub", "west"], 5: ["east", "study"], 6: ["hub", "west-shrine", "study"]}


def load_world():
    with open(WORLD, encoding="utf-8") as source:
        text = source.read()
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
        description = descriptions[i]
        if number == 5 and room_id == "gallery":
            description = "A cobra spreads her hood in the doorway. Her eyes follow you. The wall reads 'Let the watcher behold itself.'"
        if number == 5 and room_id == "north-shrine":
            description = "The serpent has slipped away. A crown-shaped offering plinth stands beyond her guard post."
        rooms.append({"id": room_id, "name": names[i], "description": description, "art": "room%d" % ((number - 1) * 10 + i + 1),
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
        if spec[0] == "serpent":
            response = "The cobra sees her reflection, lowers her hood and slips into a crack in the wall."
        entry = {"hotspot": spec[0], "action": spec[1], "needs": needs, "requires": requires, "flag": flag,
                 "response": response, "hints": hints, "command": command}
        if len(spec) > 2:
            entry["options"], entry["answer"] = spec[2], spec[3]
        if len(spec) == 6:
            entry["cue"] = spec[4]
            entry["hints"] = [*hints[:-1], spec[5]]
        puzzle_list.append(entry)

    combat = COMBAT[number]
    for room in rooms:
        room["items"] = room["items"] + combat["items"].get(room["id"], [])
    bone_rooms = SKELETONS[number]
    spawns = [{"kind": "mummy", "room": r} for r in extra["mummies"] if r not in bone_rooms] + [{"kind": "ankh", "room": r} for r in extra["ankhs"]]
    spawns += [{"kind": "guardian", "room": r} for r in combat["guardians"] if r not in bone_rooms]
    spawns += [{"kind": "skeletons", "room": r} for r in bone_rooms]
    spawns += [{"kind": "scarabs", "room": r} for r in combat["scarabs"]]
    spawns.append({"kind": "boss", "room": "gate"})
    traps = []
    for trap in combat["traps"]:
        traps.append({"kind": trap[0], "room": trap[1]} if len(trap) == 2 else {"kind": trap[0], "from": trap[1], "to": trap[2]})
    readables = [{"item": item, "text": text} for item, text in READABLE.items() if item in sum(items.values(), [])]
    return {"number": number, "name": name, "objective": objective, "word": word, "riddle": riddle_from(descriptions[7]),
            "relics": relics, "mummyStrength": extra["strength"], "rooms": rooms, "exits": exits, "hotspots": hotspots,
            "puzzles": puzzle_list, "spawns": spawns, "readables": readables, "traps": traps}


if __name__ == "__main__":
    from rebuild_levels import main
    main()
