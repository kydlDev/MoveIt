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
        const int MaxCached = 2048;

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
                if (!Owners.TryGetValue(modifier, out ZNetView view))
                {
                    if (Owners.Count >= MaxCached) Owners.Clear();
                    LocationProxy proxy = modifier.GetComponentInParent<LocationProxy>();
                    view = proxy != null ? proxy.GetComponent<ZNetView>() : null;
                    Owners[modifier] = view;
                }
                ZDO zdo = view != null && view.IsValid() ? view.GetZDO() : null;
                off = zdo != null && zdo.GetInt(Key, 0) != 0;
            }
            if (off && ModLog.IsDue("OwnTerrainMods.IsOff", 2d)) ModLog.Every("OwnTerrainMods.IsOff", 2d, $"OwnTerrainMods.IsOff({modifier.name}): own modifier of a moved location ignored (one line per 2 s)");
            return off;
        }
    }
}
