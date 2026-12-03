using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using MoveIt.Features.Moves.Domain;
using UnityEngine;

namespace MoveIt.Features.Moves.Infrastructure
{
    /// <summary>
    /// The ground SHAPE of a moved location goes with it (user 2026-12-04, GroundShapeRules): the heights around the old spot are read first (before the old spot is restored),
    /// then written around the new spot as terrain edits relative to the new spot's natural ground. The game keeps an edit within 8 m of the natural height, so a shape that is
    /// too different from the new spot's ground does not fit and the move is refused (the caller shows the reason).
    /// </summary>
    internal static partial class GroundOps
    {
        static readonly MethodInfo BaseHeightOf = AccessTools.Method(typeof(Heightmap), "GetWorldBaseHeight");

        /// <summary>One ground point of the new square: its tile and index, the edit it wants before the object's height is added (a), and how much of the shape it gets (weight).</summary>
        internal readonly struct ShapeCell
        {
            internal ShapeCell(Heightmap map, int index, float a, float weight) { Map = map; Index = index; A = a; Weight = weight; }
            internal Heightmap Map { get; }
            internal int Index { get; }
            internal float A { get; }
            internal float Weight { get; }
        }

        /// <summary>The ground read around the old spot, ready to be written around the new one.</summary>
        internal sealed class ShapeSamples
        {
            internal readonly List<ShapeCell> Cells = new List<ShapeCell>();
            internal float MinA = float.MaxValue, MaxA = float.MinValue;
        }

        /// <summary>
        /// Reads the shape: for every ground point of the new square (half side <paramref name="half"/> around <paramref name="to"/>) the height of the matching old point
        /// (offset turned back by the yaw change) relative to the object's old height, minus the new point's natural height. Expected outcome: null when a tile is not loaded.
        /// </summary>
        internal static ShapeSamples SampleShape(Vector3 from, Vector3 to, float yawDelta, int half)
        {
            var maps = new List<Heightmap>();
            Heightmap.FindHeightmap(to, half * PaintReach * 1.2f, maps);
            var samples = new ShapeSamples();
            foreach (Heightmap hm in maps)
            {
                if (hm == null) continue;
                int pitch = hm.m_width + 1;
                for (int y = 0; y < pitch; y++)
                    for (int x = 0; x < pitch; x++)
                    {
                        float wx = hm.transform.position.x + (x - hm.m_width / 2) * hm.m_scale;
                        float wz = hm.transform.position.z + (y - hm.m_width / 2) * hm.m_scale;
                        float dx = wx - to.x, dz = wz - to.z;
                        if (Mathf.Abs(dx) > half || Mathf.Abs(dz) > half) continue;
                        float weight = GroundShapeRules.Weight(dx, dz, half, GroundRules.Margin);
                        if (weight <= 0f) continue;
                        GroundShapeRules.SourceOffset(dx, dz, yawDelta, out float sx, out float sz);
                        if (!OldHeight(from.x + sx, from.z + sz, out float oldHeight) || !NaturalHeight(hm, new Vector3(wx, 0f, wz), out float natural))
                        { ModLog.Warn($"GroundOps.SampleShape: a ground tile near {to:F1} or {from:F1} is not loaded, no shape copied"); return null; }
                        float a = oldHeight - from.y - natural;
                        samples.Cells.Add(new ShapeCell(hm, y * pitch + x, a, weight));
                        if (weight >= 1f) { samples.MinA = Mathf.Min(samples.MinA, a); samples.MaxA = Mathf.Max(samples.MaxA, a); }
                    }
            }
            int expected = (int)(0.95f * (2 * half - 2) * (2 * half - 2));      // ground points of the square that get a weight; fewer means a tile around the new spot is not loaded
            bool complete = samples.Cells.Count >= expected && samples.Cells.Count > 0;
            ModLog.Verbose($"GroundOps.SampleShape(from={from:F1}, to={to:F1}, yaw={yawDelta:F0}, half={half}): {maps.Count} tile(s) found, {samples.Cells.Count} of about {expected} point(s), complete={complete}, edit range {samples.MinA:F2}..{samples.MaxA:F2} before the object's height");
            return complete ? samples : null;
        }

