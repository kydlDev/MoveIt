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


def god_check(label):
    """Read-only look at the player (MoveIt.godState): fails when god mode is off or the player is dead (charredruins1-1 in world2 started dead: 120 s lost at worldReady), with the whole state in the text (user 2026-12-02: find where god mode is lost)."""
    return step({"do": "hook", "name": "MoveIt.godState", "regex": "^god=True, .*dead=False, .*$", "label": label})


GOD_STEP = dict(god_check("step 1: god mode state before anything else (read-only)"), stop=True)   # a dead player stops the test at once (Claude-Agent-4 once1: DrakesTestLab's "Test state reset" sometimes kills the player; without stop the test waited 120 s at worldReady)

# Server devcommands switches these on by itself when it enables the dev commands (user 2026-12-02: set them in that mod, not by hand in the hooks); the lab sets them
# through the suite's configOverrides, the user's own cfg is never edited
DEVCMD_AUTO = ("Automatic god mode", "Automatic fly mode", "Automatic ghost mode")


def ensure_devcommands_auto(suite):
    over = suite.setdefault("configOverrides", [])
    for key in DEVCMD_AUTO:
        if not any(o.get("guid") == "server_devcommands" and o.get("key") == key for o in over):
            over.append({"guid": "server_devcommands", "section": "1. General", "key": key, "value": "true"})


def add_god_step(path):
    """Puts GOD_STEP in front of the first step of a hand-written test that starts with MoveIt.arena (text insert: the file keeps its own formatting)."""
    s = open(path, encoding="utf-8-sig", newline="").read()
    if "MoveIt.godState" in s:
        return False
    m = re.search(r'"steps"\s*:\s*\[\s*\r?\n([ \t]*)\{', s)
    if not m or '"MoveIt.arena"' not in s[m.end():m.end() + 300]:
        return False
    ind = m.group(1)
    n = "\r\n" if "\r\n" in s else "\n"
    block = (n + ind).join(json.dumps(GOD_STEP, indent=2).split("\n"))
    s = s[:m.start(1)] + ind + block + "," + n + s[m.start(1):]
    with open(path, "w", encoding="utf-8", newline="") as f:
        f.write(s)
    return True


# dungeon entrances and caves: the tool never moves them (ExclusionRules: "dungeons and dungeon entrances are never moved"); the test proves the refusal instead of a move.
# The list comes from the refusals seen in world4-6 (2026-12-02); MoveIt.pickedIsDungeon asserts it from the game data, so a wrong entry fails loudly.
# A real entrance holds a Teleport or a DungeonGenerator; an interior radius alone is not one: ancientupgradestation and bigrockclearing are open-world and movable (user 2026-12-02).
# Ashlands (user 2026-12-02): only MorgenHole1-3 and PlaceofMystery3 lead into a dungeon; AshlandRuins and FortressRuins are movable although they hold a Teleport.
# DN_Bossroom is the entrance of the Deep North boss dungeon (user 2026-12-02); GoblinCamp2 and Hildir_plainsfortress are open world and movable.
# Full list of the unmovable prefabs per biome from the user (2026-12-02): Meadows only the spawn point; Black Forest TrollCave02, BearCave, DG_ForestCrypt, Crypt2-4, Hildir_crypt;
# Swamp SunkenCrypt4; Mountain MountainCave02, Hildir_cave; Plains none; Mistlands DvergrTownEntrance1/2 and DvergrBossEntrance1; Ashlands MorgenHole1-3 and PlaceofMystery3; Deep North MorkBorg, TheHole01 (and DN_Bossroom).
ENTRANCES = {"dg_forestcrypt", "morkborg", "thehole01", "thehole1", "dn_bossroom", "placeofmystery3", "morgenhole1", "morgenhole2", "morgenhole3", "bearcave", "crypt2", "crypt3", "crypt4", "hildir_crypt", "hildir_cave",
             "mountaincave02", "sunkencrypt4", "trollcave02", "mistlands_dvergrbossentrance1",
             "mistlands_dvergrtownentrance1", "mistlands_dvergrtownentrance2"}


