using KydlCore.Common;
using MoveIt.Bootstrap;
using MoveIt.Core;
using MoveIt.Features.Example.Infrastructure;
using MoveIt.Features.Moves.Application;
using MoveIt.Features.Moves.Infrastructure;
using MoveIt.Features.Tool.Infrastructure;
using MoveIt.Presentation.Hub.Commands;
using MoveIt.Presentation.Hub.Registration;
using UnityEngine;

namespace MoveIt.Testing.TestHooks
{
    /// <summary>DrakesTestLab hooks, part of <see cref="ModTestHooks"/>: Ground checks of the picked object's old and new spot: void-point and ground-height baselines, the natural-height scan, the ground ops.</summary>
    internal static partial class ModTestHooks
    {
        static int _holesBaseline = -1;

        /// Counts the void points (see pickedHoles) of the picked object's footprint where it stands NOW and keeps the number: a location may have a hole of its own (a shaft, a pit), so the new spot is compared with this number, not with zero.
        [TestHook("MoveIt.holesBaseline")]
        static string HolesBaseline()
        {
            string r = PickedHoles(false, 0);
            _holesBaseline = r.StartsWith("result ") ? int.Parse(r.Split(' ')[1], C) : -1;
            ModLog.Verbose($"ModTestHooks.HolesBaseline: {r} -> baseline {_holesBaseline}");
            return "baseline " + _holesBaseline + " (" + r + ")";
        }

        /// The void points at the picked object's new spot against the baseline taken before the move: "result ok" when there are no more than before, "result worse" with the numbers otherwise.
        [TestHook("MoveIt.holesVsBaseline")]
        static string HolesVsBaseline()
        {
            string r = PickedHoles(false, 0);
            if (_holesBaseline < 0 || !r.StartsWith("result ")) return "result unknown (baseline " + _holesBaseline + ", now: " + r + ")";
            int now = int.Parse(r.Split(' ')[1], C);
            string verdict = now <= _holesBaseline ? "result ok (" + now + " holes now, " + _holesBaseline + " before the move)" : "result worse (" + now + " holes now, " + _holesBaseline + " before the move)";
            ModLog.Verbose($"ModTestHooks.HolesVsBaseline: {verdict}");
            return verdict;
        }

        /// Ground against the world generator at (picked start or picked now) + dx, dz (0.0 = natural), and the plants within `radius` there, "natural=0.0 plants=5".
        [TestHook("MoveIt.pickedGround")]
        static string PickedGround(bool atOld = false, double dx = 0, double dz = 0, double radius = 10)
        {
            string r = PickedGroundCore(atOld, dx, dz, radius);
            ModLog.Verbose($"ModTestHooks.PickedGround(atOld={atOld}, dx={dx:F0}, dz={dz:F0}, radius={radius:F0}) for {_pickedName}: {r}");
            return r;
        }

        static float _groundBaseline = float.NaN;

        static float NaturalOf(string groundText)
        {
            int i = groundText.IndexOf("natural=", System.StringComparison.Ordinal);
            if (i < 0) return float.NaN;
            string s = groundText.Substring(i + 8).Split(' ')[0];
            return float.TryParse(s, System.Globalization.NumberStyles.Float, C, out float v) ? v : float.NaN;
        }

        /// Keeps the ground height (against the world generator) of the picked object's spot where it stands now: some locations sit on ground their own terrain work raised (AncientUpgradeStation: +3.0 m), so the old spot is judged against this, not against zero.
        [TestHook("MoveIt.groundBaseline")]
        static string GroundBaseline()
        {
            string r = PickedGroundCore(true, 0, 0, 10);
            _groundBaseline = NaturalOf(r);
            ModLog.Verbose($"ModTestHooks.GroundBaseline for {_pickedName}: {r} -> {_groundBaseline:F1}");
            return "baseline natural=" + _groundBaseline.ToString("0.0", C) + " (" + r + ")";
        }

