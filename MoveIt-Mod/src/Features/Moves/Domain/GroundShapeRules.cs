using System;
using MoveIt.Core;

namespace MoveIt.Features.Moves.Domain
{
    /// <summary>
    /// User 2026-12-04: a moved location takes its ground SHAPE with it (a ruin built on a slope, a well's pit), so its pieces keep the ground contact they were built with
    /// (lab run diag4: a flat spot left 307 of 382 pieces of StoneTowerRuins05 floating and 63 fell). The game keeps a terrain edit within 8 m of the world generator's height
    /// (TerrainComp.ApplyToHeightmap clamps to base +- 8, Heightmap.AtMaxWorldLevelDepth uses 7.95), so the shape only fits where its spread, relative to the new spot's natural
    /// ground, is small enough. Pure maths here; the game adapter (GroundShape) reads and writes the heights.
    /// </summary>
    internal static class GroundShapeRules
    {
        /// <summary>The largest terrain edit the game keeps, less a small safety distance (metres).</summary>
        internal const float MaxEdit = 7.9f;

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
        /// The height the object can stand at. Each footprint point wants the edit <c>a + y</c> (a = old ground above the old centre minus the new natural ground, y = the object's new height); the game keeps only edits within +-MaxEdit.
        /// <paramref name="minA"/> / <paramref name="maxA"/> are the extremes of a over the footprint. Expected outcome: true (and y closest to <paramref name="wantedY"/>) when every point fits; false when the spread of a is wider than 2 x MaxEdit.
        /// </summary>
        internal static bool TryFit(float minA, float maxA, float wantedY, out float y)
        {
            float lowest = -MaxEdit - minA, highest = MaxEdit - maxA;
            bool fits = lowest <= highest;
            y = fits ? Math.Max(lowest, Math.Min(highest, wantedY)) : wantedY;
            if (RuleLog.IsOn()) RuleLog.Verbose($"GroundShapeRules.TryFit(minA={minA}, maxA={maxA}, wantedY={wantedY}): range {lowest}..{highest}, fits={fits}, y={y}");
            return fits;
        }

        /// <summary>The edit for one point: <c>weight x (a + y)</c>, kept inside +-MaxEdit.</summary>
        internal static float Edit(float a, float y, float weight)
        {
            float edit = Math.Max(-MaxEdit, Math.Min(MaxEdit, weight * (a + y)));
            if (RuleLog.IsOn()) RuleLog.Verbose($"GroundShapeRules.Edit(a={a}, y={y}, weight={weight}): returns {edit}");
            return edit;
        }
    }
}
