"""Check campaign dependencies and inventory order, independently of Unity's playtest.

Model one explorer with a lamp and the quest items. Walking is free within the
currently connected area. Unity must still check collisions, targeting, actual
pickup locations, encounter behaviour and the final invocation.
"""
from copy import deepcopy
from functools import lru_cache

# GameState.SatchelSize and GameController.SolvePuzzle.
PACK_SIZE = 8
CONSUMED = {"bronze key", "stone weight", "rope", "grain", "iron weight", "cedar plank",
            "brass cog", "feather", "stone cube", "copper rod", "oil flask"}


def check_level(level):
    number = level["number"]

    def require(ok, reason):
        if not ok:
            raise ValueError(f"Level {number}: {reason}")

    start = level["rooms"][0]["id"]
    rooms = {room["id"] for room in level["rooms"]}
    hotspots = {h["id"]: h for h in level["hotspots"]}
    puzzles = level["puzzles"]
    goals = {p["flag"] for p in puzzles}
    relics = set(level["relics"])
    tools = {item for p in puzzles for item in p["needs"]}
    # QuestItems.Consumed keeps shared tools until their last use.
    installations = {item: {p["flag"] for p in puzzles if item in p["needs"]}
                     for item in tools & CONSUMED}

    @lru_cache(None)
    def spent(flags):
        return frozenset(item for item, uses in installations.items() if uses <= flags)
    if number == 1:
        require("lamp" in level["rooms"][0]["items"], "missing starting lamp")
    final = number == 6
    roles = {"altar": "altar", "tablet": "archive" if final else "tablet",
             "gate": "throne" if final else "gate"}
    if final:
        roles.update({f"niche{i}": "niche" for i in range(1, 6)})
    for key, kind in roles.items():
        require(hotspots.get(key, {}).get("kind") == kind, f"missing {key} ({kind})")
    require(any(s["kind"] == "boss" and s["room"] == hotspots["gate"]["room"]
                for s in level["spawns"]), "no guardian at the gate")

    @lru_cache(None)
    def reachable(flags):
        reached = {start}
        while True:
            count = len(reached)
            for passage in level["exits"]:
                if passage.get("requiresFlag") and passage["requiresFlag"] not in flags:
                    continue
                a, b = passage["from"], passage["to"]
                if a in reached or b in reached:
                    reached.update((a, b))
            if len(reached) == count:
                return reached

    # WorldBuilder scatters tools only in the initially open region (including
    # its passage alcoves). A treasury reward stays behind its actual lock.
    empty = frozenset()
    sources = {}
    for room in level["rooms"]:
        for item in room["items"]:
            if item not in tools and item not in relics:
                continue
            require(item not in sources, f"duplicate quest item {item}")
            scattered = room["id"] == start or (item in tools and not room.get("keepItems"))
            sources[item] = start if scattered else room["id"]
    guards = [s["room"] for s in level["spawns"] if s["kind"] == "keyguard"]
    require(len(guards) == 1 and "bronze key" not in sources, "expected exactly one key guardian")
    sources["bronze key"] = guards[0]
    require(set(sources) == tools | relics, f"check quest items {sorted(set(sources) ^ (tools | relics))}")

    def moves(flags, pack, banked):
        open_rooms = reachable(flags)
        if pack & relics and hotspots["altar"]["room"] in open_rooms:
            yield flags, pack - relics, banked | (pack & relics)
        if len(pack) < PACK_SIZE:
            taken = pack | banked | spent(flags)
            for item, room in sources.items():
                if room in open_rooms and item not in taken:
                    yield flags, pack | {item}, banked
        # GameController.NextPuzzle only offers the first unfinished action
        # on a mechanism, even if a later action's prerequisites are met.
        offered = set()
        for puzzle in puzzles:
            key = puzzle["hotspot"]
            if puzzle["flag"] in flags or key in offered:
                continue
            offered.add(key)
            needs = set(puzzle["needs"])
            if (hotspots[key]["room"] in open_rooms and needs <= pack
                    and set(puzzle.get("requires", ())) <= flags):
                solved = flags | {puzzle["flag"]}
                yield solved, pack - spent(solved), banked

    # Each move increases (number solved, number banked, pack size) in
    # lexicographic order. Thus any unwinnable state leads to a dead end.
    pending = [(empty, frozenset({"lamp"}), empty)]
    visited = set(pending)
    while pending:
        state = pending.pop()
        flags, pack, banked = state
        if flags == goals and banked == relics and reachable(flags) == rooms:
            continue
        choices = list(moves(*state))
        if not choices:
            raise ValueError(f"Level {number} dead end: unsolved {sorted(goals - flags)}, "
                             f"unbanked {sorted(relics - banked)}, pack {sorted(pack)}, "
                             f"unreachable {sorted(rooms - reachable(flags))}")
        for choice in choices:
            if choice not in visited:
                visited.add(choice)
                pending.append(choice)
    return len(visited)


def check_campaign(levels):
    if ([d["number"] for d in levels] != list(range(1, 7))
            or sum(len(d["puzzles"]) for d in levels) != 40
            or sum(len(d["relics"]) for d in levels) != 18):
        raise AssertionError("Expected six levels with 40 puzzles and 18 relics")
    counts = [check_level(d) for d in levels]
    print(f"PASS 40 puzzles, 18 relics, {sum(counts)} progression states by level {counts}")

    def reject(edit, expected, source=levels[3]):
        level = deepcopy(source)
        edit(level)
        try:
            check_level(level)
        except ValueError as exc:
            if expected not in str(exc):
                raise
        else:
            raise AssertionError("Accepted bad progression fixture: " + expected)

    def room(level, key):
        return next(r for r in level["rooms"] if r["id"] == key)

    def mallet_behind_bell(level):
        room(level, "x-treasury")["items"].remove("wooden mallet")
        vault = room(level, "west-shrine")
        vault["keepItems"] = True
        vault["items"].append("wooden mallet")

    def require_bankable_relic(level):
        # This is winnable if the player opens the reed door first. Banking
        # the mask first strands the player, so one solution is not enough.
        next(p for p in level["puzzles"] if p["hotspot"] == "reed")["needs"].append("amber mask")

    reject(lambda d: room(d, "x-treasury")["items"].remove("wooden mallet"), "wooden mallet")
    reject(mallet_behind_bell, "dead end")
    reject(require_bankable_relic, "dead end")
    reject(lambda d: d["spawns"].remove(next(s for s in d["spawns"] if s["kind"] == "keyguard")),
           "key guardian")
    reject(lambda d: d["hotspots"].remove(next(h for h in d["hotspots"] if h["id"] == "niche5")),
           "missing niche5", levels[5])
    print("PASS five invalid progression fixtures")