        /// The old spot after the move: "within=yes" when it is natural ground (as pickedGround says) or no higher / lower than it was before the move (baseline), else "within=no" with both numbers.
        [TestHook("MoveIt.oldSpotVsBaseline")]
        static string OldSpotVsBaseline()
        {
            string r = PickedGroundCore(true, 0, 0, 10);
            float now = NaturalOf(r);
            string verdict = r;
            if (!r.Contains("within=yes") && !float.IsNaN(now) && !float.IsNaN(_groundBaseline))
                verdict = Mathf.Abs(now - _groundBaseline) <= 1.5f ? r.Replace("within=no", "within=yes") + " (same as before the move: baseline " + _groundBaseline.ToString("0.0", C) + ")"
                                                                    : r + " (before the move: " + _groundBaseline.ToString("0.0", C) + ")";
            ModLog.Verbose($"ModTestHooks.OldSpotVsBaseline for {_pickedName}: {verdict}");
            return verdict;
        }

        static string PickedGroundCore(bool atOld, double dx, double dz, double radius)
        {
            GameObject go = PickedObject();
            if (go == null || ZoneSystem.instance == null || WorldGenerator.instance == null) return "nothing picked, or no world";
            Vector3 c = (atOld ? _pickedStart : go.transform.position) + new Vector3((float)dx, 0f, (float)dz);
            float natural = ZoneSystem.instance.GetGroundHeight(c) - WorldGenerator.instance.GetHeight(c.x, c.z);
            int plants = 0;
            foreach (ZNetView v in Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None))
            {
                if (v == null || !v.IsValid() || v.GetComponent<Piece>() != null || v.GetComponent<LocationProxy>() != null) continue;
                if (v.GetComponent<TreeBase>() == null && v.GetComponent<Pickable>() == null && v.GetComponent<Destructible>() == null && v.GetComponent<MineRock5>() == null && v.GetComponent<MineRock>() == null) continue;
                Vector3 d = v.transform.position - c;
                if (new Vector2(d.x, d.z).magnitude <= radius) plants++;
            }
            // the world generator's height is not the heightmap's in every biome (swamp ground lies a constant 10-16 m lower): judge against the offset 60 m around the spot
            var ring = new System.Collections.Generic.List<float>();
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                Vector3 q = c + new Vector3(Mathf.Cos(a) * 30f, 0f, Mathf.Sin(a) * 30f);
                // a point in a zone that is not loaded has no heightmap: its "ground" is the generator's own height (0.0) and would skew the reference
                float ringHeight;
                if (!Heightmap.GetHeight(q, out ringHeight))
                {
                    continue;
                }
                ring.Add(ringHeight - WorldGenerator.instance.GetHeight(q.x, q.z));
            }
            if (ring.Count == 0)
            {
                return "natural=" + natural.ToString("0.0", C) + " ring=none (no loaded zone around) plants=" + plants + " within=no";
            }
            ring.Sort();
            float offset = ring[ring.Count / 2];
            float rel = natural - offset;
            return "natural=" + (System.Math.Round(natural, 1) + 0d).ToString("0.0", C) + " ring=" + (System.Math.Round(offset, 1) + 0d).ToString("0.0", C) + " plants=" + plants
                   + (System.Math.Abs(rel) <= 1.5f ? " within=yes" : " within=no");
        }
        /// Height of the ground against the world generator at 0, 4, 8, 12, 20, 30 m east of the picked object (or of its old spot): "r0=-12.2 r4=..." - shows how far a carved pit reaches.
        [TestHook("MoveIt.pickedScan")]
        static string PickedScan(bool atOld = false)
        {
            GameObject go = PickedObject();
            if (go == null || ZoneSystem.instance == null || WorldGenerator.instance == null) return "nothing picked, or no world";
            Vector3 c = atOld ? _pickedStart : go.transform.position;
            string s = "";
            foreach (float d in new[] { 0f, 4f, 8f, 12f, 20f, 30f })
            {
                Vector3 p = c + new Vector3(d, 0f, 0f);
                float dh = ZoneSystem.instance.GetGroundHeight(p) - WorldGenerator.instance.GetHeight(p.x, p.z);
                s += "r" + d.ToString("0", C) + "=" + (System.Math.Round(dh, 1) + 0d).ToString("0.0", C) + " ";
            }
            return s.Trim();
        }

        /// The ground ops of the mod are made and registered (ObjectDB knows the level / paint ops by name).
        [TestHook("MoveIt.groundOps")]
        static string GroundOpsReady()
        {
            bool known = ObjectDB.instance != null && ObjectDB.instance.TryGetTerrainOp("MoveIt_Level_9", out TerrainOp op) && op != null;
            return GroundOps.OpCount + " made, level 9 registered=" + known;
        }
    }
}
