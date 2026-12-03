using System.Collections.Generic;
using HarmonyLib;
using KydlCore.Common;
using MoveIt.Features.Moves.Domain;

namespace MoveIt.Integrations.Harmony
{
    /// <summary>
    /// A moved location takes its ground shape with it (GroundShapeRules, user 2026-12-04: "remove the level limit of 8 m if needed"). TerrainComp.ApplyToHeightmap clamps every edited
    /// height to the natural height +- 8 m; the mod's edits can be bigger (a ruin built on a 26 m slope put on flat ground), so after the game's own pass the height of every cell whose
    /// stored level edit is beyond 8 m (the game never stores one: it clamps its own edits) is set to natural + edit + smooth. Runs when a terrain tile is rebuilt, not per frame; the stored
    /// edits are plain floats in the terrain's ZDO, so every client rebuilds the same ground (a client without the mod would clamp it).
    /// </summary>
    [HarmonyPatch(typeof(TerrainComp), nameof(TerrainComp.ApplyToHeightmap))]
    internal static class TerrainWideEditsPatch
    {
        private static void Postfix(List<float> heights, float[] baseHeights, float[] ___m_levelDelta, float[] ___m_smoothDelta, int ___m_width)
        {
            int count = (___m_width + 1) * (___m_width + 1);
            int wide = 0;
            if (___m_levelDelta != null && ___m_smoothDelta != null && ___m_levelDelta.Length >= count && heights != null && heights.Count >= count && baseHeights != null)
            {
                for (int i = 0; i < count; i++)
                {
                    if (___m_levelDelta[i] > -GroundShapeRules.GameEditLimit && ___m_levelDelta[i] < GroundShapeRules.GameEditLimit) continue;      // the common case: no wide edit, no work
                    if (!GroundShapeRules.IsWideEdit(___m_levelDelta[i])) continue;
                    heights[i] = baseHeights[i] + ___m_levelDelta[i] + ___m_smoothDelta[i];
                    wide++;
                }
            }
            if (wide > 0 && ModLog.IsDue("TerrainWideEditsPatch", 2d)) ModLog.Every("TerrainWideEditsPatch", 2d, $"TerrainWideEditsPatch.Postfix: {wide} cell(s) of a terrain tile set beyond the game's 8 m limit");
        }
    }
}
