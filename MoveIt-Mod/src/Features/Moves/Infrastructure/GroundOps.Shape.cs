using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using MoveIt.Core;
using MoveIt.Features.Moves.Domain;
using UnityEngine;

namespace MoveIt.Features.Moves.Infrastructure
{
    /// <summary>
    /// The ground SHAPE of a moved location goes with it (user 2026-12-04, GroundShapeRules): the heights around the old spot are read first (before the old spot is restored),
    /// then written around the new spot as terrain edits relative to the new spot's natural ground, at the height the object is dropped at. The game keeps an edit within 8 m of the
    /// natural height; edits beyond that (the mod's wide edits) are exempted from that final clamp by Integrations/Harmony/TerrainWideEditsPatch.
    /// </summary>
    internal static partial class GroundOps
    {
        static readonly MethodInfo BaseHeightOf = AccessTools.Method(typeof(Heightmap), "GetWorldBaseHeight");

        /// <summary>One ground point of the new square: its tile and index, the edit it wants before the object's height is added (a), and how much of the shape it gets (weight).</summary>
        internal readonly struct ShapeCell
        {
            internal ShapeCell(Heightmap map, int index, float a, float weight, Vector3 world, float natural) { Map = map; Index = index; A = a; Weight = weight; World = world; Natural = natural; }
            /// <summary>The ground point in world space (y unused) and the new spot's natural height there (for the check after the edit).</summary>
            internal Vector3 World { get; }
            internal float Natural { get; }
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
                        samples.Cells.Add(new ShapeCell(hm, y * pitch + x, a, weight, new Vector3(wx, 0f, wz), natural));
                        if (weight >= 1f) { samples.MinA = Mathf.Min(samples.MinA, a); samples.MaxA = Mathf.Max(samples.MaxA, a); }
                    }
            }
            int expected = (int)(0.95f * (2 * half - 2) * (2 * half - 2));      // ground points of the square that get a weight; fewer means a tile around the new spot is not loaded
            bool complete = samples.Cells.Count >= expected && samples.Cells.Count > 0;
            ModLog.Verbose($"GroundOps.SampleShape(from={from:F1}, to={to:F1}, yaw={yawDelta:F0}, half={half}): {maps.Count} tile(s) found, {samples.Cells.Count} of about {expected} point(s), complete={complete}, edit range {samples.MinA:F2}..{samples.MaxA:F2} before the object's height");
            return complete ? samples : null;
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
            LastShape = samples; LastShapeY = newY; LastShapeCentre = to; CheckShapeAt = Time.time + 3f;
            ModLog.Decision("copy ground shape", written > 0 && painted ? "written" : "not written", $"to={to:F1}, objectY={newY:F2}, half side={half}, points written={written}, tiles={touched.Count}, painted={painted}");
            return written > 0 && painted;
        }

        static ShapeSamples LastShape;
        static float LastShapeY, CheckShapeAt;
        static Vector3 LastShapeCentre;

        /// <summary>
        /// Every frame (Plugin.Update): 3 s after a shape was written, compares the ground the game really has with the ground that was meant, so a log shows whether the edit arrived
        /// (diag6: pieces were still 1 to 7 m off the new ground). Expected outcome: the number of ground points checked this frame (0 when nothing is due).
        /// </summary>
        internal static int TickShapeCheck()
        {
            int checkedPoints = 0;
            if (LastShape != null && Time.time >= CheckShapeAt)
            {
                ShapeSamples s = LastShape;
                LastShape = null;
                int off = 0;
                float worst = 0f, sum = 0f;
                Vector3 worstAt = LastShapeCentre;
                float worstWanted = 0f, worstActual = 0f;
                foreach (ShapeCell c in s.Cells)
                {
                    if (c.Weight < 1f || !Heightmap.GetHeight(c.World, out float actual)) continue;
                    float wanted = c.Natural + GroundShapeRules.Edit(c.A, LastShapeY, 1f);
                    float err = Mathf.Abs(actual - wanted);
                    checkedPoints++;
                    sum += err;
                    if (err > 0.5f) off++;
                    if (err > worst) { worst = err; worstAt = c.World; worstWanted = wanted; worstActual = actual; }
                }
                int modsNear = 0, modsOff = 0;
                string modNames = "";
                foreach (TerrainModifier m in TerrainModifier.GetAllInstances())
                {
                    if (m == null || new Vector2(m.transform.position.x - LastShapeCentre.x, m.transform.position.z - LastShapeCentre.z).magnitude > 40f) continue;
                    modsNear++;
                    if (OwnTerrainMods.IsOff(m)) modsOff++;
                    if (modsNear <= 6) modNames += m.name + "@" + (m.transform.position - LastShapeCentre).ToString("F0") + (m.m_level ? " L" + m.m_levelRadius.ToString("F0") : "") + (m.m_smooth ? " S" + m.m_smoothRadius.ToString("F0") : "") + " " + OwnTerrainMods.Describe(m) + "; ";
                }
                ModLog.Decision("ground shape check", off == 0 ? "as meant" : "differs", $"checked={checkedPoints}, off by more than 0.5 m={off}, mean error={(checkedPoints > 0 ? sum / checkedPoints : 0f):F2} m, worst={worst:F2} m at {worstAt - LastShapeCentre:F1} from the centre (wanted {worstWanted:F2}, got {worstActual:F2}), terrain modifiers within 40 m={modsNear} (ignored={modsOff}): {modNames}");
            }
            if (RuleLog.IsOn()) ModLog.Every("GroundOps.TickShapeCheck", 2d, $"GroundOps.TickShapeCheck: returns {checkedPoints}, check pending={LastShape != null}");
            return checkedPoints;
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
