using System;
using MoveIt.Core;

namespace MoveIt.Features.Moves.Domain
{
    /// <summary>
    /// User 2026-12-04: a moved location takes its ground SHAPE with it (a ruin built on a slope, a well's pit), so its pieces keep the ground contact they were built with
    /// (lab run diag4: a flat spot left 307 of 382 pieces of StoneTowerRuins05 floating and 63 fell). The object stands at the new spot's ground level (the height it is dropped at, not its
    /// old height) and the ground around it is raised and lowered like the old ground was around the old object. The game's terrain only keeps edits within 8 m of the natural height
    /// (TerrainComp.ApplyToHeightmap), so the mod lifts that limit for the edits it writes (user 2026-12-04: "remove level limit of 8 m if needed"). Pure maths here; the game adapter (GroundOps.Shape) reads and writes the heights.
    /// </summary>
    internal static class GroundShapeRules
    {
        /// <summary>The game's own limit of a terrain edit: it clamps the height to the natural height +- this (metres). An edit above it is one of the mod's wide edits.</summary>
        internal const float GameEditLimit = 8f;

        /// <summary>Where, in the old spot's frame, the ground that goes to the new offset (dx, dz) comes from: the offset turned back by the move's yaw change (degrees, left-handed like Unity's Y rotation).</summary>
        internal static void SourceOffset(float dx, float dz, float yawDeltaDegrees, out float sx, out float sz)
        {
            double rad = yawDeltaDegrees * Math.PI / 180d;
            double cos = Math.Cos(rad), sin = Math.Sin(rad);
            sx = (float)(dx * cos - dz * sin);
            sz = (float)(dx * sin + dz * cos);
            if (RuleLog.IsOn()) RuleLog.Verbose($"GroundShapeRules.SourceOffset(dx={dx}, dz={dz}, yaw={yawDeltaDegrees}): returns ({sx}, {sz})");
        }

        /// <summary>How much of the copied shape the point at offset (dx, dz) gets: 1 inside the footprint, falling to 0 over the margin at the edge of the square (half side), so the edit blends into the natural ground.</summary>
        internal static float Weight(float dx, float dz, float halfSide, float margin)
        {
            float edge = halfSide - Math.Max(Math.Abs(dx), Math.Abs(dz));
            float weight = margin <= 0f ? (edge >= 0f ? 1f : 0f) : Math.Max(0f, Math.Min(1f, edge / margin));
            if (RuleLog.IsOn()) RuleLog.Verbose($"GroundShapeRules.Weight(dx={dx}, dz={dz}, half={halfSide}, margin={margin}): returns {weight}");
            return weight;
        }

        /// <summary>
        /// The edit of one ground point, relative to the new spot's natural height: <c>weight x (a + y)</c>, where a = the old ground height minus the old object's height minus the new natural height
        /// and y = the height the object stands at now (the ground level where it was dropped). So the ground under the object keeps its old height RELATIVE to the object, at the new ground level.
        /// </summary>
        internal static float Edit(float a, float y, float weight)
        {
            float edit = weight * (a + y);
            if (RuleLog.IsOn()) RuleLog.Verbose($"GroundShapeRules.Edit(a={a}, y={y}, weight={weight}): returns {edit}");
            return edit;
        }

        /// <summary>True when a stored level edit is bigger than the game itself ever writes (it clamps its own edits to +-8 m): only the mod's wide edits are, and only those are exempted from the game's final clamp.</summary>
        internal static bool IsWideEdit(float levelDelta)
        {
            bool wide = Math.Abs(levelDelta) > GameEditLimit;
            if (RuleLog.IsOn()) RuleLog.Verbose($"GroundShapeRules.IsWideEdit({levelDelta}): returns {wide}");
            return wide;
        }
    }
}
