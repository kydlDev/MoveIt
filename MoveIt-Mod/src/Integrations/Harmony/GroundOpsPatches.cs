using HarmonyLib;
using KydlCore.Common;
using MoveIt.Features.Moves.Infrastructure;

namespace MoveIt.Integrations.Harmony
{
    /// <summary>GroundOps.RegisterOwn: ObjectDB is made anew for the world (Awake) and copied for the main menu; the mod's own terrain ops go into its list each time.</summary>
    [HarmonyPatch(typeof(ObjectDB), "Awake")]
    internal static class GroundOps_RegisterOwn_Awake
    {
        private static void Postfix()
        {
            ModLog.Verbose($"GroundOps_RegisterOwn_Awake.Postfix: ops={GroundOps.OpCount}");
            GroundOps.RegisterOwn();
        }
    }

    /// <summary>The main menu's ObjectDB copy.</summary>
    [HarmonyPatch(typeof(ObjectDB), nameof(ObjectDB.CopyOtherDB))]
    internal static class GroundOps_RegisterOwn_Copy
    {
        private static void Postfix()
        {
            ModLog.Verbose($"GroundOps_RegisterOwn_Copy.Postfix: ops={GroundOps.OpCount}");
            GroundOps.RegisterOwn();
        }
    }
}
