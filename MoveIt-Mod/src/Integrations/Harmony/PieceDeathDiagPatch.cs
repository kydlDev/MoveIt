using System;
using HarmonyLib;
using KydlCore.Common;

namespace MoveIt.Integrations.Harmony
{
    /// <summary>Test diagnosis only (Claude-Agent-4 2026-12-03, T-006i NEXT 3): tells a listener about every building piece the game destroys.
    /// The listener is null unless the DrakesTestLab hook MoveIt.pieceDeathLog switched it on, so in normal play the prefix is one null check.</summary>
    [HarmonyPatch(typeof(WearNTear), "Destroy", new[] { typeof(HitData), typeof(bool) })]
    internal static class PieceDeathDiagPatch
    {
        /// <summary>Set by the test hook; null = off.</summary>
        internal static Action<WearNTear, HitData> Listener;

        static void Prefix(WearNTear __instance, HitData hitData)
        {
            if (Listener == null) return;
            ModLog.Verbose($"PieceDeathDiagPatch.Prefix: {(__instance != null ? __instance.name : "<none>")} destroyed (hit={hitData != null})");
            Listener(__instance, hitData);
        }
    }
}
