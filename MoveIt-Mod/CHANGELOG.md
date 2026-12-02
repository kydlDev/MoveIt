# Changelog

## 1.0.0
- First version: the **Move Tool** (own model from the Unity bundle, crafted at the Forge, levels 1-3) moves player-built pieces, trees, rocks and every kind of world structure with all that belongs to it, with optional ground levelling, undo and reset.
- Held in one hand with the index finger along the handle and the tool pointing straight ahead.
- Dungeons and dungeon entrances are never moved.
- Tested in game with real world positions (map data of the test world): one structure of every location family moves, its ground comes back at the old spot and the new spot has no holes.
- Unit tests: 112
- Integration tests: 50
- TestLab tests: 95 (release-gate suite MoveIt; the full world suite MoveIt-World moves every location type)
- Visual tests: 1 (visual-tool-in-hand: the tool in the player's hand from the right, the front and above)
