using System.Reflection;
using System.Text;
using KydlCore.Common;
using MoveIt.Core;
using UnityEngine;

namespace MoveIt.Testing.TestHooks
{
    /// <summary>DrakesTestLab hooks, part of <see cref="ModTestHooks"/>: the building pieces (WearNTear) of the picked location - support, height above the ground, health -
    /// before and after a move, to see why a moved ruin collapses (T-006i NEXT 3: StoneTowerRuins05 floated and fell apart after a green move in world2).</summary>
    internal static partial class ModTestHooks
    {
        static int _supportBaseline = -1;
        static MethodInfo _getSupport;
        static FieldInfo _supportField;
        static MethodInfo _materialProps;

        /// The pieces of the picked location within its exterior radius (+2 m) around its old spot (`atOld`) or where it stands now.
        /// `baseline: true` keeps the piece count, later calls report how many were lost since. Returns
        /// "pieces=N weak=K floating=F lost=L minRatio=0.12 (lowest NAME support/min, highest above ground NAME +h m)"; every piece goes to the log (Verbose) as one line.
        /// weak = support below the material's minSupport (the game breaks it), floating = more than 1.5 m above the ground under it.
        [TestHook("MoveIt.pickedSupport")]
        static string PickedSupport(bool atOld = false, bool baseline = false)
        {
            GameObject go = PickedObject();
            if (go == null || ZoneSystem.instance == null) return "nothing picked, or it is not loaded";
            Vector3 c = atOld ? _pickedStart : go.transform.position;
            float r = Mathf.Max(8f, _pickedRadius + 2f);
            int pieces = 0, weak = 0, floating = 0;
            float lowestRatio = float.MaxValue, highest = float.MinValue;
            string lowestName = "-", highestName = "-";
            var log = new StringBuilder();
            foreach (WearNTear w in Object.FindObjectsByType<WearNTear>(FindObjectsSortMode.None))
            {
                if (w == null) continue;
                Vector3 p = w.transform.position;
                if (new Vector2(p.x - c.x, p.z - c.z).magnitude > r) continue;
                pieces++;
                float support = SupportOf(w);
                float min = MinSupportOf(w);
                float above = p.y - ZoneSystem.instance.GetGroundHeight(p);
                float ratio = min > 0f ? support / min : float.NaN;
                if (!float.IsNaN(ratio) && ratio < 1f) weak++;
                if (above > 1.5f) floating++;
                if (!float.IsNaN(ratio) && ratio < lowestRatio) { lowestRatio = ratio; lowestName = w.name; }
                if (above > highest) { highest = above; highestName = w.name; }
                log.Append(Utils.GetPrefabName(w.gameObject)).Append(" at ").Append(p.x.ToString("0.0", C)).Append(',').Append(p.y.ToString("0.0", C)).Append(',').Append(p.z.ToString("0.0", C))
                   .Append(" support=").Append(support.ToString("0", C)).Append('/').Append(min.ToString("0", C)).Append(" above=").Append(above.ToString("0.0", C))
                   .Append(" health=").Append((w.GetHealthPercentage() * 100f).ToString("0", C)).Append("%; ");
            }
            if (baseline) _supportBaseline = pieces;
            int lost = _supportBaseline < 0 ? 0 : _supportBaseline - pieces;
            string summary = "pieces=" + pieces + " weak=" + weak + " floating=" + floating + " lost=" + lost
                             + " minRatio=" + (lowestRatio == float.MaxValue ? "-" : lowestRatio.ToString("0.00", C))
                             + " (lowest " + lowestName + ", highest above ground " + highestName + " +" + (highest == float.MinValue ? "-" : highest.ToString("0.0", C)) + " m)";
            ModLog.Verbose($"ModTestHooks.PickedSupport({_pickedName}, atOld={atOld}, baseline={baseline}, centre={c:F1}, radius={r:F0}): {summary} | {log}");
            return summary;
        }

        /// The current support of a piece (WearNTear.GetSupport when the game has it public, else its m_support field); NaN when neither exists.
        static float SupportOf(WearNTear w)
        {
            if (_getSupport == null && _supportField == null)
            {
                _getSupport = typeof(WearNTear).GetMethod("GetSupport", BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance, null, System.Type.EmptyTypes, null);
                _supportField = _getSupport == null ? typeof(WearNTear).GetField("m_support", BindingFlags.NonPublic | BindingFlags.Instance) : null;
                ModLog.Verbose($"ModTestHooks.SupportOf: GetSupport found={_getSupport != null}, m_support found={_supportField != null}");
            }
            try
            {
                if (_getSupport != null) return (float)_getSupport.Invoke(w, null);
                if (_supportField != null) return (float)_supportField.GetValue(w);
            }
            catch (TargetInvocationException ex)
            {
                ModLog.Warn($"ModTestHooks.SupportOf: {ex.GetType().FullName} ({ex.InnerException?.GetType().FullName}: {ex.InnerException?.Message}) on {w.name} - support unknown");
            }
            return float.NaN;
        }

        /// minSupport of the piece's material (the game's private GetMaterialProperties); NaN when it cannot be read.
        static float MinSupportOf(WearNTear w)
        {
            if (_materialProps == null) _materialProps = typeof(WearNTear).GetMethod("GetMaterialProperties", BindingFlags.NonPublic | BindingFlags.Instance);
            if (_materialProps == null) return float.NaN;
            object[] args = { 0f, 0f, 0f, 0f };
            try
            {
                _materialProps.Invoke(w, args);
            }
            catch (TargetInvocationException ex)
            {
                ModLog.Warn($"ModTestHooks.MinSupportOf: {ex.GetType().FullName} ({ex.InnerException?.GetType().FullName}: {ex.InnerException?.Message}) on {w.name} - minSupport unknown");
                return float.NaN;
            }
            return (float)args[1];
        }
    }
}
