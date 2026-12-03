using System.Collections.Generic;
using System.Reflection;
using System.Text;
using HarmonyLib;
using KydlCore.Common;
using MoveIt.Core;
using MoveIt.Integrations.Harmony;
using UnityEngine;

namespace MoveIt.Testing.TestHooks
{
    /// <summary>DrakesTestLab hooks, part of <see cref="ModTestHooks"/>: diagnosis of two open T-006i problems (Claude-Agent-4 2026-12-03).
    /// 1) Which building pieces of a moved location the game destroys and why (StoneTowerRuins05 lost 9 ground-row pieces within 2 s of a move):
    ///    the Harmony prefix PieceDeathDiagPatch on WearNTear.Destroy, switched on only by the test hook, logs each destroyed piece with its support and the ground under it.
    /// 2) What still shapes the ground at the old spot of a moved location (SwampWell1: its 13 m pit comes back as -3 m): TerrainModifier objects and hoe-style terrain edits near it.</summary>
    internal static partial class ModTestHooks
    {
        static int _pieceDeaths, _pieceDeathsNoHit;
        static readonly List<string> _pieceDeathLines = new List<string>();

        /// Switches the piece-death log on (`on: true`, counters back to 0) or off. Returns "piece death log on" / "off".
        [TestHook("MoveIt.pieceDeathLog")]
        static string PieceDeathLog(bool on = true)
        {
            if (on)
            {
                _pieceDeaths = 0; _pieceDeathsNoHit = 0; _pieceDeathLines.Clear();
                PieceDeathDiagPatch.Listener = OnPieceDestroy;
                ModLog.Info("ModTestHooks.PieceDeathLog: on (Integrations/Harmony/PieceDeathDiagPatch)");
                return "piece death log on";
            }
            PieceDeathDiagPatch.Listener = null;
            ModLog.Info($"ModTestHooks.PieceDeathLog: off after {_pieceDeaths} death(s)");
            return "piece death log off";
        }

        /// How many moved pieces have unlimited support right now (SupportGrace, user 2026-12-03): "in grace N".
        [TestHook("MoveIt.supportGrace")]
        static string SupportGraceNow()
        {
            string r = "in grace " + Features.Moves.Infrastructure.SupportGrace.Count;
            ModLog.Verbose($"ModTestHooks.SupportGraceNow: {r}");
            return r;
        }

        /// "deaths=N noHit=K | NAME rel x,y,z support s/min above a hit TYPE; ..." (first 12 pieces) since the log was switched on.
        [TestHook("MoveIt.pieceDeaths")]
        static string PieceDeaths()
        {
            string r = "deaths=" + _pieceDeaths + " noHit=" + _pieceDeathsNoHit + " | " + string.Join("; ", _pieceDeathLines.GetRange(0, Mathf.Min(12, _pieceDeathLines.Count)));
            ModLog.Verbose($"ModTestHooks.PieceDeaths: {r}");
            return r;
        }

        static void OnPieceDestroy(WearNTear __instance, HitData hitData)
        {
            if (__instance == null) return;
            _pieceDeaths++;
            if (hitData == null) _pieceDeathsNoHit++;
            Vector3 p = __instance.transform.position;
            float ground = ZoneSystem.instance != null ? ZoneSystem.instance.GetGroundHeight(p) : float.NaN;
            GameObject picked = PickedObject();
            Vector3 rel = picked != null ? p - picked.transform.position : p;
            string hit = hitData == null ? "none (support / wear)" : hitData.m_hitType + " dmg=" + hitData.GetTotalDamage().ToString("0", C);
            var st = new System.Diagnostics.StackTrace(2, false);
            var callers = new StringBuilder();
            for (int i = 0; i < Mathf.Min(4, st.FrameCount); i++)
            {
                MethodBase m = st.GetFrame(i).GetMethod();
                if (m != null) callers.Append(m.DeclaringType?.Name).Append('.').Append(m.Name).Append(' ');
            }
            string line = Utils.GetPrefabName(__instance.gameObject) + " rel " + rel.x.ToString("0.0", C) + "," + rel.y.ToString("0.0", C) + "," + rel.z.ToString("0.0", C)
                          + " support " + SupportOf(__instance).ToString("0", C) + "/" + MinSupportOf(__instance).ToString("0", C)
                          + " above " + (p.y - ground).ToString("0.0", C) + " hit " + hit;
            _pieceDeathLines.Add(line);
            ModLog.Info($"ModTestHooks.OnPieceDestroy: {line} at {p:F1}, health {__instance.GetHealthPercentage() * 100f:F0}%, callers {callers}");
        }

