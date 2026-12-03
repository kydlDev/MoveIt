using KydlCore.Common;
using MoveIt.Bootstrap;
using MoveIt.Core;
using MoveIt.Features.Example.Infrastructure;
using MoveIt.Features.Moves.Application;
using MoveIt.Features.Moves.Infrastructure;
using MoveIt.Features.Tool.Infrastructure;
using MoveIt.Presentation.Hub.Commands;
using MoveIt.Presentation.Hub.Registration;
using UnityEngine;

namespace MoveIt.Testing.TestHooks
{
    /// <summary>
    /// DrakesTestLab hooks (spec 8.7) for the suite in tests/TestLab/suites/MoveIt. A hook is a static method with [TestHook("name")];
    /// DrakesTestLab finds it by the attribute's NAME (the mod has no reference to DrakesTestLab; TestHookAttribute comes from KydlCore.dll:
    /// KydlCore.Common.TestHookAttribute, KydlCore\KydlCore-Mod\src\Shared\Common\TestLabSupport.cs). Names start with "MoveIt." so two mods never clash.
    /// Hooks call the REAL code paths (the command dispatcher, the feature registry), never a copy of a rule. Only add a hook where a normal
    /// player action or a built-in check cannot reach the behaviour. Reads return short values a suite compares with expect / contains / notContains / regex (NOT min / max: a `do: hook` step silently ignores them, PROJECT_RULES 21 - numeric limits go into `wait until`, a `check` step or `asserts`). A hook that returns false for a reason logs that reason (throttled, ModLog.IsDue): lessons\DIAGNOSTIC_LOGGING.md section 3.
    /// </summary>
    internal static partial class ModTestHooks
    {
        /// Every test starts here (MIGRATION_PLAN C26, lessons TESTLAB_PLAYBOOK): the player on the open arena spot 70 m from the lab start, facing +z, god mode on.
        [TestHook("MoveIt.arena")]
        static string Arena()
        {
            string moved = TestArena.MovePlayer();
            Player player = Player.m_localPlayer;
            if (player != null)
            {
                HoldStill(player);
            }
            return moved;
        }

        // the state of the player as the last hook call saw it, for the line that says the player vanished (user 2026-12-02: a death in the ashlands with god mode on cannot be explained without it)
        static string _lastSeen = "never seen";
        static float _lastSeenAt;

        static string DescribeState(Player p)
        {
            return $"god={p.InGodMode()}, fly={p.IsDebugFlying()}, ghost={p.InGhostMode()}, health={p.GetHealth():F0}/{p.GetMaxHealth():F0}, dead={p.IsDead()}, teleporting={p.IsTeleporting()}, at {p.transform.position:F1}";
        }

        /// God mode on, the way a person does it: the Server devcommands `god` command - but ONLY when it is off, because the command toggles (user 2026-12-02: check at test start, never switch it off).
        /// A Warn names where it was off. If the command did not turn it on, the player is set directly and that is logged too.
        static string EnsureGod(Player p, string where)
        {
            if (p.InGodMode()) return "god already on";
            string before = DescribeState(p);
            ModLog.Warn($"ModTestHooks.EnsureGod({where}): god mode was OFF ({before}); running the 'god' command");
            bool ran = global::Console.instance != null;
            if (ran) global::Console.instance.TryRunCommand("god", true, true);
            if (p.InGodMode()) return "god turned on by the god command";
            ModLog.Warn($"ModTestHooks.EnsureGod({where}): the god command did not turn it on (ran={ran}); setting it directly");
            p.SetGodMode(true);
            return "god set directly";
        }

