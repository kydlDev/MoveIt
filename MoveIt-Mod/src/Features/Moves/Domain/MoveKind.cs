namespace MoveIt.Features.Moves.Domain
{
    /// <summary>What kind of thing the Move Tool has selected (decides the tool level and the way the move is applied; GameResearch.md).</summary>
    public enum MoveKind
    {
        /// <summary>A player-built piece (Piece / WearNTear).</summary>
        Piece,
        /// <summary>A tree, log, stump, pickable, rock or ore with a network object (ZDO).</summary>
        NetVegetation,
        /// <summary>Vegetation / rock without a network object: re-made from the world seed, moved through MoveIt's override list (D-017).</summary>
        StaticVegetation,
        /// <summary>A world location (its proxy + its networked parts).</summary>
        Location,
        /// <summary>A creature or a tame.</summary>
        Creature,
        /// <summary>A dropped item.</summary>
        Item,
        /// <summary>A cart.</summary>
        Cart,
        /// <summary>A ship.</summary>
        Ship,
        /// <summary>A dungeon entrance or a part of a dungeon: never moved (D-020..D-022).</summary>
        DungeonEntrance,
        /// <summary>The world's spawn point (the start temple at the centre of the world): never moved, the respawn and the first arrival depend on it.</summary>
        WorldSpawn,
    }

    /// <summary>How big a world location is for the tool levels (D-014, D-025); which location is which tier is a list in the game adapter.</summary>
    public enum LocationTier
    {
        /// <summary>Small world buildings, e.g. Meadows / Black Forest ruins and houses: level 1.</summary>
        Small,
        /// <summary>Traders (Haldor, Hildir, Bog Witch) and Plains (Fuling) villages: level 2.</summary>
        TraderOrVillage,
        /// <summary>Every other location: level 3.</summary>
        Other,
    }
}
