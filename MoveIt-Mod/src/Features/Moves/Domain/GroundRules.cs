using System;
using MoveIt.Core;

namespace MoveIt.Features.Moves.Domain
{
    /// <summary>
    /// D-008 / user 2026-12-01: the ground work around a moved object. The levelled (and restored) square is always 4 m bigger than the object on every side.
    /// Pure geometry so a unit test can check it without any Valheim type. Terrain ops are made in whole-metre sizes (one named op per size).
    /// </summary>
    internal static class GroundRules
    {
        /// <summary>Metres added on every side of the object.</summary>
        internal const float Margin = 4f;
        /// <summary>Smallest and biggest half side of a ready-made terrain op, in whole metres.</summary>
        internal const int MinHalfSide = 5, MaxHalfSide = 60;

        /// <summary>Half side of the axis-aligned square that holds a footprint of half sizes halfX / halfZ turned any way, plus the margin, rounded up to whole metres and kept inside the op range.</summary>
        internal static int HalfSide(float halfX, float halfZ)
        {
            float diagonal = (float)Math.Sqrt(halfX * halfX + halfZ * halfZ);
            int half = (int)Math.Ceiling(diagonal + Margin);
            int clamped = Math.Max(MinHalfSide, Math.Min(MaxHalfSide, half));
            if (RuleLog.IsOn()) RuleLog.Verbose($"GroundRules.HalfSide(halfX={halfX}, halfZ={halfZ}): diagonal={diagonal}, wanted={half}, returns {clamped}");
            return clamped;
        }

        /// <summary>The name of the ready-made op for a half side (the game finds an op's settings by this name on every client).</summary>
        internal static string OpName(string kind, int halfSide)
        {
            string name = "MoveIt_" + kind + "_" + halfSide;
            if (RuleLog.IsOn()) RuleLog.Verbose($"GroundRules.OpName(kind={kind}, halfSide={halfSide}): returns {name}");
            return name;
        }
    }
}
