#!/usr/bin/env python3
"""Generates tests/TestLab/suites/MoveIt/move-spot-*.json from the user's world positions (seed TestWorld, 2026-12-01).
One test per biome; per spot: teleport, wait for the world, pick the location by prefab name, move it away with Level Ground on,
check the new spot has no void, the old spot is back to natural height, and take screenshots (first spot of each prefab only).
Run:  python gen_spot_tests.py   (from this folder). Also rewrites the move-spot-* entries of suite.json."""
import json, os, re, shutil

SPOTS = {
    "meadows": [
        ("Dolmen01", [(1069, -882), (1338, -716)]),
        ("Dolmen03", [(173, -1671), (194, -1520)]),
        ("WoodHouse9", [(1259, -1019), (1615, -960)]),
        ("WoodHouse5", [(1609, -1146)]),
        ("WoodHouse13", [(313, -1780), (718, -1983)]),
        ("StoneCircle", [(460, -1928), (252, -1523)]),
        ("WoodFarm1", [(384, -1536)]),
        ("ShipSetting01", [(258, -1471)]),
        ("Runestone_Boars", [(187, -1842)]),
        ("WoodVillage1", [(448, -1984), (-1536, -3968)]),
        ("WoodVillage2", [(-4160, -2112)]),
        ("Hildir_camp", [(-4026, -2114)]),   # the game spawns only the first discovered camp of a trader; the user's other two positions hold no Hildir_camp (run spot6)
    ],
    "blackforest": [
        ("Ruin1", [(1007, -1026), (592, -964), (1040, -1412)]),
        ("StoneTowerRuins", [(814, -821), (783, -1078), (144, -766), (1106, -1218)]),
        ("Vendor_BlackForest", [(762, -1722)]),
        ("GDKing", [(2693, 2753), (1031, -1913)]),
    ],
    "swamp": [
        # positions from MapData_TestWorld locations.json, chosen on the highest instances: water level is 30, the old spots (height 29.3-29.7) stood in the water (user 2026-12-02)
        ("SwampHut1", [(328, -5036), (-1609, 4174)]),
        ("SwampHut3", [(-2295, 5), (-63, -4269)]),
        ("SwampHut4", [(-3509, -2707), (4604, -3335)]),
        ("InfestedTree01", [(3513, 884), (-4756, -1340), (-4121, 3307)]),
        ("SwampWell1", [(-1350, -2632)]),
        ("ShipWreck01", [(-2035, 1207)]),
        ("ShipWreck03", [(2511, -4173), (-1592, 12)]),
        ("ShipWreck02", [(7801, 751), (-3725, -2932)]),
        ("BogWitch_Camp", [(4862, -3325)]),   # one trader spot only (user 2026-12-01)
        ("Bonemass", [(2813, 4227), (-1720, -2628)]),
    ],
    "plains": [
        ("TarPit1", [(1285, -2754)]),
        ("TarPit3", [(1283, -3141)]),
        ("GoblinCamp2", [(1089, -3010), (1600, -2754), (1216, -3264)]),
        ("StoneHenge5", [(1073, -3058)]),
        ("StoneHenge6", [(-3592, -2374)]),
        ("Ruin3", [(1327, -3008)]),
        ("StoneTower1", [(6344, 3212), (5425, 3083)]),
        ("Hildir_plainsfortress", [(-3136, -3840), (7040, 3328)]),
        ("GoblinKing", [(-256, -3328), (6912, 3520)]),
    ],
    "mountain": [
        ("AbandonedLogCabin04", [(2608, -3853), (2709, -3915)]),
        ("StoneTowerRuins05", [(2492, -3832), (2428, -3652)]),
        ("AbandonedLogCabin03", [(2737, -3645)]),
        ("MountainGrave01", [(-1452, -4558), (-1609, -4572)]),
        ("Dragonqueen", [(4551, -455), (-6636, 4095)]),
    ],
    "mistlands": [
        ("Mistlands_Swords2", [(5484, -3279)]),
        ("Mistlands_Swords1", [(5519, -4096)]),
        ("Mistlands_Swords3", [(5436, -5758)]),
        ("Mistlands_Giant1", [(5067, -3964), (5267, -3968), (5135, -3710)]),
        ("Mistlands_RockSpire1", [(5524, -3949), (4991, -3586)]),
        ("Mistlands_GuardTower3_ruined_new", [(5565, -3972)]),
        ("Mistlands_GuardTower1_ruined_new", [(5191, -3459), (5387, -3901)]),
    ],
    "ashlands": [
        ("SulfurArch", [(4161, -8320), (4222, -8319), (4223, -8255)]),
        ("CharredRuins1", [(4736, -8448), (4544, -8256)]),
        ("CharredRuins2", [(4876, -8779), (3075, -8441)]),
        ("CharredRuins3", [(4928, -8460), (3766, -8383)]),
        ("LeviathanLava", [(3563, -8652), (3349, -8688)]),
        ("CharredFortress", [(384, -9024), (1280, -9088)]),
        ("FaderLocation", [(192, -9664), (-4352, -8256)]),
    ],
    "deepnorth": [
        ("NorthVillage", [(6336, 7808), (6784, 6848), (6400, 7040)]),
        ("TheHole01", [(5120, 7679), (5379, 8387), (4668, 8445)]),
        ("DN_gammeltrollFrac02", [(5689, 8300), (5112, 7828)]),
        ("DN_gammeltrollFrac01", [(5226, 8652), (6201, 8061)]),
        ("DN_Bossroom", [(-7936, 5504), (-4480, 7936)]),
    ],
}