# Locations the lab world never loads (fix2 2026-12-02): Eikthyrnir's three instances all lie round the spawn, in zones generated before the locations were placed, so no location object exists to move.
# No test is generated for them; the tool treats them like any other location (checked in a real world only).
LAB_NOT_LOADED = {"eikthyrnir"}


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


def stand_off(prefab):
    """Tar pits (user 2026-12-03): the tar particles slow the game to ~1 fps, so the player stops 100 m short of the pit and looks from 100 m back, never inside it."""
    return 100 if prefab.lower().startswith("tarpit") else 0


def look_back(prefab):
    return 100 if prefab.lower().startswith("tarpit") else 40


def RESET_STEPS(tag):
    """Reset the picked location to its original spot and wait until it stands on its spot of the game's own list again (also tests reset, T-006i)."""
    return [step({"do": "hook", "name": "MoveIt.pickedReset", "contains": "sent", "label": "reset " + tag + " to its original spot"}),
            step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.pickedHome", "contains": "home d="}, "timeout": 30})]


def spot_steps(prefab, x, z, shots):
    if is_entrance(prefab):
        return entrance_steps(prefab, x, z)
    tag = "%s @ %d,%d" % (prefab, x, z)
    s = [
        # the nearest instance of the game's own list (the map data of the user can be off: BigRockClearing was 344 m away)
        step({"do": "hook", "name": "MoveIt.teleportToLocation", "args": dict({"name": prefab, "x": x, "z": z, "minOrigin": 1500 if (x * x + z * z) ** 0.5 < 600 else 0}, **({"standOff": stand_off(prefab)} if stand_off(prefab) else {})), "contains": "teleporting", "label": "go to " + tag}),      # near the spawn the lab world loads no location objects (Eikthyrnir, ShipSetting01): take a far instance of the same prefab
        god_check("god mode right after the teleport was sent (departure)"),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.worldReady", "expect": "true"}, "timeout": 120}),      # Ashlands / Deep North zones need more than 60 s at 13 fps (gate1: CharredFortress, CharredTowerRuins, DN_hut)
        god_check("god mode after arrival (world ready)"),
        # diagnosis, never fails on the numbers: does the game's own list hold this location here (plain-seed probe, plan 3b-c)
        step({"do": "hook", "name": "MoveIt.locationList", "args": {"name": prefab, "x": x, "z": z, "max": 3}, "contains": "list:", "label": "the game's location list for " + tag}),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.locationNear", "args": {"name": prefab, "radius": 200}, "expect": "true"}, "timeout": 90}),
        step({"do": "wait", "seconds": 3}),
        step({"do": "hook", "name": "MoveIt.pickLocation", "args": {"name": prefab, "radius": 200}, "contains": "picked " + prefab + " (", "label": "find " + tag}),
        step({"do": "hook", "name": "MoveIt.groundBaseline", "contains": "baseline natural=", "label": "ground at the old spot of " + tag + " BEFORE the move (baseline)"}),
        # a location may have a void of its own (a shaft, a pit): count it where it stands now and compare the new spot with that number, not with zero
        step({"do": "hook", "name": "MoveIt.holesBaseline", "contains": "baseline", "label": "void points of " + tag + " before the move"}),
    ]
    if shots:
        s += [step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": True, "back": look_back(prefab), "height": 25}, "contains": "looking", "label": "view the old spot"}),
              step({"do": "wait", "seconds": 2}),
              step({"do": "invoke", "method": "Kydl.GameProbe.ProbeApi.Screenshot", "label": "BEFORE " + tag})]
    s += [
        step({"do": "hook", "name": "MoveIt.pickedMoveAway", "contains": "sent", "label": "move " + tag + " away with Level Ground on (tool level by tier)"}),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.pickedMoved", "expect": "moved"}, "timeout": 30}),
        step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": False, "back": look_back(prefab), "height": 25}, "contains": "looking", "label": "go to the new spot (so its zone is loaded)"}),
        step({"do": "wait", "seconds": 8}),
        step({"do": "hook", "name": "MoveIt.pickedHoleList", "contains": "centre", "label": "where the void points of " + tag + " are (diagnosis, never fails on the numbers)"}),
        step({"do": "hook", "name": "MoveIt.holesVsBaseline", "contains": "result ok", "label": "new spot of " + tag + ": no more void than before the move"}),
    ]
    if shots:
        s += [step({"do": "invoke", "method": "Kydl.GameProbe.ProbeApi.Screenshot", "label": "AFTER new spot " + tag})]
    s += [
        step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": True, "back": look_back(prefab), "height": 25}, "contains": "looking", "label": "go to the old spot"}),
        step({"do": "wait", "seconds": 8}),
        step({"do": "hook", "name": "MoveIt.oldSpotVsBaseline", "contains": "within=yes", "label": "old spot of " + tag + ": natural height back (or as before the move)"}),
    ]
    if shots:
        s += [step({"do": "invoke", "method": "Kydl.GameProbe.ProbeApi.Screenshot", "label": "AFTER old spot " + tag})]
    # put it back (Claude-Agent-4, godrep 2026-12-03: without this a repeat in one session moved the same ruin 46-80 m further each round, 5th round > 200 m off -> locationNear timeout)
    s += RESET_STEPS(tag)
    return s


def support_steps(prefab, x, z):
    """Diagnosis (T-006i NEXT 3, never fails on the numbers): the pieces of the location (support / min, height above ground, health) before the move, right after, +10 s, and after the reset."""
    tag = "%s @ %d,%d" % (prefab, x, z)
    sup = lambda at_old, base, label: step({"do": "hook", "name": "MoveIt.pickedSupport", "args": {"atOld": at_old, "baseline": base}, "contains": "pieces=", "label": label + " " + tag})
    shot = lambda label: step({"do": "invoke", "method": "Kydl.GameProbe.ProbeApi.Screenshot", "label": label + " " + tag})
    return [step({"do": "hook", "name": "MoveIt.teleportToLocation", "args": {"name": prefab, "x": x, "z": z, "minOrigin": 0}, "contains": "teleporting", "label": "go to " + tag}),
            god_check("god mode right after the teleport was sent (departure)"),
            step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.worldReady", "expect": "true"}, "timeout": 120}),
            god_check("god mode after arrival (world ready)"),
            step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.locationNear", "args": {"name": prefab, "radius": 200}, "expect": "true"}, "timeout": 90}),
            step({"do": "wait", "seconds": 5}),
            step({"do": "hook", "name": "MoveIt.pickLocation", "args": {"name": prefab, "radius": 200}, "contains": "picked " + prefab + " (", "label": "find " + tag}),
            sup(True, True, "pieces BEFORE the move (baseline) of"),
            step({"do": "hook", "name": "MoveIt.pieceDeathLog", "args": {"on": True}, "contains": "on", "label": "log every piece the game destroys from now on"}),
            step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": True, "back": 40, "height": 25}, "contains": "looking", "label": "view the old spot"}),
            step({"do": "wait", "seconds": 2}),
            shot("BEFORE"),
            step({"do": "hook", "name": "MoveIt.pickedMoveAway", "contains": "sent", "label": "move " + tag + " away with Level Ground on"}),
            step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.pickedMoved", "expect": "moved"}, "timeout": 30}),
            step({"do": "hook", "name": "MoveIt.supportGrace", "regex": "^in grace [1-9][0-9]*$", "label": "the moved pieces have unlimited support right after the move (user 2026-12-03)"}),
            step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": False, "back": 40, "height": 25}, "contains": "looking", "label": "go to the new spot"}),
            step({"do": "wait", "seconds": 2}),
            sup(False, False, "pieces right AFTER the move of"),
            shot("AFTER 2 s new spot"),
            step({"do": "wait", "seconds": 10}),
            sup(False, False, "pieces +10 s after the move of"),
            step({"do": "hook", "name": "MoveIt.pieceDeaths", "contains": "deaths=", "label": "pieces destroyed since the move of"}),
            shot("AFTER 12 s new spot"),
            step({"do": "hook", "name": "MoveIt.pickedReset", "contains": "sent", "label": "reset " + tag + " to its original spot"}),
            step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.pickedHome", "contains": "home d="}, "timeout": 30}),
            step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": True, "back": 40, "height": 25}, "contains": "looking", "label": "view the original spot again"}),
            step({"do": "wait", "seconds": 10}),
            sup(False, False, "pieces +10 s after the reset of"),
            step({"do": "hook", "name": "MoveIt.pieceDeaths", "contains": "deaths=", "label": "pieces destroyed since the move, reset included, of"}),
            step({"do": "hook", "name": "MoveIt.pieceDeathLog", "args": {"on": False}, "contains": "off", "label": "piece death log off"}),
            shot("AFTER reset")]


def diag_steps(prefab, x, z):
    """Like spot_steps but prints the ground profile before and after (contains 'r0=' only: it never fails on the numbers)."""
    tag = "%s @ %d,%d" % (prefab, x, z)
    return [
        step({"do": "hook", "name": "MoveIt.teleportToLocation", "args": {"name": prefab, "x": x, "z": z}, "contains": "teleporting", "label": "go to " + tag}),
        god_check("god mode right after the teleport was sent (departure)"),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.worldReady", "expect": "true"}, "timeout": 120}),
        god_check("god mode after arrival (world ready)"),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.locationNear", "args": {"name": prefab, "radius": 200}, "expect": "true"}, "timeout": 90}),
        step({"do": "wait", "seconds": 3}),
        step({"do": "hook", "name": "MoveIt.pickLocation", "args": {"name": prefab, "radius": 200}, "contains": "picked " + prefab + " (", "label": "find " + tag}),
        step({"do": "hook", "name": "MoveIt.pickedScan", "args": {"atOld": True}, "contains": "r0=", "label": "BEFORE profile of " + tag}),
        step({"do": "hook", "name": "MoveIt.terrainModsNear", "args": {"atOld": True}, "contains": "mods=", "label": "terrain modifiers / edits at the spot BEFORE the move of " + tag}),
        step({"do": "hook", "name": "MoveIt.groundSources", "args": {"atOld": True}, "contains": "ray=", "label": "where the ground height comes from BEFORE the move of " + tag}),
        step({"do": "hook", "name": "MoveIt.pickedMoveAway", "contains": "sent", "label": "move " + tag}),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.pickedMoved", "expect": "moved"}, "timeout": 30}),
        step({"do": "wait", "seconds": 8}),
        step({"do": "hook", "name": "MoveIt.pickedScan", "args": {"atOld": True}, "contains": "r0=", "label": "AFTER 8 s profile of the old spot of " + tag}),
        step({"do": "hook", "name": "MoveIt.terrainModsNear", "args": {"atOld": True}, "contains": "mods=", "label": "terrain modifiers / edits left at the old spot of " + tag}),
        step({"do": "hook", "name": "MoveIt.groundSources", "args": {"atOld": True}, "contains": "ray=", "label": "where the ground height of the old spot comes from after the move of " + tag}),
        step({"do": "hook", "name": "MoveIt.terrainModsNear", "args": {"atOld": False}, "contains": "mods=", "label": "terrain modifiers / edits at the new spot of " + tag}),
        step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": False, "back": 40, "height": 25}, "contains": "looking", "label": "go to the new spot"}),
        step({"do": "wait", "seconds": 8}),
        step({"do": "hook", "name": "MoveIt.pickedScan", "args": {"atOld": False}, "contains": "r0=", "label": "profile of the new spot of " + tag}),
        step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": True, "back": 40, "height": 25}, "contains": "looking", "label": "go back to the old spot"}),
        step({"do": "wait", "seconds": 10}),
        step({"do": "hook", "name": "MoveIt.pickedScan", "args": {"atOld": True}, "contains": "r0=", "label": "AFTER return profile of the old spot of " + tag}),
        step({"do": "invoke", "method": "Kydl.GameProbe.ProbeApi.Screenshot", "label": "old spot of " + tag}),
    ] + RESET_STEPS(tag) + [
        step({"do": "wait", "seconds": 5}),
        step({"do": "hook", "name": "MoveIt.pickedScan", "args": {"atOld": True}, "contains": "r0=", "label": "profile of the spot after the reset of " + tag}),
        step({"do": "hook", "name": "MoveIt.terrainModsNear", "args": {"atOld": True}, "contains": "mods=", "label": "terrain modifiers / edits at the spot after the reset of " + tag}),
    ]


def list_steps(prefab, x, z):
    """READ-ONLY (user 2026-12-03): stand at the spot where a test could not find its location and list everything within 200 m; nothing is picked or moved.
    The teleport goes to the game's nearest instance of the name, else to the map data position; MoveIt.listAround also prints the game's own definition of the name."""
    tag = "%s @ %d,%d" % (prefab, x, z)
    return [
        step({"do": "hook", "name": "MoveIt.teleportToLocation", "args": {"name": prefab, "x": x, "z": z}, "contains": "teleporting", "label": "go to " + tag}),
        god_check("god mode right after the teleport was sent (departure)"),
        step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.worldReady", "expect": "true"}, "timeout": 120}),
        god_check("god mode after arrival (world ready)"),
        step({"do": "wait", "seconds": 15}),      # let the locations round the player spawn their content
        step({"do": "hook", "name": "MoveIt.listAround", "args": {"radius": 200, "name": prefab}, "contains": "listed", "label": "list everything within 200 m of " + tag + " (nothing is moved)"}),
        step({"do": "invoke", "method": "Kydl.GameProbe.ProbeApi.Screenshot", "label": "around " + tag}),
    ]


def trees_rocks():
    s = [step({"do": "hook", "name": "MoveIt.teleport", "args": {"x": 1047, "z": -1848}, "contains": "teleporting", "label": "go to the tree/rock spot"}),
         god_check("god mode right after the teleport was sent (departure)"),
         step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.worldReady", "expect": "true"}, "timeout": 60}),
         god_check("god mode after arrival (world ready)"),
         step({"do": "wait", "seconds": 5})]
    # FirTree_small left out: the test world has none around (1047,-1848) (gate1 2026-12-02: "none of 'tree:FirTree_small' within 80 m")
    # Beech_small is not around (1047,-1848) either (fix4 2026-12-02); Birch and Oak are left out until a probe shows they are
    # minerock5 (gate3) and minerock (trees2) are not around either, 2026-12-02: only "tree" and "rock" exist there
    for what in ("tree", "rock"):
        s += [step({"do": "hook", "name": "MoveIt.pick", "args": {"what": what, "radius": 80}, "contains": "picked", "label": "pick a " + what}),
              step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": True, "back": 15, "height": 8}, "contains": "looking"}),
              step({"do": "wait", "seconds": 2}),
              step({"do": "invoke", "method": "Kydl.GameProbe.ProbeApi.Screenshot", "label": "BEFORE " + what}),
              # the ground under a rock can differ from the world's natural height before the move (rock4_forest: -2.0 in gate2): compare with that, not with zero
              step({"do": "hook", "name": "MoveIt.groundBaseline", "contains": "baseline natural=", "label": "ground at the old spot of the " + what + " BEFORE the move"}),
              # far enough that the new spot's levelled square (the tool's footprint half side + blend) and the old-spot sample (10 m) do not reach each other; a fixed 20 m did (rock4_forest: old spot -2.0 against 0.5 before)
              step({"do": "hook", "name": "MoveIt.pickedMoveAway", "args": {"extra": 12}, "contains": "sent", "label": "move the " + what + " away with Level Ground on"}),
              step({"do": "wait", "until": {"check": "hook", "name": "MoveIt.pickedMoved", "expect": "moved"}, "timeout": 20}),
              step({"do": "wait", "seconds": 5}),
              step({"do": "hook", "name": "MoveIt.pickedHoles", "args": {"atOld": False, "half": 8}, "contains": "result 0 holes", "label": "new spot: no void"}),
              step({"do": "hook", "name": "MoveIt.oldSpotVsBaseline", "contains": "within=yes", "label": "old spot: natural height back (or as before the move)"}),
              step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": True, "back": 15, "height": 8}, "contains": "looking"}),
              step({"do": "wait", "seconds": 2}),
              step({"do": "invoke", "method": "Kydl.GameProbe.ProbeApi.Screenshot", "label": "AFTER old spot of " + what}),
              step({"do": "hook", "name": "MoveIt.pickedLook", "args": {"atOld": False, "back": 15, "height": 8}, "contains": "looking"}),
              step({"do": "wait", "seconds": 2}),
              step({"do": "invoke", "method": "Kydl.GameProbe.ProbeApi.Screenshot", "label": "AFTER new spot of " + what})]
    return s


def write_test(folder, name, desc, steps, spots):
    steps = [GOD_STEP, {"do": "hook", "name": "MoveIt.arena", "contains": "arena at", "label": "start on the arena spot"}] + steps + [{"do": "cleanArena"}]
    t = {"name": name, "description": desc, "timeout": 100 + 120 * spots, "steps": steps,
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
    for prefab, x, z in (("SwampHut1", 328, -5036), ("InfestedTree01", 3513, 884), ("StoneTowerRuins03", 144, -766), ("SwampWell1", -1350, -2632)):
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
    # the tree / rock test is written here too (until 2026-12-02 only main() wrote it, so edits of trees_rocks() never reached the file)
    write_test(gate, "move-spot-trees", "Move one random tree and one rock near (1047,-1848) with Level Ground on; old spot gets plants and natural ground back (or as it was before), new spot has no void (user 2026-12-01).", trees_rocks(), 7)
    # every spot, grouped by family; the representative of a family is its first prefab (by name) with its first position
    families = {}
    world_names = []
    for biome, prefabs in SPOTS.items():
        for prefab, positions in prefabs:
            if prefab.lower() in LAB_NOT_LOADED:
                continue
            for i, (x, z) in enumerate(positions):
                name = "move-spot-%s-%s-%d" % (biome, prefab.lower(), i + 1)
                write_test(world, name, "Move %s at %d,%d (%s, seed TestWorld) with Level Ground on: new spot has no void, old spot is natural ground again; screenshots." % (prefab, x, z, biome),
                           spot_steps(prefab, x, z, True), 1)
                world_names.append(name)
            families.setdefault(family_of(prefab), []).append((prefab, biome, positions[0]))
    for prefab, x, z in (("SwampHut1", 328, -5036), ("InfestedTree01", 3513, 884), ("StoneTowerRuins03", 144, -766), ("SwampWell1", -1350, -2632)):
        name = "move-spot-diag-%s" % prefab.lower()
        write_test(world, name, "Diagnosis: ground profile (height against the world generator, 0..30 m east) before / after the move of %s at %d,%d; never fails on the numbers." % (prefab, x, z), diag_steps(prefab, x, z), 1)
        world_names.append(name)
    # T-006i NEXT 3 (Claude-Agent-4 2026-12-03): why a moved StoneTowerRuins05 collapses - piece support before / after / +10 s / after the reset
    write_test(world, "move-spot-diag-support-stonetowerruins05", "Diagnosis (never fails on the numbers): support, height above ground and health of every piece of StoneTowerRuins05 at 2492,-3832 before the move, right after, +10 s and after the reset (T-006i NEXT 3).", support_steps("StoneTowerRuins05", 2492, -3832), 1)
    world_names.append("move-spot-diag-support-stonetowerruins05")
    # the names the world suite could not find in the game's list (world1 2026-12-02): list what stands around the map data position instead of moving anything
    for lp in ("GoblinHut03", "GoblinCamp2_1"):
        spot = None
        for biome, prefabs in SPOTS.items():
            for prefab, positions in prefabs:
                if prefab == lp:
                    spot = positions[0]
        if spot is None:
            continue
        name = "move-spot-list-%s" % lp.lower()
        write_test(world, name, "Diagnosis, moves nothing: list everything within 200 m of the map data position of %s (%d,%d) and the game's own definition of the name." % (lp, spot[0], spot[1]), list_steps(lp, spot[0], spot[1]), 1)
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
    ensure_devcommands_auto(suite)
    for hand in suite["tests"]:
        if not hand.startswith("move-spot-") and hand != "tool-manual" and add_god_step(os.path.join(gate, hand + ".json")):
            print("god step added to", hand)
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
