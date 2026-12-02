using HarmonyLib;
using KydlCore.Common;
using MoveIt.Features.Tool.Infrastructure;
using MoveIt.Core;

namespace MoveIt.Integrations.Harmony
{
    /// <summary>
    /// While the Move Tool is the held item the tool controller replaces the vanilla build-mode placement (the tool is a Hammer clone with an empty build
    /// table, so vanilla would show nothing anyway): clicks, wheel and keys go to <see cref="MoveToolController"/>.
    /// </summary>
    [HarmonyPatch(typeof(Player), "UpdatePlacement")]
    internal static class MoveToolPlacementPatch
    {
        static bool Prefix(Player __instance, bool takeInput)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolPlacementPatch.Prefix", 2d, $"MoveToolPlacementPatch.Prefix(__instance={__instance}, takeInput={takeInput})");
            if (__instance != Player.m_localPlayer) { if (RuleLog.IsOn()) ModLog.Every("MoveToolPlacementPatch.Prefix:18", 2d, $"MoveToolPlacementPatch.Prefix: returns true (line 18) - inputs (__instance={__instance}, takeInput={takeInput})"); return true; }
            bool holds = MoveToolItem.HeldBy(__instance) != null;
            if (!holds) { if (ToolHeld.Was) { ToolHeld.Was = false; MoveToolController.Dropped(); } { if (RuleLog.IsOn()) ModLog.Every("MoveToolPlacementPatch.Prefix:20", 2d, $"MoveToolPlacementPatch.Prefix: returns true (line 20) - inputs (__instance={__instance}, takeInput={takeInput})"); return true; } }
            ToolHeld.Was = true;
            { var returnedAt22 = !MoveToolController.Update(__instance, takeInput); if (RuleLog.IsOn()) ModLog.Every("MoveToolPlacementPatch.Prefix:22", 2d, $"MoveToolPlacementPatch.Prefix: returns {returnedAt22} (line 22)"); return returnedAt22; }
        }
    }

    /// <summary>Every player gets the hand component that grips the Move Tool with the index finger along the handle (it does nothing while another item is held).</summary>
    [HarmonyPatch(typeof(Player), "Start")]
    internal static class MoveToolHandPatch
    {
        static void Postfix(Player __instance)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolHandPatch.Postfix", 2d, $"MoveToolHandPatch.Postfix(__instance={__instance})");
            MoveToolHand.AttachTo(__instance);
        }
    }

    /// <summary>Remembers whether the tool was in hand last frame, to clean up once when it leaves the hand.</summary>
    internal static class ToolHeld { internal static bool Was; }
}