        /// READ-ONLY: the local player's god mode, fly, health and teleport state exactly as they are now (step 1 of every test, and again after a teleport and after the world is ready, to see where god mode is lost).
        /// It never sets anything: MoveIt.teleport, worldReady and the arena turn god mode back on, which would hide a loss. Log: a Warn when god mode is off.
        [TestHook("MoveIt.godState")]
        static string GodState()
        {
            Player p = Player.m_localPlayer;
            if (p == null)
            {
                ModLog.Warn($"ModTestHooks.GodState: no local player (last state seen {Time.realtimeSinceStartup - _lastSeenAt:F1} s ago: {_lastSeen})");
                return "no local player";
            }
            string s = DescribeState(p);
            _lastSeen = s; _lastSeenAt = Time.realtimeSinceStartup;
            if (!p.InGodMode()) ModLog.Warn($"ModTestHooks.GodState: god mode is OFF ({s})");
            else if (p.IsDead()) ModLog.Warn($"ModTestHooks.GodState: the player is DEAD although god mode is on ({s}); the step fails (world2: charredruins1-1 started dead after charredfortress-2)");
            else ModLog.Verbose($"ModTestHooks.GodState: {s}");
            return s;
        }

        /// READ-ONLY, moves nothing (user 2026-12-03: "list everything found in a 200 m area"): what is around the player within `radius` m.
        /// 1) the game's own list of placed locations (ZoneSystem.m_locationInstances) in range, loaded or not; 2) the location objects that are loaded; 3) every loaded ZNetView grouped by name with a count;
        /// 4) with `name`: the game's DEFINITION of that location (ZoneSystem.m_locations: enabled, quantity, biome) and how many instances of it the world placed anywhere.
        /// The full lists go to the log (Info); the text returned is the summary.
        [TestHook("MoveIt.listAround")]
        static string ListAround(double radius = 200, string name = "")
        {
            Player p = Player.m_localPlayer;
            ZoneSystem zs = ZoneSystem.instance;
            if (p == null || zs == null) return "no player or world";
            Vector3 c = p.transform.position;
            float r = (float)radius;
            var placed = new System.Collections.Generic.List<string>();
            foreach (var kv in zs.m_locationInstances)
            {
                Vector3 q = kv.Value.m_position;
                float d = new Vector2(q.x - c.x, q.z - c.z).magnitude;
                if (d > r) continue;
                placed.Add((kv.Value.m_location != null ? kv.Value.m_location.m_prefabName : "?") + " at " + q.x.ToString("0", C) + "," + q.z.ToString("0", C) + " (" + d.ToString("0", C) + " m, placed=" + kv.Value.m_placed + ")");
            }
            var loadedLocs = new System.Collections.Generic.List<string>();
            foreach (Location l in Object.FindObjectsByType<Location>(FindObjectsSortMode.None))
            {
                if (l == null) continue;
                Vector3 q = l.transform.position;
                float d = new Vector2(q.x - c.x, q.z - c.z).magnitude;
                if (d <= r) loadedLocs.Add(l.gameObject.name + " at " + q.x.ToString("0", C) + "," + q.z.ToString("0", C) + " (" + d.ToString("0", C) + " m)");
            }
            var kinds = new System.Collections.Generic.SortedDictionary<string, int>();
            int objects = 0;
            foreach (ZNetView v in Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None))
            {
                if (v == null || !v.IsValid()) continue;
                Vector3 q = v.transform.position;
                if (new Vector2(q.x - c.x, q.z - c.z).magnitude > r) continue;
                string n = v.name.Replace("(Clone)", "").Trim();
                int k;
                kinds[n] = kinds.TryGetValue(n, out k) ? k + 1 : 1;
                objects++;
            }
            var kindText = new System.Collections.Generic.List<string>();
            foreach (var kv in kinds) kindText.Add(kv.Key + " x" + kv.Value);
            string def = "";
            if (name != "")
            {
                int defs = 0, enabled = 0, anywhere = 0;
                string defInfo = "";
                foreach (ZoneSystem.ZoneLocation z in zs.m_locations)
                {
                    if (!string.Equals(z.m_prefabName, name, System.StringComparison.OrdinalIgnoreCase)) continue;
                    defs++;
                    if (z.m_enable) enabled++;
                    defInfo += " [enable=" + z.m_enable + ", quantity=" + z.m_quantity + ", biome=" + z.m_biome + "]";
                }
                foreach (var kv in zs.m_locationInstances)
                    if (kv.Value.m_location != null && string.Equals(kv.Value.m_location.m_prefabName, name, System.StringComparison.OrdinalIgnoreCase)) anywhere++;
                def = " | definition of '" + name + "': " + defs + " in the game's location list (" + enabled + " enabled)" + defInfo + "; instances placed in this world: " + anywhere;
            }
            ModLog.Info($"ModTestHooks.ListAround: around {c:F0} within {r:F0} m - placed locations ({placed.Count}): {string.Join("; ", placed)}");
            ModLog.Info($"ModTestHooks.ListAround: loaded location objects ({loadedLocs.Count}): {string.Join("; ", loadedLocs)}");
            ModLog.Info($"ModTestHooks.ListAround: loaded objects ({objects}, {kinds.Count} kinds): {string.Join(", ", kindText)}");
            if (def != "") ModLog.Info("ModTestHooks.ListAround:" + def);
            return "listed " + placed.Count + " placed location(s), " + loadedLocs.Count + " loaded location object(s), " + objects + " loaded objects in " + kinds.Count + " kinds within " + r.ToString("0", C) + " m of " + c.x.ToString("0", C) + "," + c.z.ToString("0", C)
                   + " | placed: " + string.Join("; ", placed) + " | loaded locations: " + string.Join("; ", loadedLocs) + def;
        }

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
        static string Move(GameObject target, double dx = 0, double dy = 0, double dz = 0, int level = 3, bool ground = false)
        {
            return SendOp(MoveOp.Move, target, level, new Vector3((float)dx, (float)dy, (float)dz), ground);
        }

