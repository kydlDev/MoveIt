# MoveIt

Move things in your Valheim world: building pieces, trees, rocks, world structures and whole locations. Craft the **Move Tool**, aim, pick the thing up, put it down somewhere else - the ground under the new spot can be levelled for you, and every move can be undone.

## Screenshots
The Move Tool in hand, a cabin, a ruin, a boss stone and a lava arch before and after they were moved.

![Move Tool: cabin before](https://raw.githubusercontent.com/kydlDev/MoveIt/main/MoveIt-Mod/images/MoveTool-cabin-before.jpg)
![Move Tool: cabin after](https://raw.githubusercontent.com/kydlDev/MoveIt/main/MoveIt-Mod/images/MoveTool-cabin-after.jpg)
![Move Tool: ruin before](https://raw.githubusercontent.com/kydlDev/MoveIt/main/MoveIt-Mod/images/MoveTool-ruin-before.jpg)
![Move Tool: ruin after](https://raw.githubusercontent.com/kydlDev/MoveIt/main/MoveIt-Mod/images/MoveTool-ruin-after.jpg)
![Move Tool: bossstone before](https://raw.githubusercontent.com/kydlDev/MoveIt/main/MoveIt-Mod/images/MoveTool-bossstone-before.jpg)
![Move Tool: bossstone after](https://raw.githubusercontent.com/kydlDev/MoveIt/main/MoveIt-Mod/images/MoveTool-bossstone-after.jpg)
![Move Tool: arch before](https://raw.githubusercontent.com/kydlDev/MoveIt/main/MoveIt-Mod/images/MoveTool-arch-before.jpg)
![Move Tool: arch after](https://raw.githubusercontent.com/kydlDev/MoveIt/main/MoveIt-Mod/images/MoveTool-arch-after.jpg)

## Features
- **Move Tool** (a hand tool like the hammer, with its own model). Left click picks up what you aim at, a ghost shows where it will land, left click again places it. Wheel and the nudge keys turn and shift the ghost for fine positioning; the key hints show in the bottom right.
- Moves player-built pieces, trees, rocks, and world-generated structures - ruins, huts, camps, runestones, graves, villages and every other location type of the world - together with everything that belongs to them (chests, traders, spawners, trees, the green goo on infested trees).
- Per move: **level the ground** under the new spot or leave it as it is. The tool level (1-3) decides which things it can move: the higher the level, the bigger the structures.
- Undo step by step, or reset anything to its original spot.
- Dungeons and dungeon entrances are never moved (a building around an entrance may be, the entrance stays in the open).
- Single-player: you can move anything. Servers: admins only; every player sees and uses things in their new spot (mod required on server and every client).
- Held in one hand like a handle, the index finger along the tool, the tool pointing straight ahead; other players with the mod see it too.

## How to use
- Requires **KydlCore** (installed automatically by the mod manager).
- Craft the **Move Tool** at a Forge (level 1): 5 Bronze, 3 Tin, 5 Fine Wood, 5 Leather scraps. Each upgrade level (up to 3) costs 2 of each material. It is also listed in the hammer's **KY-Items** category.
- Hold the tool, aim at a piece, tree, rock or world structure within reach and click to pick it up. Click again to place it; the ghost turns red where the spot is blocked.

## Configuration
`BepInEx/config/com.kydldev.MoveIt.cfg` (or the in-game config manager):

| Section | Setting | Default | What it does |
|---------|---------|---------|--------------|
| General | Enable Mod | true | Switches the whole mod on / off while playing |
| DebugLog | Enable | false | Detailed lines in the BepInEx log for bug reports |

Edits to the file are picked up while the game runs.

## Multiplayer
Every player needs the mod (same minor version).

## Bug reports
Turn on `[DebugLog] Enable`, reproduce the problem, and attach `BepInEx/LogOutput.log`.

---

![KydlDev](https://raw.githubusercontent.com/kydlDev/.github/main/branding/KydlDev-banner-960x240.png)

## Get help and stay in touch
Questions, bug reports, ideas or mod requests? Come say hi in the **KydlDev Discord**: **https://discord.gg/tX2CcTNC4W**
Everyone is welcome, and it is the quickest way to reach me. Source code and issues: https://github.com/kydlDev
