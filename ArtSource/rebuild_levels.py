"""Build and compare all six levels. Default operation is a read-only check."""
import argparse
from collections import Counter
from datetime import datetime, timezone
import json
import os
from pathlib import Path
import shutil
import tempfile

import apply_layouts
import grand_halls
import make_levels

SOURCE = Path(__file__).resolve().parent
GAME = SOURCE.parent
RESOURCES = GAME / "Assets" / "Resources"
LIVE = RESOURCES / "Levels"
POTIONS = {1: "west", 2: "east-shrine", 3: "north-shrine", 4: "study", 5: "east-shrine", 6: "hub"}
PUZZLES = (7, 7, 7, 6, 7, 6)


def read(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def validate(level):
    number = level["number"]

    def require(ok, reason):
        if not ok:
            raise ValueError(f"Level {number}: {reason}")

    def ids(section, key):
        keys = [item[key] for item in level[section]]
        require(all(keys) and len(set(keys)) == len(keys), f"missing or duplicate {section}.{key}")
        return set(keys)

    require(number in POTIONS, "invalid number")
    rooms = ids("rooms", "id")
    require(len(rooms) == 16 and {"camp", "gate", "study"} <= rooms, "expected 16 rooms including camp, gate and study")
    require(len(level["exits"]) == 15, "expected 15 exits")
    require(level["word"].strip() and level["riddle"].strip(), "missing riddle or answer")
    hotspots = ids("hotspots", "id")
    flags = ids("puzzles", "flag")
    require(len(flags) == PUZZLES[number-1], "wrong puzzle count")
    items = Counter()
    for room in level["rooms"]:
        require(min(room["height"], room["depth"], room["width"]) > 0, "invalid room size")
        require((RESOURCES / "RoomArt" / (room["art"]+".png")).is_file(), "missing art for "+room["id"])
        items.update(room["items"])
        potions = room["items"].count("healing potion")
        require(potions == int(room["id"] in ("x-vault", "gallery", POTIONS[number])), "potion balance in "+room["id"])
    relics = set(level["relics"])
    require(len(relics) == len(level["relics"]) == 3 and all(items[r] == 1 for r in relics), "each relic must appear once")
    for entry in level["hotspots"] + level["spawns"]:
        require(entry["room"] in rooms, f"unknown room in {entry}")
    for q in level["puzzles"]:
        require(q["hotspot"] in hotspots, "missing puzzle hotspot")
        require(set(q.get("requires", [])) <= flags, "unknown requirement for " + q["flag"])
        if q.get("options") or q.get("answer"):
            require(q.get("answer") and set(q["answer"]) <= set(q.get("options", [])), "invalid choice answer")
    device = next((h for h in level["hotspots"] if h["id"] == "levers"), {})
    lock = next((q for q in level["puzzles"] if q["flag"] == "levers-open"), {})
    require(device.get("kind") == ("mechanism" if number <= 5 else "levers") and
            lock.get("hotspot") == "levers" and len(lock.get("hints", [])) == 3 and
            len(lock.get("answer", [])) == (0 if number <= 5 else 3), "invalid treasury mechanism")
    reachable = {"camp"}
    links = set()
    for e in level["exits"]:
        a, b = e["from"], e["to"]
        require(a in rooms and b in rooms and a != b, f"invalid exit from {a} to {b}")
        require(not e.get("requiresFlag") or e["requiresFlag"] in flags, "unknown exit condition")
        links.add(frozenset((a, b)))
    for trap in level["traps"]:
        if trap.get("room"):
            require(trap["room"] in rooms, "trap without room")
        else:
            require(frozenset((trap["from"], trap["to"])) in links, "trap outside passage")
    for _ in range(len(rooms)):
        for link in links:
            if link & reachable:
                reachable.update(link)
    require(rooms == reachable, "not all rooms are connected to camp")


def build():
    base = [read(SOURCE / "level1_base.json")]
    base.extend(make_levels.build(row) for row in make_levels.load_world()[1:])
    if [level["number"] for level in base] != list(range(1, 7)):
        raise ValueError("Missing or out-of-order levels")
    result = {}
    for data in base:
        number = data["number"]
        apply_layouts.apply(data)
        grand_halls.expand(data)
        # The original text adventure had fixed item locations. The Windows
        # player resolves the second hint against the live pickup instead.
        for puzzle in data["puzzles"]:
            if puzzle["needs"] and "bronze key" not in puzzle["needs"] and not puzzle.get("requires"):
                tool = puzzle["needs"][0]
                reward = next((r for r in data["rooms"] if r.get("keepItems") and tool in r["items"]), None)
                puzzle["hints"][1] = (f"The {tool} is in {reward['name']}." if reward else
                                      f"Look for the {tool} in open rooms and passage alcoves.")
        for room in data["rooms"]:
            if room["id"] in ("gallery", "x-vault", POTIONS[number]):
                room["items"].append("healing potion")
        # Serialise before comparison so JSON arrays have the same representation.
        payload = json.dumps(data, indent=2, ensure_ascii=False, allow_nan=False)
        validate(json.loads(payload))
        result[f"level{number}.json"] = payload
    return result


def compare(generated, live):
    differences = []
    for name, payload in generated.items():
        old = live / name
        if not old.is_file():
            differences.append(name + " missing")
            continue
        a, b = read(old), json.loads(payload)
        different = sorted(k for k in a.keys() | b.keys() if k not in a or k not in b or a[k] != b[k])
        if different:
            differences.append(name + " differs in " + ", ".join(different))
    return differences


def replace(generated, live, builds):
    # All files must have validated, and every original must have been
    # backed up, before replacing the first level. Leave .meta files intact.
    builds.mkdir(parents=True, exist_ok=True)
    stamp = datetime.now(timezone.utc).strftime("%Y%m%d-%H%M%S-")
    backup = Path(tempfile.mkdtemp(dir=builds, prefix="Levels-before-"+stamp))
    for name in generated:
        shutil.copy2(live / name, backup / name)
    print("Original levels saved in", backup)
    with tempfile.TemporaryDirectory(dir=builds, prefix="Level-prepare-") as tmp:
        for name, payload in generated.items():
            (Path(tmp) / name).write_text(payload, encoding="utf-8")
        replaced = []
        try:
            for name in generated:
                os.replace(Path(tmp) / name, live / name)
                replaced.append(name)
            if compare(generated, live):
                raise ValueError("Post-write differences")
        except BaseException:
            for name in reversed(replaced):
                shutil.copy2(backup / name, live / name)
            raise


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    action = parser.add_mutually_exclusive_group()
    action.add_argument("--check", action="store_true", help="Compare with the game, leaving all files intact")
    action.add_argument("--stage", type=Path, help="Write the complete campaign to a new review directory")
    action.add_argument("--apply", action="store_true", help="Back up and install the complete rebuilt campaign")
    args = parser.parse_args()
    generated = build()
    differences = compare(generated, LIVE)
    print("Validated 6 levels, 96 rooms, 90 exits, 40 puzzles, 18 relics and 18 placed healing potions.")
    if args.stage:
        args.stage.mkdir(parents=True, exist_ok=False)
        for name, payload in generated.items():
            (args.stage / name).write_text(payload, encoding="utf-8")
        print("Review in", args.stage)
    if not differences:
        print("All six generated levels match the game.")
        return
    print(*differences, sep="\n")
    if args.apply:
        replace(generated, LIVE, GAME/"Builds")
    elif not args.stage:
        raise SystemExit(1)


if __name__ == "__main__":
    main()