        /// Undoes the tagged piece's last move (D-024). Returns "sent" or why not.
        [TestHook("MoveIt.undo")]
        static string Undo(GameObject target, int level = 3, bool ground = false) { return SendOp(MoveOp.Undo, target, level, Vector3.zero, ground); }

        /// Puts the tagged piece back at its original spot (D-009 / D-028). Returns "sent" or why not.
        [TestHook("MoveIt.reset")]
        static string Reset(GameObject target, int level = 3, bool ground = false) { return SendOp(MoveOp.Reset, target, level, Vector3.zero, ground); }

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
            if (target == null) return "no target (the tag points at nothing)";
            if (!Marks.TryGetValue(IdOf(target), out Vector3 start)) return "no mark for " + IdOf(target);
            Vector3 d = target.transform.position - start;
            System.Globalization.CultureInfo c = System.Globalization.CultureInfo.InvariantCulture;
            return (d.x + 0f).ToString("0.0", c) + "," + (d.y + 0f).ToString("0.0", c) + "," + (d.z + 0f).ToString("0.0", c);
        }

        /// The ground height of the world at x, z with one decimal (what the terrain is NOW, after any levelling).
        [TestHook("MoveIt.groundHeight")]
        static string GroundHeight(double x, double z)
        {
            if (ZoneSystem.instance == null) return "no world";
            float h = ZoneSystem.instance.GetGroundHeight(new Vector3((float)x, 0f, (float)z));
            ModLog.Verbose($"ModTestHooks.GroundHeight(x={x}, z={z}): {h}");
            return h.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// How far the ground at (target + dx, target + dz) is above the target's own height, one decimal ("0.0" = the ground is level with the target, "-1.5" = a pit 1.5 m deep).
        [TestHook("MoveIt.heightDelta")]
        static string HeightDelta(GameObject target, double dx = 0, double dz = 0)
        {
            if (target == null || ZoneSystem.instance == null) return "no target or world";
            Vector3 p = target.transform.position + new Vector3((float)dx, 0f, (float)dz);
            float delta = ZoneSystem.instance.GetGroundHeight(p) - target.transform.position.y;
            ModLog.Verbose($"ModTestHooks.HeightDelta(at={p:F1}): ground {ZoneSystem.instance.GetGroundHeight(p):F2}, target y {target.transform.position.y:F2}, delta {delta:F2}");
            return (delta + 0f).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// How far the ground at (target + dx, target + dz) is above the world generator's own height there (0 = natural ground; the KydlFlat test world is NOT natural: its flat 53 m is baked terrain work).
        [TestHook("MoveIt.naturalDelta")]
        static double NaturalDelta(GameObject target, double dx = 0, double dz = 0)
        {
            if (target == null || ZoneSystem.instance == null || WorldGenerator.instance == null) return double.NaN;
            Vector3 p = target.transform.position + new Vector3((float)dx, 0f, (float)dz);
            float ground = ZoneSystem.instance.GetGroundHeight(p), world = WorldGenerator.instance.GetHeight(p.x, p.z);
            ModLog.Verbose($"ModTestHooks.NaturalDelta(at={p:F1}): ground {ground:F2}, world generator {world:F2}");
            return System.Math.Round(ground - world, 1);
        }

        /// Shapes the test ground: levels a square (half side `half`) around (target + dx, target + dz) to the target's height + dy, through the same terrain op the mod uses. Returns "levelled" or why not.
        [TestHook("MoveIt.dig")]
        static string Dig(GameObject target, double dx, double dz, double dy, int half = 9)
        {
            if (target == null) return "no target";
            Vector3 p = target.transform.position + new Vector3((float)dx, 0f, (float)dz);
            bool ok = GroundOps.Level(p, target.transform.position.y + (float)dy, half);
            return ok ? "levelled" : "not levelled (ops not ready)";
        }

        /// How many plants / rocks (network objects that are not player pieces, characters or items) stand within `radius` of (target + dx, target + dz).
        [TestHook("MoveIt.plantsNear")]
        static int PlantsNear(GameObject target, double dx = 0, double dz = 0, double radius = 6)
        {
            if (target == null) return -1;
            Vector3 c = target.transform.position + new Vector3((float)dx, 0f, (float)dz);
            int n = 0;
            foreach (ZNetView v in Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None))
            {
                if (v == null || !v.IsValid() || v.GetComponent<Piece>() != null || v.GetComponent<Character>() != null || v.GetComponent<ItemDrop>() != null) continue;
                if (v.GetComponent<TreeBase>() == null && v.GetComponent<Destructible>() == null && v.GetComponent<Pickable>() == null && v.GetComponent<MineRock5>() == null && v.GetComponent<MineRock>() == null) continue;
                Vector3 d = v.transform.position - c;
                if (new Vector2(d.x, d.z).magnitude <= radius) n++;
            }
            ModLog.Verbose($"ModTestHooks.PlantsNear(centre={c:F1}, radius={radius}): {n}");
            return n;
        }

        /// Puts the player on the ground `back` metres south of (target + dx, target + dz) and turns the view down at it from about `height` m up, for a screenshot. Returns "looking at x,y,z".
        [TestHook("MoveIt.look")]
        static string Look(GameObject target, double dx = 0, double dz = 0, double back = 12, double height = 8)
        {
            Player p = Player.m_localPlayer;
            if (target == null || p == null) return "no target or player";
            Vector3 at = target.transform.position + new Vector3((float)dx, 0f, (float)dz);
            Vector3 from = at + new Vector3(0f, 0f, -(float)back);
            from.y = ZoneSystem.instance.GetGroundHeight(from) + 0.5f;
            Vector3 dir = (at + Vector3.up * 0.5f - (from + Vector3.up * (float)height)).normalized;
            p.transform.position = from;
            p.SetLookDir(dir, 0f);
            ModLog.Verbose($"ModTestHooks.Look(at={at:F1}): player at {from:F1}, look dir {dir:F2}");
            return "looking at " + at.x.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "," + at.y.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "," + at.z.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// The key of a mark: the prefab name (a test uses one piece of a kind; neither the instance id nor the network id is the same after a relog).
        static string IdOf(GameObject target)
        {
            return target.name.Replace("(Clone)", "").Trim();
        }

        static string SendOp(MoveOp op, GameObject target, int level, Vector3 offset, bool ground)
        {
            ZNetView view = target != null ? target.GetComponent<ZNetView>() : null;
            ZDO zdo = view != null ? view.GetZDO() : null;
            if (zdo == null) return "no network object on the target";
            Vector3 p = target.transform.position + offset;
            bool sent = MoveNetwork.Send(op, zdo.m_uid, level, PoseConvert.From(p, target.transform.rotation), ground);
            return sent ? "sent" : "not sent: " + MoveNetwork.LastResult;
        }
    }
}
