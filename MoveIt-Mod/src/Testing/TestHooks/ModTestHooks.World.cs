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
    /// <summary>DrakesTestLab hooks, part of <see cref="ModTestHooks"/>: Teleports, the world-ready check and keeping the test player alive and still (god mode, fly) on far-away spots.</summary>
    internal static partial class ModTestHooks
    {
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
            EnsureGod(p, "teleport");
            p.SetHealth(p.GetMaxHealth());
            ModLog.Verbose($"ModTestHooks.Teleport: state at departure: {DescribeState(p)}");
            p.TeleportTo(at, p.transform.rotation, true);
            ModLog.Verbose($"ModTestHooks.Teleport: to {at:F1}");
            return "teleporting to " + at.x.ToString("0", C) + "," + at.y.ToString("0", C) + "," + at.z.ToString("0", C);
        }

        /// Puts the player at the instance of location `name` that the game's own list holds nearest to the map-data position x, z (world 2026-12-02: BigRockClearing was 344 m from the position of the map data, so a plain teleport never loaded it). The text says how far the map data was off.
        [TestHook("MoveIt.teleportToLocation")]
        static string TeleportToLocation(string name, double x, double z, double minOrigin = 0, double standOff = 0)
        {
            // standOff (user 2026-12-03, tar pits): stop this many metres short of the location, on the side of the world centre, so the player is not inside it (the tar particles of a pit slowed the game to ~1 fps)
            // minOrigin: skip instances closer than this to the world centre when a further one exists (fix1 2026-12-02: the zones round the spawn of the lab world were generated before the locations were
            // placed, so Eikthyrnir 196,-1 and ShipSetting01 71,188 are in the game's list as placed but no location object ever loads there)
            ZoneSystem zs = ZoneSystem.instance;
            if (Player.m_localPlayer == null || zs == null) return "no player or world";
            Vector3 best = Vector3.zero;
            float bestD = float.MaxValue;
            bool exactFound = false;
            foreach (var kv in zs.m_locationInstances)
            {
                string n = kv.Value.m_location != null ? kv.Value.m_location.m_prefabName : "";
                bool exact = string.Equals(n, name, System.StringComparison.OrdinalIgnoreCase);
                if (!exact && !n.StartsWith(name, System.StringComparison.OrdinalIgnoreCase)) continue;
                if (exactFound && !exact) continue;
                Vector3 p = kv.Value.m_position;
                if (minOrigin > 0 && new Vector2(p.x, p.z).magnitude < minOrigin) continue;
                float d = new Vector2(p.x - (float)x, p.z - (float)z).magnitude;
                if ((exact && !exactFound) || d < bestD) { best = p; bestD = d; if (exact) exactFound = true; }
            }
            if (bestD == float.MaxValue && minOrigin > 0) return TeleportToLocation(name, x, z, 0, standOff);      // nothing further out: take what the list has
            if (bestD == float.MaxValue) return "teleporting to the map data position (no '" + name + "' in the game's list): " + Teleport(x, z);
            Vector3 stand = best;
            if (standOff > 0)
            {
                Vector2 toCentre = new Vector2(-best.x, -best.z);
                toCentre = toCentre.sqrMagnitude < 1f ? Vector2.right : toCentre.normalized;
                stand = new Vector3(best.x + toCentre.x * (float)standOff, best.y, best.z + toCentre.y * (float)standOff);
                ModLog.Verbose($"ModTestHooks.TeleportToLocation: standing {standOff:F0} m short of {name} at {best:F0}, at {stand:F0}");
            }
            string moved = Teleport(stand.x, stand.z);
            string note = bestD > 30f ? " (the game's list holds " + name + " " + bestD.ToString("0", C) + " m from the map data position " + x.ToString("0", C) + "," + z.ToString("0", C) + ")" : "";
            ModLog.Verbose($"ModTestHooks.TeleportToLocation({name}, {x:F0}, {z:F0}): nearest instance {best:F0}, {bestD:F0} m from the map data");
            return moved + note;
        }

        static readonly System.Globalization.CultureInfo C = System.Globalization.CultureInfo.InvariantCulture;

        static bool _flyByTest;

        /// The `fly` dev command (user 2026-12-02): after a teleport the player floats where it arrived, so a steep slope or a collider that is not loaded yet cannot slide or drop it away while the world loads. It stays on for the whole run (every test starts with the arena hook, which turns it on, and nothing turns it off).
        static void HoldStill(Player p)
        {
            // god mode and full health again on every call: a respawned player is a new object without it (ashlands lava killed the player at CharredFortress)
            EnsureGod(p, "holdStill");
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
                ModLog.Warn($"ModTestHooks.WorldReady: no local player, respawn requested (last state seen {Time.realtimeSinceStartup - _lastSeenAt:F1} s ago: {_lastSeen})");
                return false;
            }
            if (p != null)
            {
                EnsureGod(p, "worldReady");
                _lastSeen = DescribeState(p); _lastSeenAt = Time.realtimeSinceStartup;
            }
            if (p != null && _teleportTarget.HasValue)
            {
                Vector3 d = p.transform.position - _teleportTarget.Value;
                if (p.IsTeleporting() || new Vector2(d.x, d.z).magnitude > 40f)
                {
                    ModLog.Every("ModTestHooks.WorldReady:away", 5d, $"ModTestHooks.WorldReady: returns False, the player is not at the target yet (player at {p.transform.position:F1}, target {_teleportTarget.Value:F1}, distance {new Vector2(d.x, d.z).magnitude:F0} m, {DescribeState(p)})");
                    return false;
                }
                HoldStill(p);
            }
            // the flying player floats where the game dropped it, up to ~15 m above a big structure's ground (gate1/probe5: CharredFortress 12.6 m, DN_hut 9 m): look 100 m down, not 12 m
            bool ground = p != null && Physics.Raycast(p.transform.position + Vector3.up * 3f, Vector3.down, 100f, LayerMask.GetMask("terrain", "Default", "static_solid"));
            // why it is not ready is in the log (user 2026-12-02: 22 spots never got ready and the result said only False)
            Vector3 at = p != null ? p.transform.position : Vector3.zero;
            float terrain = ZoneSystem.instance != null ? ZoneSystem.instance.GetGroundHeight(at) : float.NaN;
            ModLog.Every("ModTestHooks.WorldReady:why", 5d, $"ModTestHooks.WorldReady: returns {ground} (player at {at:F1}, target {(_teleportTarget.HasValue ? _teleportTarget.Value.ToString("F1") : "none")}, teleporting={(p != null && p.IsTeleporting())}, god={(p != null && p.InGodMode())}, fly={(p != null && p.IsDebugFlying())}, ground height {terrain:F1}, zone loaded={(ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(at))})");
            return ground;
        }
    }
}
