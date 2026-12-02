using KydlCore.Common;
using MoveIt.Bootstrap;
using MoveIt.Core;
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

        // ---- tier tests (user 2026-12-01): one object of tier 1, 2 and 3 at real world positions, moved and looked at ----
        static ZDOID _picked = ZDOID.None;
        static Vector3 _pickedStart;
        static string _pickedName = "";
        static Vector3? _teleportTarget;

        /// Puts the player on the ground at world x, z (the world around loads by itself; wait for it with MoveIt.worldReady).
        [TestHook("MoveIt.teleport")]
        static string Teleport(double x, double z)
        {
            Player p = Player.m_localPlayer;
            if (p == null || ZoneSystem.instance == null) return "no player or world";
            var at = new Vector3((float)x, 0f, (float)z);
            at.y = ZoneSystem.instance.GetGroundHeight(at) + 2f;
            _teleportTarget = at;
            p.SetGodMode(true);
            p.SetHealth(p.GetMaxHealth());
            p.TeleportTo(at, p.transform.rotation, true);
            ModLog.Verbose($"ModTestHooks.Teleport: to {at:F1}");
            return "teleporting to " + at.x.ToString("0", C) + "," + at.y.ToString("0", C) + "," + at.z.ToString("0", C);
        }

        static readonly System.Globalization.CultureInfo C = System.Globalization.CultureInfo.InvariantCulture;

        static bool _flyByTest;

        /// The `fly` dev command (user 2026-12-02): after a teleport the player floats where it arrived, so a steep slope or a collider that is not loaded yet cannot slide or drop it away while the world loads. It stays on for the whole run (every test starts with the arena hook, which turns it on, and nothing turns it off).
        static void HoldStill(Player p)
        {
            // god mode and full health again on every call: a respawned player is a new object without it (ashlands lava killed the player at CharredFortress)
            if (!p.InGodMode()) p.SetGodMode(true);
            if (p.GetHealth() < p.GetMaxHealth()) p.SetHealth(p.GetMaxHealth());
            bool flying = p.IsDebugFlying();
            if (flying)
            {
                ModLog.Verbose($"ModTestHooks.HoldStill: nothing to do (already flying={flying}, set by the test={_flyByTest})");
                return;
            }
            p.ToggleDebugFly();
            _flyByTest = true;
            ModLog.Verbose($"ModTestHooks.HoldStill: fly turned on at {p.transform.position:F1}");
        }


        /// True when a solid ground collider stands under the player (the zone around is loaded).
        [TestHook("MoveIt.worldReady")]
        static bool WorldReady()
        {
            Player p = Player.m_localPlayer;
            if (p == null && Game.instance != null)
            {
                // the player died or vanished (black death screen): ask for the respawn so the test run does not hang on a dead screen
                Game.instance.RequestRespawn(0f);
                ModLog.Verbose("ModTestHooks.WorldReady: no local player, respawn requested");
                return false;
            }
            if (p != null && !p.InGodMode()) p.SetGodMode(true);
            if (p != null && _teleportTarget.HasValue)
            {
                Vector3 d = p.transform.position - _teleportTarget.Value;
                if (p.IsTeleporting() || new Vector2(d.x, d.z).magnitude > 40f)
                {
                    ModLog.Every("ModTestHooks.WorldReady:away", 5d, $"ModTestHooks.WorldReady: returns False, the player is not at the target yet (player at {p.transform.position:F1}, target {_teleportTarget.Value:F1}, distance {new Vector2(d.x, d.z).magnitude:F0} m, teleporting={p.IsTeleporting()})");
                    return false;
                }
                HoldStill(p);
            }
            bool ground = p != null && Physics.Raycast(p.transform.position + Vector3.up * 3f, Vector3.down, 12f, LayerMask.GetMask("terrain", "Default", "static_solid"));
            // why it is not ready is in the log (user 2026-12-02: 22 spots never got ready and the result said only False)
            Vector3 at = p != null ? p.transform.position : Vector3.zero;
            float terrain = ZoneSystem.instance != null ? ZoneSystem.instance.GetGroundHeight(at) : float.NaN;
            ModLog.Every("ModTestHooks.WorldReady:why", 5d, $"ModTestHooks.WorldReady: returns {ground} (player at {at:F1}, target {(_teleportTarget.HasValue ? _teleportTarget.Value.ToString("F1") : "none")}, teleporting={(p != null && p.IsTeleporting())}, god={(p != null && p.InGodMode())}, fly={(p != null && p.IsDebugFlying())}, ground height {terrain:F1}, zone loaded={(ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(at))})");
            return ground;
        }

        /// Picks the nearest object of a kind within `radius` of the player: "tree", "rock", "tier1", "tier2", "tier3" (a world location of that tier; tier 1 also takes a house / ruin). Returns "picked NAME at x,y,z" or why none.
        [TestHook("MoveIt.pick")]
        static string Pick(string what, double radius = 80)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return "no player";
            ZNetView best = null;
            float bestD = (float)radius;
            string seen = "";
            foreach (ZNetView v in Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None))
            {
                ZDO z = v != null && v.IsValid() ? v.GetZDO() : null;
                if (z == null) continue;
                bool match = false;
                if (what == "tree") match = v.GetComponent<TreeBase>() != null && v.GetComponent<Piece>() == null;
                else if (what.StartsWith("tree:")) match = v.GetComponent<TreeBase>() != null && v.GetComponent<Piece>() == null && v.name.StartsWith(what.Substring(5), System.StringComparison.OrdinalIgnoreCase);
                else if (what == "minerock5") match = v.GetComponent<MineRock5>() != null;
                else if (what == "minerock") match = v.GetComponent<MineRock>() != null;
                else if (what == "rock") match = v.GetComponent<MineRock5>() != null || v.GetComponent<MineRock>() != null || (v.GetComponent<Destructible>() != null && v.GetComponent<Piece>() == null && v.name.IndexOf("rock", System.StringComparison.OrdinalIgnoreCase) >= 0);
                else if (v.GetComponent<LocationProxy>() != null)
                {
                    ZoneSystem.ZoneLocation zl = Features.Moves.Infrastructure.LocationMoverProbe.Of(z);
                    string n = zl != null ? zl.m_prefabName : "?";
                    seen += n + " ";
                    Features.Moves.Domain.LocationTier tier = Features.Moves.Domain.LocationTiers.Of(n);
                    bool dungeon = Features.Moves.Infrastructure.LocationMover.HoldsDungeon(v.gameObject);
                    match = !dungeon && ((what == "tier1" && tier == Features.Moves.Domain.LocationTier.Small) || (what == "tier2" && tier == Features.Moves.Domain.LocationTier.TraderOrVillage)
                                         || (what == "tier3" && tier == Features.Moves.Domain.LocationTier.Other));
                }
                if (!match) continue;
                float d = Vector3.Distance(v.transform.position, p.transform.position);
                if (d < bestD) { bestD = d; best = v; }
            }
            if (best == null) return "none of '" + what + "' within " + radius + " m (locations seen: " + (seen.Length == 0 ? "<none>" : seen.Trim()) + ")";
            _picked = best.GetZDO().m_uid;
            _pickedLevel = what == "tier2" ? 2 : what == "tier3" ? 3 : 1;
            _pickedRadius = 0f;
            _pickedStart = best.transform.position;
            _pickedName = best.name.Replace("(Clone)", "").Trim();
            ModLog.Verbose($"ModTestHooks.Pick({what}): {_pickedName} at {_pickedStart:F1}, {bestD:F0} m away");
            return "picked " + _pickedName + " at " + _pickedStart.x.ToString("0.0", C) + "," + _pickedStart.y.ToString("0.0", C) + "," + _pickedStart.z.ToString("0.0", C);
        }

        static int _pickedLevel = 3;
        static float _pickedRadius;

        /// How many world locations are loaded around the player right now (a test waits for the zones before it picks one).
        [TestHook("MoveIt.locationsSeen")]
        static int LocationsSeen()
        {
            int n = 0;
            foreach (ZNetView v in Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None))
                if (v != null && v.IsValid() && v.GetComponent<LocationProxy>() != null) n++;
            return n;
        }

        /// Moves the picked object east by 2 x its exterior radius + `extra` m (at least 14 m), so the new spot does not overlap the old one. Returns "sent ..." or why not.
        [TestHook("MoveIt.pickedMoveAway")]
        static string PickedMoveAway(double extra = 12)
        {
            GameObject go = PickedObject();
            if (go == null) return "nothing picked, or it is not loaded";
            float dx = Mathf.Max(14f, 2f * _pickedRadius + (float)extra);
            return SendOp(MoveOp.Move, go, _pickedLevel, new Vector3(dx, 0f, 0f), true) + " dx=" + dx.ToString("0", C);
        }

        /// "moved" once the picked object stands more than 1 m from where it was picked, else "waiting".
        [TestHook("MoveIt.pickedMoved")]
        static string PickedMoved()
        {
            GameObject go = PickedObject();
            bool moved = go != null && Vector3.Distance(go.transform.position, _pickedStart) > 1f;
            // the server's last answer goes into the text, so a test that waits for the move shows WHY it did not happen (a refusal reads "dungeons and dungeon entrances are never moved")
            return moved ? "moved" : "waiting (picked " + (go != null) + ", last result: " + MoveNetwork.LastResult + ")";
        }

        /// The nearest loaded location proxy named `name` within `radius` of `from`: an exact name first, a name that only starts with it (Ruin1 -> Ruin1_2) when there is no exact one. `seen` lists every loaded location.
        static ZNetView FindLocation(string name, float radius, Vector3 from, out string seen)
        {
            ZNetView exact = null, prefix = null;
            float exactD = radius, prefixD = radius;
            seen = "";
            foreach (ZNetView v in Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None))
            {
                ZDO z = v != null && v.IsValid() && v.GetComponent<LocationProxy>() != null ? v.GetZDO() : null;
                if (z == null) continue;
                ZoneSystem.ZoneLocation zl = Features.Moves.Infrastructure.LocationMoverProbe.Of(z);
                string n = zl != null ? zl.m_prefabName : "?";
                seen += n + " ";
                float d = Vector3.Distance(v.transform.position, from);
                if (string.Equals(n, name, System.StringComparison.OrdinalIgnoreCase)) { if (d < exactD) { exactD = d; exact = v; } }
                else if (n.StartsWith(name, System.StringComparison.OrdinalIgnoreCase)) { if (d < prefixD) { prefixD = d; prefix = v; } }
            }
            ZNetView found = exact != null ? exact : prefix;
            ModLog.Verbose($"ModTestHooks.FindLocation(name={name}, radius={radius:F0}, from={from:F0}): {(found != null ? found.name : "<none>")} (exact={exact != null})");
            return found;
        }

        /// "true" once a location named `name` is loaded within `radius` of the player (a test waits for it after a teleport: the locations of the old spot are still loaded for a while, so a plain count says nothing).
        [TestHook("MoveIt.locationNear")]
        static string LocationNear(string name, double radius = 200)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return "false";
            bool near = FindLocation(name, (float)radius, p.transform.position, out string seen) != null;
            return near ? "true" : "false";
        }

        /// Picks the nearest world location whose prefab name starts with `name` within `radius` of the player (any tier, dungeons included so the refusal can be seen). Returns "picked NAME (tier, needs level N) at x,y,z" or why none.
        [TestHook("MoveIt.pickLocation")]
        static string PickLocation(string name, double radius = 150)
        {
            _picked = ZDOID.None;        // a failed pick must not leave the object of an earlier test selected (world6: the steps after a failed pick moved and photographed the old one)
            Player p = Player.m_localPlayer;
            if (p == null) return "no player";
            ZNetView best = FindLocation(name, (float)radius, p.transform.position, out string seen);
            // never another location than the one named (world4-6: 30 tests "passed" after moving a neighbour because the named one was not spawned yet)
            if (best == null) return "no '" + name + "' within " + radius + " m (locations seen: " + (seen.Length == 0 ? "<none>" : seen.Trim()) + ")";
            string wanted = "";
            ZoneSystem.ZoneLocation loc = Features.Moves.Infrastructure.LocationMoverProbe.Of(best.GetZDO());
            Features.Moves.Domain.LocationTier tier = Features.Moves.Domain.LocationTiers.Of(loc.m_prefabName);
            _pickedLevel = Features.Moves.Infrastructure.LocationMover.HoldsDungeon(best.gameObject) ? 3 : Features.Moves.Domain.ToolLevelRules.RequiredLevel(Features.Moves.Domain.MoveKind.Location, tier);
            _picked = best.GetZDO().m_uid;
            _pickedStart = best.transform.position;
            _pickedName = loc.m_prefabName;
            _pickedRadius = loc.m_exteriorRadius;
            _pickedInterior = Features.Moves.Infrastructure.LocationMover.HoldsDungeon(best.gameObject) ? Mathf.Max(1f, loc.m_interiorRadius) : 0f;      // set only for a real dungeon entrance (teleport / generator)
            MoveNetwork.ClearLastResult();
            return "picked " + loc.m_prefabName + " (" + tier + ", needs level " + _pickedLevel + ") at " + _pickedStart.x.ToString("0.0", C) + "," + _pickedStart.y.ToString("0.0", C) + "," + _pickedStart.z.ToString("0.0", C) + wanted;
        }

        static GameObject PickedObject() { return ZNetScene.instance == null || _picked == ZDOID.None ? null : ZNetScene.instance.FindInstance(_picked); }

        /// Moves the picked object by (dx, dz) through the real client path with the given tool level and Level Ground flag. Returns "sent" or why not.
        [TestHook("MoveIt.pickedMove")]
        static string PickedMove(double dx, double dz, int level = 0, bool ground = true)
        {
            GameObject go = PickedObject();
            if (go == null) return "nothing picked, or it is not loaded";
            return SendOp(MoveOp.Move, go, level == 0 ? _pickedLevel : level, new Vector3((float)dx, 0f, (float)dz), ground);
        }

        static float _pickedInterior;

        /// Whether the picked location has a dungeon interior (the game data, not a name list): "is a dungeon entrance" or "is not a dungeon (interior radius 0)".
        [TestHook("MoveIt.pickedIsDungeon")]
        static string PickedIsDungeon()
        {
            string result = _pickedInterior > 0f ? "is a dungeon entrance (interior radius " + _pickedInterior.ToString("0", C) + ")" : "is not a dungeon (interior radius 0)";
            // what the picked location really holds (user 2026-12-02: AncientUpgradeStation is an open-world station, not a dungeon, yet its interior radius is 22): a teleport into a dungeon and a dungeon generator are the real marks
            GameObject go = PickedObject();
            string parts = go == null ? "not loaded" : "teleports=" + go.GetComponentsInChildren<Teleport>(true).Length + ", dungeon generators=" + go.GetComponentsInChildren<DungeonGenerator>(true).Length;
            ModLog.Verbose($"ModTestHooks.PickedIsDungeon: {_pickedName} {result}, parts {parts}");
            return _pickedName + " " + result + ", parts: " + parts;
        }

        /// How far the picked object is from where it was picked, "dx,dz" with one decimal.
        [TestHook("MoveIt.pickedOffset")]
        static string PickedOffset()
        {
            GameObject go = PickedObject();
            if (go == null) return "nothing picked, or it is not loaded";
            Vector3 d = go.transform.position - _pickedStart;
            return (d.x + 0f).ToString("0.0", C) + "," + (d.z + 0f).ToString("0.0", C);
        }

        /// Puts the player `back` m south of the picked object (or of where it was, with atOld = true) looking down at it from `height` m, for a screenshot.
        [TestHook("MoveIt.pickedLook")]
        static string PickedLook(bool atOld = false, double back = 25, double height = 12)
        {
            Player p = Player.m_localPlayer;
            GameObject go = PickedObject();
            if (p == null || (go == null && !atOld)) return "no player or nothing picked";
            Vector3 at = atOld ? _pickedStart : go.transform.position;
            Vector3 from = at + new Vector3(0f, 0f, -(float)back);
            from.y = ZoneSystem.instance.GetGroundHeight(from) + 0.5f;
            Vector3 dir = (at + Vector3.up * 1f - (from + Vector3.up * (float)height)).normalized;
            p.transform.position = from;
            p.SetLookDir(dir, 0f);
            return "looking at " + at.x.ToString("0", C) + "," + at.z.ToString("0", C);
        }

        /// Counts the points of a 2 m grid (half side `half` around the picked object, or around its old spot) where nothing solid is under the point: the void shows there.
        [TestHook("MoveIt.pickedHoles")]
        static string PickedHoles(bool atOld = false, int half = 12)
        {
            GameObject go = PickedObject();
            if (go == null) return "nothing picked, or it is not loaded";
            Vector3 c = atOld ? _pickedStart : go.transform.position;
            if (half <= 0) half = Mathf.Clamp(Mathf.CeilToInt(_pickedRadius + 4f), 8, 60);
            int mask = LayerMask.GetMask("terrain", "Default", "static_solid", "piece", "Default_small");
            int holes = 0, points = 0, unloaded = 0;
            for (int x = -half; x <= half; x += 2)
                for (int z = -half; z <= half; z += 2)
                {
                    Vector3 o = new Vector3(c.x + x, c.y + 60f, c.z + z);
                    // a point in a zone that is not loaded has no collider yet: that is not a hole of the mod (user 2026-12-02: world6 counted 269 of 361 and 323 of 1369 "holes" far from the player)
                    if (ZoneSystem.instance == null || !ZoneSystem.instance.IsZoneLoaded(o))
                    {
                        unloaded++;
                        continue;
                    }
                    points++;
                    if (!Physics.Raycast(o, Vector3.down, 200f, mask)) holes++;
                }
            ModLog.Verbose($"ModTestHooks.PickedHoles(centre={c:F1}, half={half}): {holes} of {points} loaded points, {unloaded} points in zones not loaded");
            return "result " + holes + " holes of " + points + (unloaded > 0 ? " (" + unloaded + " points in zones not loaded, not counted)" : "");
        }

        static int _holesBaseline = -1;

        /// Counts the void points (see pickedHoles) of the picked object's footprint where it stands NOW and keeps the number: a location may have a hole of its own (a shaft, a pit), so the new spot is compared with this number, not with zero.
        [TestHook("MoveIt.holesBaseline")]
        static string HolesBaseline()
        {
            string r = PickedHoles(false, 0);
            _holesBaseline = r.StartsWith("result ") ? int.Parse(r.Split(' ')[1], C) : -1;
            ModLog.Verbose($"ModTestHooks.HolesBaseline: {r} -> baseline {_holesBaseline}");
            return "baseline " + _holesBaseline + " (" + r + ")";
        }

        /// The void points at the picked object's new spot against the baseline taken before the move: "result ok" when there are no more than before, "result worse" with the numbers otherwise.
        [TestHook("MoveIt.holesVsBaseline")]
        static string HolesVsBaseline()
        {
            string r = PickedHoles(false, 0);
            if (_holesBaseline < 0 || !r.StartsWith("result ")) return "result unknown (baseline " + _holesBaseline + ", now: " + r + ")";
            int now = int.Parse(r.Split(' ')[1], C);
            string verdict = now <= _holesBaseline ? "result ok (" + now + " holes now, " + _holesBaseline + " before the move)" : "result worse (" + now + " holes now, " + _holesBaseline + " before the move)";
            ModLog.Verbose($"ModTestHooks.HolesVsBaseline: {verdict}");
            return verdict;
        }

        /// Ground against the world generator at (picked start or picked now) + dx, dz (0.0 = natural), and the plants within `radius` there, "natural=0.0 plants=5".
        [TestHook("MoveIt.pickedGround")]
        static string PickedGround(bool atOld = false, double dx = 0, double dz = 0, double radius = 10)
        {
            GameObject go = PickedObject();
            if (go == null || ZoneSystem.instance == null || WorldGenerator.instance == null) return "nothing picked, or no world";
            Vector3 c = (atOld ? _pickedStart : go.transform.position) + new Vector3((float)dx, 0f, (float)dz);
            float natural = ZoneSystem.instance.GetGroundHeight(c) - WorldGenerator.instance.GetHeight(c.x, c.z);
            int plants = 0;
            foreach (ZNetView v in Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None))
            {
                if (v == null || !v.IsValid() || v.GetComponent<Piece>() != null || v.GetComponent<LocationProxy>() != null) continue;
                if (v.GetComponent<TreeBase>() == null && v.GetComponent<Pickable>() == null && v.GetComponent<Destructible>() == null && v.GetComponent<MineRock5>() == null && v.GetComponent<MineRock>() == null) continue;
                Vector3 d = v.transform.position - c;
                if (new Vector2(d.x, d.z).magnitude <= radius) plants++;
            }
            // the world generator's height is not the heightmap's in every biome (swamp ground lies a constant 10-16 m lower): judge against the offset 60 m around the spot
            var ring = new System.Collections.Generic.List<float>();
            for (int k = 0; k < 8; k++)
            {
                float a = k * Mathf.PI / 4f;
                Vector3 q = c + new Vector3(Mathf.Cos(a) * 30f, 0f, Mathf.Sin(a) * 30f);
                // a point in a zone that is not loaded has no heightmap: its "ground" is the generator's own height (0.0) and would skew the reference
                float ringHeight;
                if (!Heightmap.GetHeight(q, out ringHeight))
                {
                    continue;
                }
                ring.Add(ringHeight - WorldGenerator.instance.GetHeight(q.x, q.z));
            }
            if (ring.Count == 0)
            {
                return "natural=" + natural.ToString("0.0", C) + " ring=none (no loaded zone around) plants=" + plants + " within=no";
            }
            ring.Sort();
            float offset = ring[ring.Count / 2];
            float rel = natural - offset;
            return "natural=" + (System.Math.Round(natural, 1) + 0d).ToString("0.0", C) + " ring=" + (System.Math.Round(offset, 1) + 0d).ToString("0.0", C) + " plants=" + plants
                   + (System.Math.Abs(rel) <= 1.5f ? " within=yes" : " within=no");
        }
        /// Height of the ground against the world generator at 0, 4, 8, 12, 20, 30 m east of the picked object (or of its old spot): "r0=-12.2 r4=..." - shows how far a carved pit reaches.
        [TestHook("MoveIt.pickedScan")]
        static string PickedScan(bool atOld = false)
        {
            GameObject go = PickedObject();
            if (go == null || ZoneSystem.instance == null || WorldGenerator.instance == null) return "nothing picked, or no world";
            Vector3 c = atOld ? _pickedStart : go.transform.position;
            string s = "";
            foreach (float d in new[] { 0f, 4f, 8f, 12f, 20f, 30f })
            {
                Vector3 p = c + new Vector3(d, 0f, 0f);
                float dh = ZoneSystem.instance.GetGroundHeight(p) - WorldGenerator.instance.GetHeight(p.x, p.z);
                s += "r" + d.ToString("0", C) + "=" + (System.Math.Round(dh, 1) + 0d).ToString("0.0", C) + " ";
            }
            return s.Trim();
        }

        /// The ground ops of the mod are made and registered (ObjectDB knows the level / paint ops by name).
        [TestHook("MoveIt.groundOps")]
        static string GroundOpsReady()
        {
            bool known = ObjectDB.instance != null && ObjectDB.instance.TryGetTerrainOp("MoveIt_Level_9", out TerrainOp op) && op != null;
            return GroundOps.OpCount + " made, level 9 registered=" + known;
        }

        /// Puts a Move Tool of `level` (1-3) into the player's inventory and holds it, so the real mouse / key path can be tried (a test or Claude drives the game window).
        [TestHook("MoveIt.holdTool")]
        static string HoldTool(int level = 3)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return "no player";
            if (!MoveToolItem.Exists()) return "the Move Tool prefab does not exist";
            GameObject prefab = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(MoveToolItem.PrefabName) : null;
            ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            if (drop == null) return "the Move Tool is not in the ObjectDB";
            ItemDrop.ItemData item = drop.m_itemData.Clone();
            item.m_quality = level;
            item.m_dropPrefab = prefab;
            if (!p.GetInventory().AddItem(item)) return "inventory full";
            p.EquipItem(item, true);
            return "holding the Move Tool, level " + level;
        }

        static Camera _sideCam;

        /// A second camera drawn over the game view, `distance` m from the player's right hand: from the player's "right" side, the "front" or the "top" (user 2026-12-02: check where the tool sits in the hand). "off" removes it. Returns where it stands, or why not.
        [TestHook("MoveIt.sideCam")]
        static string SideCam(string from = "right", double distance = 1.4)
        {
            Player p = Player.m_localPlayer;
            if (from == "off")
            {
                if (_sideCam != null) UnityEngine.Object.Destroy(_sideCam.gameObject);
                _sideCam = null;
                return "side camera off";
            }
            Animator anim = p != null ? p.GetComponentInChildren<Animator>() : null;
            Transform hand = anim != null ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            Camera main = Camera.main;
            if (hand == null || main == null) return "no right hand or no main camera";
            if (_sideCam == null)
            {
                var go = new GameObject("MoveItSideCam");
                _sideCam = go.AddComponent<Camera>();
            }
            _sideCam.CopyFrom(main);
            _sideCam.depth = main.depth + 10f;
            _sideCam.clearFlags = CameraClearFlags.Skybox;
            _sideCam.fieldOfView = 40f;
            Transform body = p.transform;
            if (from == "scene")
            {
                // README picture: a little behind and to the right of the player, a bit above, looking past the player's tool at what is ahead
                Vector3 camAt = body.position - body.forward * (float)distance + body.right * 1.3f + Vector3.up * 2.1f;
                _sideCam.fieldOfView = 55f;
                _sideCam.transform.position = camAt;
                _sideCam.transform.LookAt(body.position + body.forward * 9f + Vector3.up * 1.4f);
                ModLog.Verbose($"ModTestHooks.SideCam(scene): camera at {camAt:F2}");
                return "side camera scene at " + camAt.x.ToString("0.0", C) + "," + camAt.y.ToString("0.0", C) + "," + camAt.z.ToString("0.0", C);
            }
            Vector3 dir = from == "front" ? body.forward : from == "top" ? Vector3.up : body.right;
            Vector3 pos = hand.position + dir * (float)distance;
            _sideCam.transform.position = pos;
            _sideCam.transform.LookAt(hand.position + body.forward * 0.25f, from == "top" ? body.forward : Vector3.up);
            ModLog.Verbose($"ModTestHooks.SideCam({from}): camera at {pos:F2}, hand at {hand.position:F2}");
            return "side camera " + from + " at " + pos.x.ToString("0.0", C) + "," + pos.y.ToString("0.0", C) + "," + pos.z.ToString("0.0", C);
        }

        static Vector3 PartCenter(Transform root, string partName)
        {
            // the centre of the part's mesh in world space from its transform (Renderer.bounds is only refreshed when the frame is drawn, so it lags a pose written this frame)
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name != partName) continue;
                MeshFilter filter = r.GetComponent<MeshFilter>();
                return filter != null && filter.sharedMesh != null ? r.transform.TransformPoint(filter.sharedMesh.bounds.center) : r.bounds.center;
            }
            ModLog.Verbose($"ModTestHooks.PartCenter: returns zero, no part '{partName}' under {root.name}");
            return Vector3.zero;
        }

        static Vector3 BonePos(Animator anim, HumanBodyBones bone)
        {
            Transform t = anim.GetBoneTransform(bone);
            if (t == null) ModLog.Verbose($"ModTestHooks.BonePos: returns zero, no bone {bone}");
            return t != null ? t.position : Vector3.zero;
        }

        /// A point's offset from `from`, in the player's frame (metres).
        static string Rel(Transform body, Vector3 from, Vector3 point)
        {
            Vector3 d = point - from;
            string text = $"fwd {Vector3.Dot(d, body.forward):0.000} right {Vector3.Dot(d, body.right):0.000} up {Vector3.Dot(d, body.up):0.000}";
            if (RuleLog.IsOn()) ModLog.Every("ModTestHooks.Rel", 2d, $"ModTestHooks.Rel(from={from:F3}, point={point:F3}): returns {text}");
            return text;
        }

        static string InBody(Transform body, Vector3 worldDir)
        {
            string text = $"fwd {Vector3.Dot(worldDir, body.forward):0.00} right {Vector3.Dot(worldDir, body.right):0.00} up {Vector3.Dot(worldDir, body.up):0.00}";
            if (RuleLog.IsOn()) ModLog.Every("ModTestHooks.InBody", 2d, $"ModTestHooks.InBody(worldDir={worldDir:F2}): returns {text}");
            return text;
        }

        /// Where the held Move Tool points, measured in the player's own frame (user 2026-12-02: its front beam must point forward, where the player looks).
        /// beam = from the pommel to the glowing muzzle (the model's long axis), top = from the grip to the vent plate; attachX/Y/Z are the axes of the hand's "attach" node.
        /// Also gives the local rotation of the visual under "attach" and the one that would put beam forward with top up. Returns why not when the tool is not held.
        [TestHook("MoveIt.toolAim")]
        static string ToolAim()
        {
            Player p = Player.m_localPlayer;
            Transform visual = null;
            if (p != null)
                foreach (Transform t in p.GetComponentsInChildren<Transform>(true))
                    if (t.name == "MoveItToolVisual") { visual = t; break; }
            if (visual == null) { ModLog.Verbose($"ModTestHooks.ToolAim: returns 'no tool visual', player={p}"); return "no tool visual in the hand"; }
            MoveToolHand.AttachTo(p).ApplyPose();
            Transform body = p.transform;
            // beam: from the stock's rear cap to the glowing muzzle (both at the barrel's height, so no grip tilt in it); top: across the beam and the sideways axis, on the side of the vent plate
            Vector3 beam = (PartCenter(visual, "head_core_glow") - PartCenter(visual, "stock_cap_bronze")).normalized;
            Vector3 side = (PartCenter(visual, "plate_bronze_r") - PartCenter(visual, "plate_bronze_l")).normalized;
            Vector3 top = Vector3.Cross(beam, side).normalized;
            if (Vector3.Dot(top, PartCenter(visual, "vent_tin") - PartCenter(visual, "grip_leather")) < 0f) top = -top;
            Transform attach = visual.parent;
            Quaternion delta = Quaternion.LookRotation(body.forward, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(beam, top));
            Quaternion wanted = Quaternion.Inverse(attach.rotation) * (delta * visual.rotation);
            Vector3 beamLocal = visual.InverseTransformDirection(beam);
            Vector3 topLocal = visual.InverseTransformDirection(top);
            string text = $"beam [{InBody(body, beam)}] top [{InBody(body, top)}] beamInModel {beamLocal:F2} topInModel {topLocal:F2} attachX [{InBody(body, attach.right)}] attachY [{InBody(body, attach.up)}] attachZ [{InBody(body, attach.forward)}] visualLocal {visual.localEulerAngles:F1} wantedLocal {wanted.eulerAngles:F1}";
            // the grip against the right hand's fingers (user 2026-12-02: "the hand does not grip the handle"): the fingers close round an axis parallel to the knuckle line
            // (index to little finger), so the handle's axis (the model's top) must lie along it and the grip's centre must sit inside the curled fingers
            Animator anim = p.GetComponentInChildren<Animator>();
            Vector3 grip = PartCenter(visual, "grip_leather");
            Vector3 gripAxis = top;
            string fingers = "no animator";
            if (anim != null)
            {
                Vector3 indexProx = BonePos(anim, HumanBodyBones.RightIndexProximal), littleProx = BonePos(anim, HumanBodyBones.RightLittleProximal);
                Vector3 middleProx = BonePos(anim, HumanBodyBones.RightMiddleProximal), middleDist = BonePos(anim, HumanBodyBones.RightMiddleDistal);
                Vector3 thumbDist = BonePos(anim, HumanBodyBones.RightThumbDistal), palm = BonePos(anim, HumanBodyBones.RightHand);
                Vector3 knuckle = (littleProx - indexProx).normalized;
                fingers = $"knuckleLine [{InBody(body, knuckle)}] gripAxis.knuckle {Vector3.Dot(gripAxis, knuckle):0.00} gripFrom: palm [{Rel(body, grip, palm)}] indexProx [{Rel(body, grip, indexProx)}] middleProx [{Rel(body, grip, middleProx)}] middleDist [{Rel(body, grip, middleDist)}] littleProx [{Rel(body, grip, littleProx)}] thumbDist [{Rel(body, grip, thumbDist)}]";
            }
            text += " | " + fingers;
            ModLog.Verbose($"ModTestHooks.ToolAim: returns {text}");
            return text;
        }

        /// Sets the right-arm muscles the Move Tool hand writes (forearm twist, hand down-up, hand in-out, each -1..1; 9 = leave the game's value). Used to find the grip pose; the values worth keeping go into MoveToolHand.
        [TestHook("MoveIt.handTune")]
        static string HandTune(double twist = 9d, double downUp = 9d, double inOut = 9d, double armDownUp = 9d, double armFrontBack = 9d, double stretch = 9d)
        {
            if (twist <= 2d) MoveToolHand.ForearmTwist = (float)twist;
            if (downUp <= 2d) MoveToolHand.HandDownUp = (float)downUp;
            if (inOut <= 2d) MoveToolHand.HandInOut = (float)inOut;
            if (armDownUp <= 2d) MoveToolHand.ArmDownUp = (float)armDownUp;
            if (armFrontBack <= 2d) MoveToolHand.ArmFrontBack = (float)armFrontBack;
            if (stretch <= 2d) MoveToolHand.ForearmStretch = (float)stretch;
            string text = $"hand tune: armDownUp {MoveToolHand.ArmDownUp}, armFrontBack {MoveToolHand.ArmFrontBack}, stretch {MoveToolHand.ForearmStretch}, twist {MoveToolHand.ForearmTwist}, downUp {MoveToolHand.HandDownUp}, inOut {MoveToolHand.HandInOut}";
            ModLog.Verbose($"ModTestHooks.HandTune(twist={twist}, downUp={downUp}, inOut={inOut}, armDownUp={armDownUp}, armFrontBack={armFrontBack}, stretch={stretch}): returns {text}");
            return text;
        }

        /// True when the held Move Tool's front beam points within about 15 degrees of where the player looks (forward dot above 0.96) and its top points up (above 0.8). False (with the measured values in the log) otherwise or when no tool is held.
        [TestHook("MoveIt.toolAimOk")]
        static bool ToolAimOk()
        {
            Player p = Player.m_localPlayer;
            Transform visual = null;
            if (p != null)
                foreach (Transform t in p.GetComponentsInChildren<Transform>(true))
                    if (t.name == "MoveItToolVisual") { visual = t; break; }
            if (visual == null) { ModLog.Verbose($"ModTestHooks.ToolAimOk: returns false, no tool visual, player={p}"); return false; }
            MoveToolHand.AttachTo(p).ApplyPose();
            Vector3 beam = (PartCenter(visual, "head_core_glow") - PartCenter(visual, "stock_cap_bronze")).normalized;
            Vector3 side = (PartCenter(visual, "plate_bronze_r") - PartCenter(visual, "plate_bronze_l")).normalized;
            Vector3 top = Vector3.Cross(beam, side).normalized;
            if (Vector3.Dot(top, PartCenter(visual, "vent_tin") - PartCenter(visual, "grip_leather")) < 0f) top = -top;
            float forward = Vector3.Dot(beam, p.transform.forward);
            float up = Vector3.Dot(top, Vector3.up);
            bool ok = forward > 0.96f && up > 0.8f;
            ModLog.Verbose($"ModTestHooks.ToolAimOk: returns {ok}, beam forward {forward:0.00} (needs above 0.96), top up {up:0.00} (needs above 0.8)");
            return ok;
        }

        /// The Move Tool item exists in the game (clone made, recipe registered).
        [TestHook("MoveIt.toolExists")]
        static bool ToolExists() { return MoveToolItem.Exists(); }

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