def step(d):
    return d


# dungeon entrances and caves: the tool never moves them (ExclusionRules: "dungeons and dungeon entrances are never moved"); the test proves the refusal instead of a move.
# The list comes from the refusals seen in world4-6 (2026-12-02); MoveIt.pickedIsDungeon asserts it from the game data, so a wrong entry fails loudly.
# A real entrance holds a Teleport or a DungeonGenerator; an interior radius alone is not one: ancientupgradestation and bigrockclearing are open-world and movable (user 2026-12-02).
ENTRANCES = {"morgenhole1", "morgenhole2", "morgenhole3", "bearcave", "crypt2", "crypt3", "crypt4", "hildir_crypt", "hildir_cave",
             "mountaincave02", "sunkencrypt4", "trollcave02", "mistlands_dvergrbossentrance1",
             "mistlands_dvergrtownentrance1", "mistlands_dvergrtownentrance2"}


def is_entrance(prefab):
    return prefab.lower() in ENTRANCES


def entrance_steps(prefab, x, z):
    tag = "%s @ %d,%d" % (prefab, x, z)
    return [
        step({"do": "hook", "name": "MoveIt.teleport", "args": {"x": x, "z": z}, "contains": "teleporting", "label": "go to " + tag}),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.worldReady", "expect": "true"}, "timeout": 90}),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.locationNear", "args": {"name": prefab, "radius": 200}, "expect": "true"}, "timeout": 90}),
        step({"do": "wait", "seconds": 3}),
        step({"do": "hook", "name": "MoveIt.pickLocation", "args": {"name": prefab, "radius": 200}, "contains": "picked " + prefab + " (", "label": "find " + tag}),
        step({"do": "hook", "name": "MoveIt.pickedIsDungeon", "contains": "is a dungeon entrance", "label": prefab + " is a dungeon entrance in the game data"}),
        step({"do": "hook", "name": "MoveIt.pickedMoveAway", "contains": "sent", "label": "ask to move " + tag}),
        step({"do": "wait", "seconds": 4}),
        step({"do": "hook", "name": "MoveIt.lastResult", "contains": "dungeons and dungeon entrances are never moved", "label": "the server refuses " + tag}),
        step({"do": "hook", "name": "MoveIt.pickedOffset", "expect": "0.0,0.0", "label": prefab + " did not move"}),
    ]