        /// What shapes the ground within `radius` m (0 = exterior radius + 10) of the picked object's old spot (`atOld`) or where it stands now:
        /// every TerrainModifier (name, offset, level / smooth settings, owner object) and the number of terrain-edit points (hoe-style TerrainComp height changes).
        /// Returns "mods=N [...] edits=K"; the full list goes to the log.
        [TestHook("MoveIt.terrainModsNear")]
        static string TerrainModsNear(bool atOld = true, double radius = 0)
        {
            GameObject go = PickedObject();
            if (go == null) return "nothing picked, or it is not loaded";
            Vector3 c = atOld ? _pickedStart : go.transform.position;
            float r = radius > 0 ? (float)radius : _pickedRadius + 10f;
            var names = new List<string>();
            var log = new StringBuilder();
            foreach (TerrainModifier m in TerrainModifier.GetAllInstances())
            {
                if (m == null) continue;
                Vector3 q = m.transform.position;
                Vector3 d = q - c;
                if (new Vector2(d.x, d.z).magnitude > r) continue;
                string owner = m.transform.root != null ? m.transform.root.name : "-";
                names.Add(owner + "/" + m.name);
                log.Append(owner).Append('/').Append(m.name).Append(" rel ").Append(d.x.ToString("0.0", C)).Append(',').Append(d.y.ToString("0.0", C)).Append(',').Append(d.z.ToString("0.0", C))
                   .Append(" level=").Append(m.m_level).Append(" r=").Append(m.m_levelRadius.ToString("0.0", C)).Append(" off=").Append(m.m_levelOffset.ToString("0.0", C))
                   .Append(" smooth=").Append(m.m_smooth).Append(" sr=").Append(m.m_smoothRadius.ToString("0.0", C)).Append(" square=").Append(m.m_square)
                   .Append(" net=").Append(m.GetComponent<ZNetView>() != null).Append("; ");
            }
            int edits = CountTerrainEdits(c, r);
            string res = "mods=" + names.Count + " [" + string.Join(", ", names.GetRange(0, Mathf.Min(6, names.Count))) + "] edits=" + edits;
            ModLog.Verbose($"ModTestHooks.TerrainModsNear({_pickedName}, atOld={atOld}, centre={c:F1}, radius={r:F0}): {res} | {log}");
            return res;
        }

        /// Where the ground height at the picked object's old spot (`atOld`) or its spot now comes from, at 0 / 4 / 8 / 12 m east: "d0 ray=.. map=.. gen=.. | ..."
        /// (ray = ZoneSystem.GetGroundHeight, map = Heightmap.GetHeight, gen = WorldGenerator.GetHeight, all minus gen except gen itself) and every TerrainModifier
        /// within 80 m whose level + smooth radius reaches the spot (SwampWell1: a 3 m bowl stays after the move with no modifier and no edit within 20 m).
        [TestHook("MoveIt.groundSources")]
        static string GroundSources(bool atOld = true)
        {
            GameObject go = PickedObject();
            if (go == null || ZoneSystem.instance == null || WorldGenerator.instance == null) return "nothing picked, or no world";
            Vector3 c = atOld ? _pickedStart : go.transform.position;
            var sb = new StringBuilder();
            foreach (float d in new[] { 0f, 4f, 8f, 12f })
            {
                Vector3 p = c + new Vector3(d, 0f, 0f);
                float gen = WorldGenerator.instance.GetHeight(p.x, p.z);
                float ray = ZoneSystem.instance.GetGroundHeight(p) - gen;
                string map = Heightmap.GetHeight(p, out float mh) ? (mh - gen).ToString("0.0", C) : "none";
                sb.Append('d').Append(d.ToString("0", C)).Append(" ray=").Append(ray.ToString("0.0", C)).Append(" map=").Append(map).Append(" gen=").Append(gen.ToString("0.0", C))
                  .Append(" biome=").Append(WorldGenerator.instance.GetBiome(p)).Append(" | ");
            }
            var reach = new List<string>();
            foreach (TerrainModifier m in TerrainModifier.GetAllInstances())
            {
                if (m == null) continue;
                Vector3 q = m.transform.position;
                float dist = new Vector2(q.x - c.x, q.z - c.z).magnitude;
                float r = Mathf.Max(m.m_level ? m.m_levelRadius : 0f, m.m_smooth ? m.m_smoothRadius : 0f);
                if (dist > 80f || dist > r + 12f) continue;
                reach.Add((m.transform.root != null ? m.transform.root.name : "-") + "/" + m.name + " " + dist.ToString("0", C) + " m (r " + r.ToString("0.0", C) + ", level=" + m.m_level + " off " + m.m_levelOffset.ToString("0.0", C) + ", smooth=" + m.m_smooth + ")");
            }
            string res = sb.ToString() + "reaching mods=" + reach.Count + (reach.Count > 0 ? " [" + string.Join("; ", reach) + "]" : "");
            ModLog.Verbose($"ModTestHooks.GroundSources({_pickedName}, atOld={atOld}, centre={c:F1}): {res}");
            return res;
        }

        static readonly FieldInfo DiagModifiedHeight = AccessTools.Field(typeof(TerrainComp), "m_modifiedHeight");

        static int CountTerrainEdits(Vector3 c, float r)
        {
            var maps = new List<Heightmap>();
            Heightmap.FindHeightmap(c, r, maps);
            int n = 0;
            foreach (Heightmap hm in maps)
            {
                TerrainComp comp = hm != null ? TerrainComp.FindTerrainCompiler(hm.transform.position) : null;
                bool[] modified = comp != null && DiagModifiedHeight != null ? DiagModifiedHeight.GetValue(comp) as bool[] : null;
                if (modified == null) continue;
                int pitch = hm.m_width + 1;
                for (int y = 0; y < pitch; y++)
                    for (int x = 0; x < pitch; x++)
                    {
                        if (!modified[y * pitch + x]) continue;
                        float wx = hm.transform.position.x + (x - hm.m_width / 2) * hm.m_scale;
                        float wz = hm.transform.position.z + (y - hm.m_width / 2) * hm.m_scale;
                        if (new Vector2(wx - c.x, wz - c.z).magnitude <= r) n++;
                    }
            }
            return n;
        }
    }
}
