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
    /// <summary>DrakesTestLab hooks, part of <see cref="ModTestHooks"/>: Picking a tree / rock / location to move, finding locations in the game's list, and the checks on the picked object (moved, offset, look, void points, dungeon).</summary>
    internal static partial class ModTestHooks
    {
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

        /// The OLD way to move the picked object east (diagnosis only; D-033: the tests move with the tool in hand, MoveIt.pickedMoveAway): sends the move through the network call. Returns "sent ..." or why not.
        [TestHook("MoveIt.pickedMoveAwayDirect")]
        static string PickedMoveAwayDirect(double extra = 12)
        {
            GameObject go = PickedObject();
            if (go == null) return "nothing picked, or it is not loaded";
            Vector3 at = go.transform.position;
            _awayOffset = AwayOffsetFor(go, extra);
            _awayTries = 1;
            _awaySentAt = Time.time;
            StandBetween(at, at + _awayOffset);
            return SendOp(MoveOp.Move, go, _pickedLevel, _awayOffset, true) + " dx=" + _awayOffset.x.ToString("0", C) + " dy=" + _awayOffset.y.ToString("0.0", C);
        }

        /// How far the picked object is moved away: east by 2 x its exterior radius + `extra` m (further when the tool's ground square needs it), the height following the ground there. Shared by the hook-driven move and the move with the tool in hand.
        static Vector3 AwayOffsetFor(GameObject go, double extra)
        {
            float dx = Mathf.Max(14f, 2f * _pickedRadius + (float)extra);
            // the tool levels a square of its own half side around the new spot, plus a blend, and the old-spot check samples 10 m around the old centre: the spots must be further apart than that
            // (gate2: WoodHouse1 moved 28 m with a 39 m square, StoneHouse3 24/26, RockSpire1 20/29, SwampHut1 28/12 all read the NEW level at the old centre)
            ZNetView nv = go.GetComponent<ZNetView>();
            ZDO pz = nv != null && nv.IsValid() ? nv.GetZDO() : null;
            if (pz != null)
            {
                bool loc = go.GetComponent<LocationProxy>() != null;
                var parts = loc ? Features.Moves.Infrastructure.LocationMover.Parts(pz, Features.Moves.Infrastructure.LocationMover.ZoneLocationOf(pz)?.m_exteriorRadius ?? 20f) : null;
                int half = Features.Moves.Infrastructure.MoveNetwork.FootprintHalfSide(pz, parts);
                float apart = 2f * half + 12f + 10f;
                ModLog.Verbose($"ModTestHooks.PickedMoveAway: tool footprint half side {half} -> at least {apart:F0} m apart (radius rule gave {dx:F0} m)");
                dx = Mathf.Max(dx, apart);
            }
            // the real tool aims at the ground, so the new height follows the ground there; the object keeps its height above the ground it stood on (the ancient station sat 60 m under the new ground when only x changed)
            Vector3 at = go.transform.position;
            float dy = ZoneSystem.instance == null ? 0f : ZoneSystem.instance.GetGroundHeight(at + new Vector3(dx, 0f, 0f)) - ZoneSystem.instance.GetGroundHeight(at);
            var offset = new Vector3(dx, dy, 0f);
            ModLog.Verbose($"ModTestHooks.AwayOffsetFor({go.name}): returns {offset}");
            return offset;
        }

        static Vector3 _awayOffset;
        static int _awayTries;
        static float _awaySentAt;
        const int AwayMaxTries = 25;

        /// The real tool aims at a spot within the player's reach, so the old AND the new ground are always loaded around the player. A lab move is sent from wherever the test stands (diag6: the new spot, 40 to 100 m east, had no tiles) - stand halfway so both are loaded.
        static string StandBetween(Vector3 oldAt, Vector3 newAt)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return "no player";
            Vector3 mid = (oldAt + newAt) * 0.5f;
            bool bothLoaded = ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(oldAt) && ZoneSystem.instance.IsZoneLoaded(newAt);
            string result = "both spots already loaded: player stays";
            if (!bothLoaded)
            {
                float y = ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(mid) ? ZoneSystem.instance.GetGroundHeight(mid) : oldAt.y;
                p.transform.position = new Vector3(mid.x, Mathf.Max(y, oldAt.y) + 3f, mid.z);
                Rigidbody body = p.GetComponent<Rigidbody>();
                if (body != null) body.linearVelocity = Vector3.zero;
                result = "player stands halfway at " + mid.x.ToString("0", C) + "," + mid.z.ToString("0", C);
            }
            ModLog.Decision("test hook stand between", bothLoaded ? "stay" : "halfway", $"old={oldAt:F0}, new={newAt:F0}, old loaded={ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(oldAt)}, new loaded={ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(newAt)}");
            return result;
        }

        /// A refusal because the new ground is not loaded yet is sent again after a second (up to AwayMaxTries times): the tiles need a few frames after the player came closer. Returns what was done, for the log.
        static string ResendAway(GameObject go)
        {
            string last = MoveNetwork.LastResult;
            string result = "no resend";
            bool notLoaded = last != null && last.StartsWith("refused", System.StringComparison.Ordinal) && last.IndexOf("not loaded", System.StringComparison.Ordinal) >= 0;
            if (notLoaded && _awayTries > 0 && _awayTries < AwayMaxTries && Time.time - _awaySentAt >= 1f && go != null)
            {
                _awayTries++;
                _awaySentAt = Time.time;
                result = "resent (try " + _awayTries + "): " + SendOp(MoveOp.Move, go, _pickedLevel, _awayOffset, true);
            }
            if (ModLog.IsDue("ModTestHooks.ResendAway", 2d)) ModLog.Every("ModTestHooks.ResendAway", 2d, $"ModTestHooks.ResendAway: last='{last}', not loaded={notLoaded}, tries={_awayTries}/{AwayMaxTries} -> {result}");
            return result;
        }

        /// "moved" once the picked object stands more than 1 m from where it was picked, else "waiting".
        [TestHook("MoveIt.pickedMoved")]
        static string PickedMoved()
        {
            GameObject go = PickedObject();
            bool moved = go != null && Vector3.Distance(go.transform.position, _pickedStart) > 1f;
            if (!moved && _tmStep != ToolMoveStep.None) ToolMoveTick(go);
            if (!moved && _awayTries > 0) ResendAway(go);
            // the server's last answer goes into the text, so a test that waits for the move shows WHY it did not happen (a refusal reads "dungeons and dungeon entrances are never moved")
            return moved ? "moved" : "waiting (picked " + (go != null) + ", last result: " + MoveNetwork.LastResult + (_tmNote.Length > 0 ? ", tool: " + _tmNote : "") + ")";
        }

        /// "back" once the picked object stands within 1 m of where it was picked (after an undo or a reset), else "away d=<metres>" (an undo / reset is only done when this says back).
        [TestHook("MoveIt.pickedBack")]
        static string PickedBack()
        {
            GameObject go = PickedObject();
            if (go == null) return "nothing picked, or it is not loaded";
            float d = Vector3.Distance(go.transform.position, _pickedStart);
            string text = d <= 1f ? "back" : "away d=" + d.ToString("0.0", C);
            if (ModLog.IsDue("ModTestHooks.PickedBack", 2d)) ModLog.Every("ModTestHooks.PickedBack", 2d, $"ModTestHooks.PickedBack: returns {text} (at {go.transform.position:F1}, picked at {_pickedStart:F1})");
            return text;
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
            ModLog.Verbose($"ModTestHooks.FindLocation(name={name}, radius={radius:F0}, from={from:F0}): {(found != null ? found.name : "<none>")} (exact={exact != null}), loaded location objects in the world: {(seen.Length == 0 ? "<none>" : seen.Trim())}");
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
            _awayTries = 0;          // a resend belongs to the move of THIS pick only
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

        /// Diagnosis (plain-seed probe, plan 3b-c): the game's own location list (it holds every location of the world, loaded or not) - the nearest `max` entries whose name starts with `name`, with their position and distance from (x, z). Tells "the world has no such location here" from "it is there but not spawned yet".
        [TestHook("MoveIt.locationList")]
        static string LocationList(string name, double x = 0, double z = 0, int max = 5)
        {
            ZoneSystem zs = ZoneSystem.instance;
            if (zs == null) return "no ZoneSystem";
            var found = new System.Collections.Generic.List<System.Collections.Generic.KeyValuePair<float, string>>();
            foreach (var kv in zs.m_locationInstances)
            {
                string n = kv.Value.m_location != null ? kv.Value.m_location.m_prefabName : "?";
                if (!n.StartsWith(name, System.StringComparison.OrdinalIgnoreCase)) continue;
                Vector3 p = kv.Value.m_position;
                float d = new Vector2(p.x - (float)x, p.z - (float)z).magnitude;
                found.Add(new System.Collections.Generic.KeyValuePair<float, string>(d, n + " at " + p.x.ToString("0", C) + "," + p.z.ToString("0", C) + " (" + d.ToString("0", C) + " m, placed=" + kv.Value.m_placed + ")"));
            }
            found.Sort((a, b) => a.Key.CompareTo(b.Key));
            string list = "";
            for (int i = 0; i < found.Count && i < max; i++) list += found[i].Value + "; ";
            string r = "list: " + found.Count + " of '" + name + "' in the world, nearest: " + (list.Length == 0 ? "<none>" : list) + " [world has " + zs.m_locationInstances.Count + " locations]";
            ModLog.Verbose($"ModTestHooks.LocationList: {r}");
            return r;
        }

        /// Writes the game's whole placed-location list (prefab name, x, y, z, placed flag) to `path` as a tab separated file, one line per location, sorted by name then distance from the world centre. Used to give feature mods exact positions (Claude\template ... known-locations.json); read-only.
        [TestHook("MoveIt.dumpLocations")]
        static string DumpLocations(string path)
        {
            ZoneSystem zs = ZoneSystem.instance;
            if (zs == null) return "no ZoneSystem";
            var lines = new System.Collections.Generic.List<string>();
            foreach (var kv in zs.m_locationInstances)
            {
                string n = kv.Value.m_location != null ? kv.Value.m_location.m_prefabName : "?";
                Vector3 p = kv.Value.m_position;
                lines.Add(n + "\t" + p.x.ToString("0.0", C) + "\t" + p.y.ToString("0.0", C) + "\t" + p.z.ToString("0.0", C) + "\t" + kv.Value.m_placed);
            }
            lines.Sort(System.StringComparer.OrdinalIgnoreCase);
            System.IO.File.WriteAllLines(path, lines.ToArray());
            string r = "dumped " + lines.Count + " locations to " + path;
            ModLog.Info($"ModTestHooks.DumpLocations: {r}");
            return r;
        }

        /// Diagnosis: where the void points of the picked object's footprint are (offset from its centre, height of the ground there, the game's own height under it), first 15.
        [TestHook("MoveIt.pickedHoleList")]
        static string PickedHoleList(bool atOld = false)
        {
            GameObject go = PickedObject();
            if (go == null) return "nothing picked, or it is not loaded";
            Vector3 c = atOld ? _pickedStart : go.transform.position;
            int half = Mathf.Clamp(Mathf.CeilToInt(_pickedRadius + 4f), 8, 60);
            int mask = LayerMask.GetMask("terrain", "Default", "static_solid", "piece", "Default_small");
            var sb = new System.Text.StringBuilder("centre " + c.x.ToString("0.0", C) + "," + c.y.ToString("0.0", C) + "," + c.z.ToString("0.0", C) + " half " + half + ": ");
            int n = 0;
            for (int x = -half; x <= half; x += 2)
                for (int z = -half; z <= half; z += 2)
                {
                    Vector3 o = new Vector3(c.x + x, c.y + 60f, c.z + z);
                    if (ZoneSystem.instance == null || !ZoneSystem.instance.IsZoneLoaded(o)) continue;
                    if (Physics.Raycast(o, Vector3.down, 200f, mask)) continue;
                    n++;
                    if (n <= 15) sb.Append("[" + x + "," + z + " ground " + ZoneSystem.instance.GetGroundHeight(o).ToString("0.0", C) + "] ");
                }
            string r = sb.ToString() + "total " + n;
            ModLog.Verbose($"ModTestHooks.PickedHoleList: {r}");
            return r;
        }
    }
}
