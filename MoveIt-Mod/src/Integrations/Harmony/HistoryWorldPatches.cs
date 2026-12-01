using HarmonyLib;
using KydlCore.Common;
using MoveIt.Configuration;
using MoveIt.Features.Moves.Infrastructure;

namespace MoveIt.Integrations.Harmony
{
    /// <summary>A world session starts (server / own host only): the move histories of that world are loaded from BepInEx\config\MoveIt\&lt;world&gt;\ (T-006 c).</summary>
    [HarmonyPatch(typeof(ZNet), "Awake")]
    internal static class HistoryWorldStartPatch
    {
        static void Postfix(ZNet __instance)
        {
            bool runs = ModSettings.FeatureOn(null) && __instance != null && __instance.IsServer();
            if (runs) HistoryPersistence.StartWorld(__instance.GetWorldName());
            ModLog.Verbose($"HistoryWorldStartPatch: runs={runs}");
        }
    }

    /// <summary>The world session ends: the last changes are written before the lists are forgotten.</summary>
    [HarmonyPatch(typeof(ZNet), "OnDestroy")]
    internal static class HistoryWorldEndPatch
    {
        static void Prefix()
        {
            bool had = HistoryPersistence.CurrentFile != null;
            if (had) HistoryPersistence.EndWorld();
            ModLog.Verbose($"HistoryWorldEndPatch: had a world={had}");
        }
    }
}