        /// <summary>Whether the shape fits at the object's new height (the game keeps edits within 8 m of the natural ground). Expected outcome: true when every footprint point fits at <paramref name="newY"/>.</summary>
        internal static bool ShapeFits(ShapeSamples samples, float newY)
        {
            bool fits = samples != null && GroundShapeRules.TryFit(samples.MinA, samples.MaxA, newY, out float y) && Mathf.Abs(y - newY) <= 0.05f;
            ModLog.Decision("ground shape", fits ? "fits" : "does not fit", $"edit range {(samples != null ? samples.MinA : 0f):F2}..{(samples != null ? samples.MaxA : 0f):F2}, objectY={newY:F2}");
            return fits;
        }

        /// <summary>Writes the shape around the new spot at the object's new height, then gives it the natural ground paint. Expected outcome: true when the edits were written and sent.</summary>
        internal static bool ApplyShape(ShapeSamples samples, Vector3 to, int half, float newY)
        {
            var views = new List<ZNetView>();
            Prepare(to, half * PaintReach * 1.2f, views);
            var touched = new HashSet<Heightmap>();
            int written = 0;
            foreach (ShapeCell cell in samples.Cells)
            {
                TerrainComp comp = cell.Map != null ? cell.Map.GetAndCreateTerrainCompiler() : null;
                if (comp == null || CompModifiedHeight == null) continue;
                var modified = CompModifiedHeight.GetValue(comp) as bool[];
                var level = CompLevelDelta.GetValue(comp) as float[];
                var smooth = CompSmoothDelta.GetValue(comp) as float[];
                if (modified == null || level == null || smooth == null || cell.Index >= level.Length) continue;
                float edit = GroundShapeRules.Edit(cell.A, newY, cell.Weight);
                modified[cell.Index] = edit != 0f;
                level[cell.Index] = edit;
                smooth[cell.Index] = 0f;
                touched.Add(cell.Map);
                written++;
            }
            foreach (Heightmap hm in touched)
            {
                try { CompSave?.Invoke(hm.GetAndCreateTerrainCompiler(), new object[] { false }); hm.Poke(); }
                catch (Exception e) { ModLog.Warn($"GroundOps.ApplyShape: could not save a terrain tile: {e.GetType().Name}: {e.Message}"); }
            }
            if (ClutterSystem.instance != null) ClutterSystem.instance.ResetGrass(to, half * PaintReach);
            Flush(views);
            bool painted = Run(GroundRules.OpName("Paint", half), to, half);
            ModLog.Decision("copy ground shape", written > 0 && painted ? "written" : "not written", $"to={to:F1}, objectY={newY:F2}, half side={half}, points written={written}, tiles={touched.Count}, painted={painted}");
            return written > 0 && painted;
        }

        static bool OldHeight(float x, float z, out float height)
        {
            int x0 = Mathf.FloorToInt(x), z0 = Mathf.FloorToInt(z);
            float fx = x - x0, fz = z - z0;
            bool ok = Heightmap.GetHeight(new Vector3(x0, 0f, z0), out float h00) & Heightmap.GetHeight(new Vector3(x0 + 1, 0f, z0), out float h10)
                    & Heightmap.GetHeight(new Vector3(x0, 0f, z0 + 1), out float h01) & Heightmap.GetHeight(new Vector3(x0 + 1, 0f, z0 + 1), out float h11);
            height = ok ? Mathf.Lerp(Mathf.Lerp(h00, h10, fx), Mathf.Lerp(h01, h11, fx), fz) : 0f;
            if (ModLog.IsDue("GroundOps.OldHeight", 2d)) ModLog.Every("GroundOps.OldHeight", 2d, $"GroundOps.OldHeight({x:F2}, {z:F2}): loaded={ok}, height={height:F2} (one of many per move)");
            return ok;
        }

        static bool NaturalHeight(Heightmap hm, Vector3 world, out float height)
        {
            height = 0f;
            bool ok = false;
            if (BaseHeightOf != null)
            {
                try
                {
                    var args = new object[] { world, 0f };
                    ok = (bool)BaseHeightOf.Invoke(hm, args);
                    height = (float)args[1];
                }
                catch (TargetInvocationException e) { ModLog.Warn($"GroundOps.NaturalHeight: the game's base height call failed at {world:F1}: {e.InnerException?.GetType().Name}: {e.InnerException?.Message}; no shape copied"); }
            }
            if (ModLog.IsDue("GroundOps.NaturalHeight", 2d)) ModLog.Every("GroundOps.NaturalHeight", 2d, $"GroundOps.NaturalHeight({world:F1}): found={ok}, height={height:F2} (one of many per move)");
            return ok;
        }
    }
}
