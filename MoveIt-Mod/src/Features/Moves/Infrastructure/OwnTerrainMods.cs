using System.Collections.Generic;
using KydlCore.Common;
using MoveIt.Core;
using UnityEngine;

namespace MoveIt.Features.Moves.Infrastructure
{
    /// <summary>
    /// A moved location's own terrain modifiers are switched off while it stands away from its original spot (GroundShapeRules.OwnModifiersOff): the ground shape was copied, so the
    /// flatten / smooth objects of the prefab (children of the location proxy, they move with it) must not shape it again. The switch is a flag in the proxy's ZDO, so every client,
    /// every zone reload and every later session reads the same state; a Harmony patch (Integrations/Harmony/MovedLocationTerrainModifiersPatch) asks it.
    /// </summary>
    internal static class OwnTerrainMods
    {
        internal const string Key = "MoveIt.ownTerrainModsOff";

        /// <summary>Modifier -> the network view of the location proxy that holds it (null when it belongs to no location). Cleared when it grows large: a lookup is cheap to redo.</summary>
        static readonly Dictionary<TerrainModifier, ZNetView> Owners = new Dictionary<TerrainModifier, ZNetView>();
        static readonly Dictionary<TerrainModifier, float> FirstSeen = new Dictionary<TerrainModifier, float>();
        static readonly HashSet<TerrainModifier> Settled = new HashSet<TerrainModifier>();
        const float SettleSeconds = 10f;
        const int MaxCached = 2048;
        static int Described;

        /// <summary>The names of the parents of a transform, nearest first, at most 6 (diagnosis: where does a modifier of a location sit in the hierarchy).</summary>
        static string ParentChain(Transform t)
        {
            string chain = "";
            int depth = 0;
            for (Transform p = t.parent; p != null && depth < 6; p = p.parent, depth++) chain += p.name + (p.GetComponent<LocationProxy>() != null ? "[proxy]" : "") + "<";
            string result = chain.Length == 0 ? "<root>" : chain;
            ModLog.Verbose($"OwnTerrainMods.ParentChain({t.name}): {result}");
            return result;
        }

        /// <summary>Diagnosis text for one modifier: the proxy found above it now, its own ZNetView, the flag, the cached owner. Expected outcome: a short text.</summary>
        internal static string Describe(TerrainModifier modifier)
        {
            LocationProxy proxy = modifier.GetComponentInParent<LocationProxy>();
            ZNetView view = proxy != null ? proxy.GetComponent<ZNetView>() : null;
            ZDO zdo = view != null && view.IsValid() ? view.GetZDO() : null;
            bool cached = Owners.TryGetValue(modifier, out ZNetView owner);
            string text = $"[proxy={proxy != null} view={view != null} zdo={zdo != null} flag={(zdo != null ? zdo.GetInt(Key, 0) : -1)} cached={cached}/{owner != null} settled={Settled.Contains(modifier)} root={modifier.transform.root.name}]";
            ModLog.Verbose($"OwnTerrainMods.Describe({modifier.name}): returns {text}");
            return text;
        }

        /// <summary>Server: sets or clears the flag of a location. Expected outcome: true when the ZDO holds the wanted state afterwards.</summary>
        internal static bool Set(ZDO zdo, bool off)
        {
            zdo.Set(Key, off ? 1 : 0);
            bool holds = (zdo.GetInt(Key, 0) != 0) == off;
            ModLog.State("own terrain modifiers", off ? "on" : "off", off ? "off" : "on", $"location {zdo.m_uid}, ZDO holds it={holds}");
            return holds;
        }

        /// <summary>Per modifier on every terrain tile rebuild: true when the modifier belongs to a location whose own modifiers are off. Expected outcome: false for anything else (the common case, no work).</summary>
        internal static bool IsOff(TerrainModifier modifier)
        {
            bool off = false;
            if (modifier != null)
            {
                bool known = Owners.TryGetValue(modifier, out ZNetView view);
                // The modifier is first seen in Awake, while LocationProxy.SpawnLocation is still instantiating the prefab: the parent (the proxy) is set only afterwards,
                // so a "no proxy" answer is only trusted after SettleSeconds.
                if (known && view == null && !Settled.Contains(modifier))
                {
                    // look again at every call until SettleSeconds have passed, and once more when they have (then the answer is final)
                    known = false;
                    if (FirstSeen.TryGetValue(modifier, out float seen) && Time.time - seen >= SettleSeconds) Settled.Add(modifier);
                }
                if (!known)
                {
                    if (Owners.Count >= MaxCached) { Owners.Clear(); FirstSeen.Clear(); Settled.Clear(); }
                    LocationProxy proxy = modifier.GetComponentInParent<LocationProxy>();
                    view = proxy != null ? proxy.GetComponent<ZNetView>() : null;
                    if (!FirstSeen.ContainsKey(modifier)) FirstSeen[modifier] = Time.time;
                    if (view != null) Settled.Add(modifier);
                    Owners[modifier] = view;
                    if (Described < 60)
                    {
                        Described++;
                        ModLog.Info($"OwnTerrainMods: modifier '{modifier.name}' at {modifier.transform.position:F0} first seen - parents={ParentChain(modifier.transform)}, in a location proxy={proxy != null}, own ZNetView={modifier.GetComponentInParent<ZNetView>() != null}, level={modifier.m_level} r={modifier.m_levelRadius:F1}, smooth={modifier.m_smooth} r={modifier.m_smoothRadius:F1}, player modification={modifier.m_playerModifiction} ({Described}/60 described)");
                    }
                }
                ZDO zdo = view != null && view.IsValid() ? view.GetZDO() : null;
                off = zdo != null && zdo.GetInt(Key, 0) != 0;
            }
            if (off && ModLog.IsDue("OwnTerrainMods.IsOff", 2d)) ModLog.Every("OwnTerrainMods.IsOff", 2d, $"OwnTerrainMods.IsOff({modifier.name}): own modifier of a moved location ignored (one line per 2 s)");
            return off;
        }
    }
}
