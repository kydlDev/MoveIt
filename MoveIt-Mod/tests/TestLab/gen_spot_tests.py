#!/usr/bin/env python3
"""Generates tests/TestLab/suites/MoveIt/move-spot-*.json from the user's world positions (seed TestWorld, 2026-12-01).
One test per biome; per spot: teleport, wait for the world, pick the location by prefab name, move it away with Level Ground on,
check the new spot has no void, the old spot is back to natural height, and take screenshots (first spot of each prefab only).
Run:  python gen_spot_tests.py   (from this folder). Also rewrites the move-spot-* entries of suite.json."""
import json, os, re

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
        ("SwampHut1", [(1396, -2247)]),
        ("SwampHut3", [(1102, -2218), (1235, -2506)]),
        ("SwampHut4", [(1256, -2248)]),
        ("InfestedTree01", [(1173, -2247), (1532, -2256)]),
        ("SwampWell1", [(1071, -2512)]),
        ("ShipWreck01", [(1326, -2450)]),
        ("ShipWreck03", [(2511, -4173)]),
        ("ShipWreck02", [(4624, -3373), (-3725, -2932)]),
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


def spot_steps(prefab, x, z, shots):
    tag = "%s @ %d,%d" % (prefab, x, z)
    s = [
        step({"do": "hook", "name": "MoveIt.teleport", "args": {"x": x, "z": z}, "contains": "teleporting", "label": "go to " + tag}),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.worldReady", "expect": "true"}, "timeout": 60}),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.locationsSeen", "min": 1}, "timeout": 40}),
        step({"do": "wait", "seconds": 5}),
        step({"do": "hook", "name": "MoveIt.pickLocation", "args": {"name": prefab, "radius": 200}, "contains": "picked", "label": "find " + tag}),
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
        step({"do": "hook", "name": "MoveIt.pickedHoles", "args": {"atOld": False, "half": 0}, "contains": "0 holes", "label": "new spot of " + tag + ": no void"}),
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
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.locationsSeen", "min": 1}, "timeout": 40}),
        step({"do": "wait", "seconds": 5}),
        step({"do": "hook", "name": "MoveIt.pickLocation", "args": {"name": prefab, "radius": 200}, "contains": "picked", "label": "find " + tag}),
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
              step({"do": "hook", "name": "MoveIt.pickedHoles", "args": {"atOld": False, "half": 8}, "contains": "0 holes", "label": "new spot: no void"}),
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
    here = os.path.dirname(os.path.abspath(__file__))
    folder = os.path.join(here, "suites", "MoveIt")
    names = []
    write_test(folder, "move-spot-trees", "Move one random tree and one rock near (1047,-1848) with Level Ground on; old spot gets plants and natural ground back, new spot has no void (user 2026-12-01).", trees_rocks(), 2)
    names.append("move-spot-trees")
    for prefab, x, z in (("SwampHut1", 1396, -2247), ("InfestedTree01", 1532, -2256), ("StoneTowerRuins", 144, -766)):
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
    suite["tests"] = [t for t in suite["tests"] if not t.startswith("move-spot-")] + names
    with open(sj, "w", newline="\r\n", encoding="utf-8") as f:
        json.dump(suite, f, indent=2)
        f.write("\n")
    print("written", names)


if __name__ == "__main__":
    main()