def spot_steps(prefab, x, z, shots):
    if is_entrance(prefab):
        return entrance_steps(prefab, x, z)
    tag = "%s @ %d,%d" % (prefab, x, z)
    s = [
        step({"do": "hook", "name": "MoveIt.teleport", "args": {"x": x, "z": z}, "contains": "teleporting", "label": "go to " + tag}),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.worldReady", "expect": "true"}, "timeout": 60}),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.locationNear", "args": {"name": prefab, "radius": 200}, "expect": "true"}, "timeout": 90}),
        step({"do": "wait", "seconds": 3}),
        step({"do": "hook", "name": "MoveIt.pickLocation", "args": {"name": prefab, "radius": 200}, "contains": "picked " + prefab + " (", "label": "find " + tag}),
        # a location may have a void of its own (a shaft, a pit): count it where it stands now and compare the new spot with that number, not with zero
        step({"do": "hook", "name": "MoveIt.holesBaseline", "contains": "baseline", "label": "void points of " + tag + " before the move"}),
    ]
    if shots:
        s += [step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": True, "back": 40, "height": 25}, "contains": "looking", "label": "view the old spot"}),
              step({"do": "wait", "seconds": 2}),
              step({"do": "invoke", "method": "Kydl.GameProbe.ProbeApi.Screenshot", "label": "BEFORE " + tag})]
    s += [
        step({"do": "hook", "name": "MoveIt.pickedMoveAway", "contains": "sent", "label": "move " + tag + " away with Level Ground on (tool level by tier)"}),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.pickedMoved", "expect": "moved"}, "timeout": 30}),
        step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": False, "back": 40, "height": 25}, "contains": "looking", "label": "go to the new spot (so its zone is loaded)"}),
        step({"do": "wait", "seconds": 8}),
        step({"do": "hook", "name": "MoveIt.holesVsBaseline", "contains": "result ok", "label": "new spot of " + tag + ": no more void than before the move"}),
    ]
    if shots:
        s += [step({"do": "invoke", "method": "Kydl.GameProbe.ProbeApi.Screenshot", "label": "AFTER new spot " + tag})]
    s += [
        step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": True, "back": 40, "height": 25}, "contains": "looking", "label": "go to the old spot"}),
        step({"do": "wait", "seconds": 8}),
        step({"do": "hook", "name": "MoveIt.pickedGround", "args": {"atOld": True, "dx": 0, "dz": 0, "radius": 10}, "contains": "within=yes", "label": "old spot of " + tag + ": natural height back"}),
    ]
    if shots:
        s += [step({"do": "invoke", "method": "Kydl.GameProbe.ProbeApi.Screenshot", "label": "AFTER old spot " + tag})]
    return s


def diag_steps(prefab, x, z):
    """Like spot_steps but prints the ground profile before and after (contains 'r0=' only: it never fails on the numbers)."""
    tag = "%s @ %d,%d" % (prefab, x, z)
    return [
        step({"do": "hook", "name": "MoveIt.teleport", "args": {"x": x, "z": z}, "contains": "teleporting", "label": "go to " + tag}),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.worldReady", "expect": "true"}, "timeout": 90}),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.locationNear", "args": {"name": prefab, "radius": 200}, "expect": "true"}, "timeout": 90}),
        step({"do": "wait", "seconds": 3}),
        step({"do": "hook", "name": "MoveIt.pickLocation", "args": {"name": prefab, "radius": 200}, "contains": "picked " + prefab + " (", "label": "find " + tag}),
        step({"do": "hook", "name": "MoveIt.pickedScan", "args": {"atOld": True}, "contains": "r0=", "label": "BEFORE profile of " + tag}),
        step({"do": "hook", "name": "MoveIt.pickedMoveAway", "contains": "sent", "label": "move " + tag}),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.pickedMoved", "expect": "moved"}, "timeout": 30}),
        step({"do": "wait", "seconds": 8}),
        step({"do": "hook", "name": "MoveIt.pickedScan", "args": {"atOld": True}, "contains": "r0=", "label": "AFTER 8 s profile of the old spot of " + tag}),
        step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": False, "back": 40, "height": 25}, "contains": "looking", "label": "go to the new spot"}),
        step({"do": "wait", "seconds": 8}),
        step({"do": "hook", "name": "MoveIt.pickedScan", "args": {"atOld": False}, "contains": "r0=", "label": "profile of the new spot of " + tag}),
        step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": True, "back": 40, "height": 25}, "contains": "looking", "label": "go back to the old spot"}),
        step({"do": "wait", "seconds": 10}),
        step({"do": "hook", "name": "MoveIt.pickedScan", "args": {"atOld": True}, "contains": "r0=", "label": "AFTER return profile of the old spot of " + tag}),
        step({"do": "invoke", "method": "Kydl.GameProbe.ProbeApi.Screenshot", "label": "old spot of " + tag}),
    ]


