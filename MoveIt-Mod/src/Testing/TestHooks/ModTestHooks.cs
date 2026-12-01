using KydlCore.Common;
using MoveIt.Bootstrap;
using MoveIt.Features.Example.Infrastructure;
using MoveIt.Features.Moves.Application;
using MoveIt.Features.Moves.Infrastructure;
using MoveIt.Features.Tool.Infrastructure;
using UnityEngine;
using MoveIt.Presentation.Hub.Commands;
using MoveIt.Presentation.Hub.Registration;

namespace MoveIt.Testing.TestHooks
{
    /// <summary>
    /// DrakesTestLab hooks (spec 8.7) for the suite in tests/TestLab/suites/MoveIt. A hook is a static method with [TestHook("name")];
    /// DrakesTestLab finds it by the attribute's NAME (the mod has no reference to DrakesTestLab; TestHookAttribute comes from KydlCore.dll:
    /// KydlCore.Common.TestHookAttribute, KydlCore\KydlCore-Mod\src\Shared\Common\TestLabSupport.cs). Names start with "MoveIt." so two mods never clash.
    /// Hooks call the REAL code paths (the command dispatcher, the feature registry), never a copy of a rule. Only add a hook where a normal
    /// player action or a built-in check cannot reach the behaviour. Reads return short values a suite compares with expect / contains / notContains / regex (NOT min / max: a `do: hook` step silently ignores them, PROJECT_RULES 21 - numeric limits go into `wait until`, a `check` step or `asserts`). A hook that returns false for a reason logs that reason (throttled, ModLog.IsDue): lessons\DIAGNOSTIC_LOGGING.md section 3.
    /// </summary>
    internal static class ModTestHooks
    {
        /// Every test starts here (MIGRATION_PLAN C26, lessons TESTLAB_PLAYBOOK): the player on the open arena spot 70 m from the lab start, facing +z, god mode on.
        [TestHook("MoveIt.arena")]
        static string Arena() { return TestArena.MovePlayer(); }

        /// All Startup_* / World_* checks of InGameTests (the ones Kydl.GameProbe runs): "PASS: ..." or "FAIL: ...".
        [TestHook("MoveIt.selftest")]
        static string SelfTest() { return TestLabSupport.RunInGameTests(typeof(InGameTests)); }

        /// Is the feature running (FeatureRegistry state after its Enable switches)?
        [TestHook("MoveIt.featureRunning")]
        static bool FeatureRunning(string id) { return ModInstaller.Current != null && ModInstaller.Current.Features.IsRunning(id); }

        /// Is the example tab registered in the KY hub right now (no stale tab after the feature stops)?
        [TestHook("MoveIt.exampleTab")]
        static bool ExampleTab() { return global::KydlCore.Features.Hub.Contracts.KyHub.HasTab(Plugin.ModGuid, HubTabs.ExampleId); }

        /// EXAMPLE: the same path as the hub slider (dispatcher -> handler -> rules -> executor). Returns the response, e.g. "Success: clamped into range".
        [TestHook("MoveIt.example.set")]
        static string ExampleSet(double value)
        {
            if (ModInstaller.Current == null) return "Failed: mod not installed";
            return ExampleCommands.SetValue(ModInstaller.Current.Deps.Commands, (float)value).ToString();
        }

        /// EXAMPLE: the current value.
        [TestHook("MoveIt.example.value")]
        static double ExampleValue() { return ExampleFeature.Instance != null ? ExampleFeature.Instance.Value : double.NaN; }

        /// Moves the tagged piece by (dx, dy, dz) metres through the REAL client path (MoveNetwork.Send -> server decision -> ZDO write -> Moved broadcast).
        /// Returns the request's outcome: "sent" or why it was not sent. The result of the server's decision is read with MoveIt.lastResult.
        [TestHook("MoveIt.move")]
        static string Move(GameObject target, double dx = 0, double dy = 0, double dz = 0, int level = 3)
        {
            return SendOp(MoveOp.Move, target, level, new Vector3((float)dx, (float)dy, (float)dz));
        }

        /// Undoes the tagged piece's last move (D-024). Returns "sent" or why not.
        [TestHook("MoveIt.undo")]
        static string Undo(GameObject target, int level = 3) { return SendOp(MoveOp.Undo, target, level, Vector3.zero); }

        /// Puts the tagged piece back at its original spot (D-009 / D-028). Returns "sent" or why not.
        [TestHook("MoveIt.reset")]
        static string Reset(GameObject target, int level = 3) { return SendOp(MoveOp.Reset, target, level, Vector3.zero); }

        /// The answer of the server to the last request ("<none>" before any).
        [TestHook("MoveIt.lastResult")]
        static string LastResult() { return MoveNetwork.LastResult; }

        /// The tagged piece's position as the world sees it, "x,y,z" with one decimal.
        [TestHook("MoveIt.pos")]
        static string Pos(GameObject target)
        {
            if (target == null) return "no target";
            Vector3 p = target.transform.position;
            return p.x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "," + p.y.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture)
                   + "," + p.z.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }

        static readonly System.Collections.Generic.Dictionary<string, Vector3> Marks = new System.Collections.Generic.Dictionary<string, Vector3>();

        /// Remembers where the tagged piece is now (the start of a test); MoveIt.offset then tells how far it is from there.
        [TestHook("MoveIt.mark")]
        static string Mark(GameObject target)
        {
            if (target == null) return "no target";
            Marks[IdOf(target)] = target.transform.position;
            return Pos(target);
        }

        /// How far the tagged piece is from its mark, "dx,dy,dz" with one decimal ("0.0,0.0,0.0" = back at the mark).
        [TestHook("MoveIt.offset")]
        static string Offset(GameObject target)
        {
            if (target == null || !Marks.TryGetValue(IdOf(target), out Vector3 start)) return "no mark";
            Vector3 d = target.transform.position - start;
            System.Globalization.CultureInfo c = System.Globalization.CultureInfo.InvariantCulture;
            return (d.x + 0f).ToString("0.0", c) + "," + (d.y + 0f).ToString("0.0", c) + "," + (d.z + 0f).ToString("0.0", c);
        }

        /// The Move Tool item exists in the game (clone made, recipe registered).
        [TestHook("MoveIt.toolExists")]
        static bool ToolExists() { return MoveToolItem.Exists(); }

        /// The network id of the object as text: it stays the same after a relog (the instance id does not).
        static string IdOf(GameObject target)
        {
            ZNetView view = target.GetComponent<ZNetView>();
            ZDO zdo = view != null ? view.GetZDO() : null;
            return zdo != null ? zdo.m_uid.ToString() : target.GetInstanceID().ToString();
        }

        static string SendOp(MoveOp op, GameObject target, int level, Vector3 offset)
        {
            ZNetView view = target != null ? target.GetComponent<ZNetView>() : null;
            ZDO zdo = view != null ? view.GetZDO() : null;
            if (zdo == null) return "no network object on the target";
            Vector3 p = target.transform.position + offset;
            bool sent = MoveNetwork.Send(op, zdo.m_uid, level, PoseConvert.From(p, target.transform.rotation));
            return sent ? "sent" : "not sent: " + MoveNetwork.LastResult;
        }
    }
}
