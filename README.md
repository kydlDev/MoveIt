# MoveIt

Move things in your Valheim world: building pieces, trees, rocks, ores, world structures, whole locations, creatures and items. **In development - not released yet.**

## Features (planned for 1.0.0, not built yet)
- Move tool with a ghost preview (like build mode) plus key nudges for fine positioning.
- Moves player-built pieces, trees / rocks / ores, world-generated structures, whole locations (Fuling villages, Haldor / Hildir / Bog Witch camps) and creatures / items.
- Per move: level the ground under the new spot or leave it as it is.
- Undo step by step, or reset anything to its original spot; a red dashed outline shows the original spot while you move.
- Map icons, pins and Vegvisir targets follow a moved location.
- Single-player: you can move anything. Servers: admins only; every player sees and uses things in their new spot (mod required on server and every client).

## How to use
- Requires **KydlCore** (installed automatically by the mod manager).
- Build pieces of this mod are in the hammer's **KY-Items** category.

## Configuration
`BepInEx/config/com.kydldev.MoveIt.cfg` (or the in-game config manager):

| Section | Setting | Default | What it does |
|---------|---------|---------|--------------|
| General | Enable Mod | true | Switches the whole mod on / off while playing |
| DebugLog | Enable | false | Detailed lines in the BepInEx log for bug reports |
| General | Enable <Category> (one per functionality) | true | Switches that one functionality on / off (only when the mod has several; delete this row otherwise) |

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

## License

MIT, see [LICENSE](LICENSE). You are free to use and modify this mod. If you redistribute it or a modified version, keep the copyright notice and credit **kydl-dev** as the original author.
