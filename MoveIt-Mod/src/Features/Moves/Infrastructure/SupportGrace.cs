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
    /// Unlimited support while a building is being moved (user 2026-12-03). A moved piece gets WearNTear.m_noSupportWear = false (the game's name is inverted: true makes UpdateWear
    /// check support and damage the piece, false skips it - lab run diag3 showed 63 deaths with true) until <see cref="SupportRules.GraceSeconds"/> after its last move; then its own setting comes back and its support is recalculated
    /// on the ground that is there by then. Why: a location's pieces were moved and their support recalculated before the new spot was levelled and its terrain
    /// collider rebuilt, so they found no ground and 114 of 382 pieces of StoneTowerRuins05 fell (lab run diag2). Runs on every peer for its loaded copies.
    /// </summary>
    internal static class SupportGrace
    {
        sealed class Entry { internal bool Original; internal float Until; }

        static readonly Dictionary<WearNTear, Entry> Active = new Dictionary<WearNTear, Entry>();
        static readonly List<WearNTear> Ended = new List<WearNTear>();
        static readonly MethodInfo ClearCache = AccessTools.Method(typeof(WearNTear), "ClearCachedSupport");

        /// <summary>Pieces in grace right now (test hooks and the log read it).</summary>
        internal static int Count => Active.Count;

        /// <summary>Starts (or extends) the grace of every WearNTear on the moved object. Expected outcome: the number of pieces now in grace from this object.</summary>
        internal static int Begin(GameObject moved)
        {
            int n = 0;
            float now = Time.time;
            foreach (WearNTear w in moved.GetComponentsInChildren<WearNTear>())
            {
                if (!Active.TryGetValue(w, out Entry e))
                {
                    e = new Entry { Original = w.m_noSupportWear, Until = 0f };
                    Active[w] = e;
                    w.m_noSupportWear = false; // the game's name is inverted: true = UpdateWear checks support and damages (IL_012e), false = no support damage
                }
                e.Until = SupportRules.GraceUntil(now, e.Until);
                n++;
            }
            ModLog.Verbose($"SupportGrace.Begin({moved.name}): {n} piece(s) in grace until {now + SupportRules.GraceSeconds:F1} (in grace now: {Active.Count})");
            return n;
        }

        /// <summary>Every frame (Plugin.Update): ends the grace that is over. Expected outcome: the number of pieces whose grace ended this frame.</summary>
        internal static int Tick()
        {
            int ended = 0;
            if (Active.Count > 0)
            {
                float now = Time.time;
                Ended.Clear();
                foreach (KeyValuePair<WearNTear, Entry> kv in Active)
                    if (kv.Key == null || now >= kv.Value.Until) Ended.Add(kv.Key);
                int restored = 0;
                foreach (WearNTear w in Ended)
                {
                    Entry e = Active[w];
                    Active.Remove(w);
                    if (w == null) continue;
                    w.m_noSupportWear = e.Original;
                    ClearCache?.Invoke(w, null);
                    restored++;
                }
                ended = Ended.Count;
                if (ended > 0) ModLog.Verbose($"SupportGrace.Tick: grace over for {ended} piece(s) ({restored} still loaded: own setting back, support recalculated), {Active.Count} left");
            }
            if (RuleLog.IsOn()) ModLog.Every("SupportGrace.Tick", 2d, $"SupportGrace.Tick: returns {ended}, in grace {Active.Count}");
            return ended;
        }
    }
}
