using KydlCore.Common;
using MoveIt.Core;
using MoveIt.Features.Moves.Application;
using UnityEngine;

namespace MoveIt.Testing.TestHooks
{
    /// <summary>DrakesTestLab hooks, part of <see cref="ModTestHooks"/>: putting the picked location back on its original spot at the end of a spot test, and checking that it is back.</summary>
    internal static partial class ModTestHooks
    {
        /// Sends a Reset for the picked object (D-009 / D-028: back to the spot it had before its first move, level ground on). Returns "sent" or why not.
        /// Why (Claude-Agent-4, godrep / godrep2 2026-12-03): the spot tests never moved the location back, so a repeat in one session moved the same ruin
        /// 46-80 m further each time (CharredRuins2 519 -> 565 -> 629 -> 697 -> 765); in the 5th round it stood more than 200 m from the map data spot and locationNear timed out.
        [TestHook("MoveIt.pickedReset")]
        static string PickedReset()
        {
            GameObject go = PickedObject();
            if (go == null)
            {
                ModLog.Verbose("ModTestHooks.PickedReset: nothing picked, or it is not loaded");
                return "nothing picked, or it is not loaded";
            }
            string r = SendOp(MoveOp.Reset, go, _pickedLevel, Vector3.zero, true);
            ModLog.Verbose($"ModTestHooks.PickedReset({_pickedName} at {go.transform.position:F1}): {r}");
            return r;
        }

        /// "home d=0.3" when the picked location stands within `tolerance` m (x/z) of the nearest instance of its prefab in the game's own list (ZoneSystem.m_locationInstances,
        /// which a move does not change), else "away d=... (at x,z, home x,z)". For a picked object that is not a location: "no location".
        [TestHook("MoveIt.pickedHome")]
        static string PickedHome(double tolerance = 1)
        {
            GameObject go = PickedObject();
            ZoneSystem zs = ZoneSystem.instance;
            if (go == null || zs == null) return "nothing picked, or it is not loaded";
            Vector3 at = go.transform.position;
            float best = float.MaxValue;
            Vector3 home = Vector3.zero;
            foreach (var kv in zs.m_locationInstances)
            {
                if (kv.Value.m_location == null || !string.Equals(kv.Value.m_location.m_prefabName, _pickedName, System.StringComparison.OrdinalIgnoreCase)) continue;
                Vector3 q = kv.Value.m_position;
                float d = new Vector2(q.x - at.x, q.z - at.z).magnitude;
                if (d < best) { best = d; home = q; }
            }
            if (best == float.MaxValue)
            {
                ModLog.Verbose($"ModTestHooks.PickedHome: {_pickedName} is not in the game's location list");
                return "no location";
            }
            string where = " (at " + at.x.ToString("0.0", C) + "," + at.z.ToString("0.0", C) + ", home " + home.x.ToString("0.0", C) + "," + home.z.ToString("0.0", C) + ")";
            string r = (best <= tolerance ? "home d=" : "away d=") + best.ToString("0.0", C) + where;
            ModLog.Verbose($"ModTestHooks.PickedHome({_pickedName}): {r}");
            return r;
        }
    }
}