def trees_rocks():
    s = [step({"do": "hook", "name": "MoveIt.teleport", "args": {"x": 1047, "z": -1848}, "contains": "teleporting", "label": "go to the tree/rock spot"}),
         step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.worldReady", "expect": "true"}, "timeout": 60}),
         step({"do": "wait", "seconds": 5})]
    for what in ("tree", "rock", "tree:FirTree_small", "tree:Beech_small", "tree:Birch", "tree:Oak", "minerock5", "minerock"):
        s += [step({"do": "hook", "name": "MoveIt.pick", "args": {"what": what, "radius": 80}, "contains": "picked", "label": "pick a " + what}),
              step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": True, "back": 15, "height": 8}, "contains": "looking"}),
              step({"do": "wait", "seconds": 2}),
              step({"do": "invoke", "method": "Kydl.GameProbe.ProbeApi.Screenshot", "label": "BEFORE " + what}),
              step({"do": "hook", "name": "MoveIt.pickedMove", "args": {"dx": 20, "dz": 0, "level": 1, "ground": True}, "expect": "sent", "label": "move the " + what + " 20 m with Level Ground on"}),
              step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.pickedMoved", "expect": "moved"}, "timeout": 20}),
              step({"do": "wait", "seconds": 5}),
              step({"do": "hook", "name": "MoveIt.pickedHoles", "args": {"atOld": False, "half": 8}, "contains": "result 0 holes", "label": "new spot: no void"}),
              step({"do": "hook", "name": "MoveIt.pickedGround", "args": {"atOld": True, "dx": 0, "dz": 0, "radius": 6}, "contains": "within=yes", "label": "old spot: natural height"}),
              step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": True, "back": 15, "height": 8}, "contains": "looking"}),
              step({"do": "wait", "seconds": 2}),
              step({"do": "invoke", "method": "Kydl.GameProbe.ProbeApi.Screenshot", "label": "AFTER old spot of " + what}),
              step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": False, "back": 15, "height": 8}, "contains": "looking"}),
              step({"do": "wait", "seconds": 2}),
              step({"do": "invoke", "method": "Kydl.GameProbe.ProbeApi.Screenshot", "label": "AFTER new spot of " + what})]
    return s


def write_test(folder, name, desc, steps, spots):
    steps = [{"do": "hook", "name": "MoveIt.arena", "contains": "arena at", "label": "start on the arena spot"}] + steps + [{"do": "cleanArena"}]
    t = {"name": name, "description": desc, "timeout": 40 + 90 * spots, "steps": steps,
         "asserts": [{"check": "hook", "name": "kc.errorsThisTest", "expect": "errors 0"},
                     {"check": "noErrors", "source": "MoveIt"}]}
    with open(os.path.join(folder, name + ".json"), "w", newline="\r\n") as f:
        json.dump(t, f, indent=2)
        f.write("\n")


def main():
    global SPOTS
    try:
        from spots_mapdata import SPOTS as MAP_SPOTS   # every location of the test world from the map generator data (make_spots_from_mapdata.py), the table above is the fallback
        SPOTS = MAP_SPOTS
    except ImportError:
        print("no spots_mapdata.py: using the hand list")
    here = os.path.dirname(os.path.abspath(__file__))
    folder = os.path.join(here, "suites", "MoveIt")
    names = []
    write_test(folder, "move-spot-trees", "Move one random tree and one rock near (1047,-1848) with Level Ground on; old spot gets plants and natural ground back, new spot has no void (user 2026-12-01).", trees_rocks(), 2)
    names.append("move-spot-trees")
    for prefab, x, z in (("SwampHut1", 328, -5036), ("InfestedTree01", 3513, 884), ("StoneTowerRuins", 144, -766)):
        name = "move-spot-diag-%s" % prefab.lower()
        write_test(folder, name, "Diagnosis: ground profile (height against the world generator, 0..30 m east) before / after the move of %s at %d,%d; never fails on the numbers." % (prefab, x, z), diag_steps(prefab, x, z), 1)
        names.append(name)
    for old in os.listdir(folder):
        if old.startswith("move-spot-") and old != "move-spot-trees.json" and not old.startswith("move-spot-diag-"):
            os.remove(os.path.join(folder, old))
    for biome, prefabs in SPOTS.items():
        for prefab, positions in prefabs:
            for i, (x, z) in enumerate(positions):
                name = "move-spot-%s-%s-%d" % (biome, prefab.lower(), i + 1)
                write_test(folder, name, "Move %s at %d,%d (%s, seed TestWorld) with Level Ground on: new spot has no void, old spot is natural ground again; screenshots." % (prefab, x, z, biome),
                           spot_steps(prefab, x, z, True), 1)
                names.append(name)
    sj = os.path.join(folder, "suite.json")
    with open(sj, encoding="utf-8") as f:
        raw = f.read()
    suite = json.loads(raw)
    # a-warmup stays first: the lab closes the game when no results file exists 2 min after the start, and the file appears only when the first test ends
    rest = [t for t in suite["tests"] if not t.startswith("move-spot-") and t != "a-warmup"]
    suite["tests"] = ["a-warmup"] + rest + names
    with open(sj, "w", newline="\r\n", encoding="utf-8") as f:
        json.dump(suite, f, indent=2)
        f.write("\n")
    print("written", names)


