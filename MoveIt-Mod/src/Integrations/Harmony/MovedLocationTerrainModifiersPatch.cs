using HarmonyLib;
using KydlCore.Common;
using MoveIt.Features.Moves.Infrastructure;

namespace MoveIt.Integrations.Harmony
{
    /// <summary>
    /// Heightmap.ApplyModifiers asks TerrainVSModifier for every terrain modifier near a tile. The modifiers of a moved location's prefab are ignored while the location stands away from its
    /// original spot (OwnTerrainMods, GroundShapeRules.OwnModifiersOff): its ground shape was copied as terrain edits and the modifiers would shape it a second time (diag7). Runs on a tile
    /// rebuild, not per frame; anything that is not a moved location's modifier is answered by one dictionary lookup.
    /// </summary>
    [HarmonyPatch(typeof(Heightmap), nameof(Heightmap.TerrainVSModifier))]
    internal static class MovedLocationTerrainModifiersPatch
    {
        private static void Postfix(TerrainModifier modifier, ref bool __result)
        {
            if (__result && OwnTerrainMods.IsOff(modifier)) __result = false;
            if (ModLog.IsDue("MovedLocationTerrainModifiersPatch", 5d)) ModLog.Every("MovedLocationTerrainModifiersPatch", 5d, $"MovedLocationTerrainModifiersPatch.Postfix: modifier counts for this tile = {__result}");
        }
    }
}