def family_of(prefab):
    """Family of a location type: Ruin1 / Ruin2 / Ruin3 -> Ruin, StoneTowerRuins07_sunk -> StoneTowerRuins, Runestone_* -> Runestone (user 2026-12-02: the release gate moves one of each family)."""
    if prefab.startswith("Runestone_"):
        return "Runestone"
    return re.sub(r"_?\d+(_.*)?$", "", prefab)


def main_split():
    """The whole world (every spot, once, as the initial proof) goes to suites/MoveIt-World; the release gate suite (suites/MoveIt) gets one test per family."""
    global SPOTS
    try:
        from spots_mapdata import SPOTS as MAP_SPOTS
        SPOTS = MAP_SPOTS
    except ImportError:
        print("no spots_mapdata.py: using the hand list")
    here = os.path.dirname(os.path.abspath(__file__))
    gate = os.path.join(here, "suites", "MoveIt")
    world = os.path.join(here, "suites", "MoveIt-World")
    os.makedirs(world, exist_ok=True)
    for folder in (gate, world):
        for old in os.listdir(folder):
            if old.startswith("move-spot-") and old != "move-spot-trees.json":
                os.remove(os.path.join(folder, old))
    # every spot, grouped by family; the representative of a family is its first prefab (by name) with its first position
    families = {}
    world_names = []
    for biome, prefabs in SPOTS.items():
        for prefab, positions in prefabs:
            for i, (x, z) in enumerate(positions):
                name = "move-spot-%s-%s-%d" % (biome, prefab.lower(), i + 1)
                write_test(world, name, "Move %s at %d,%d (%s, seed TestWorld) with Level Ground on: new spot has no void, old spot is natural ground again; screenshots." % (prefab, x, z, biome),
                           spot_steps(prefab, x, z, True), 1)
                world_names.append(name)
            families.setdefault(family_of(prefab), []).append((prefab, biome, positions[0]))
    for prefab, x, z in (("SwampHut1", 328, -5036), ("InfestedTree01", 3513, 884), ("StoneTowerRuins", 144, -766)):
        name = "move-spot-diag-%s" % prefab.lower()
        write_test(world, name, "Diagnosis: ground profile (height against the world generator, 0..30 m east) before / after the move of %s at %d,%d; never fails on the numbers." % (prefab, x, z), diag_steps(prefab, x, z), 1)
        world_names.append(name)
    family_names = []
    for fam in sorted(families):
        prefab, biome, (x, z) = sorted(families[fam], key=lambda f: (is_entrance(f[0]), f[0]))[0]
        name = "move-spot-family-%s" % fam.lower()
        write_test(gate, name, "Release gate, family %s (%d type(s) in the world): move %s at %d,%d (%s) with Level Ground on - one of each family proves the family." % (fam, len(families[fam]), prefab, x, z, biome),
                   spot_steps(prefab, x, z, True), 1)
        family_names.append(name)
    gate_json = os.path.join(gate, "suite.json")
    with open(gate_json, encoding="utf-8-sig") as f:   # the file may carry a BOM (a PowerShell edit adds one)
        suite = json.loads(f.read())
    rest = [t for t in suite["tests"] if not t.startswith("move-spot-") and t != "a-warmup"]
    suite["tests"] = ["a-warmup"] + rest + ["move-spot-trees"] + family_names
    with open(gate_json, "w", newline="\r\n", encoding="utf-8") as f:
        json.dump(suite, f, indent=2)
        f.write("\n")
    world_suite = dict(suite)
    world_suite["name"] = "MoveIt-World"
    world_suite["description"] = "MoveIt: every location of the test world (seed TestWorld, 220 spots from the map generator data) moved once - the initial proof; the release gate suite (MoveIt) only moves one of each family"
    world_suite["tests"] = ["a-warmup"] + world_names
    with open(os.path.join(world, "suite.json"), "w", newline="\r\n", encoding="utf-8") as f:
        json.dump(world_suite, f, indent=2)
        f.write("\n")
    shutil.copyfile(os.path.join(gate, "a-warmup.json"), os.path.join(world, "a-warmup.json"))
    # the shared steps (cleanArena ...) live in a _functions folder of each suite
    shutil.copytree(os.path.join(gate, "_functions"), os.path.join(world, "_functions"), dirs_exist_ok=True)
    print("world tests", len(world_names), "gate family tests", len(family_names), sorted(families))


if __name__ == "__main__":
    main_split()
