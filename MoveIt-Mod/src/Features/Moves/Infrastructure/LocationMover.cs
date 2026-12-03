using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using MoveIt.Core;
using MoveIt.Features.Moves.Application;
using MoveIt.Features.Moves.Domain;
using UnityEngine;
using Pose = MoveIt.Features.Moves.Domain.Pose;

namespace MoveIt.Features.Moves.Infrastructure
{
    /// <summary>
    /// Moving a world location (GameResearch.md "World location", D-018 / D-019): the LocationProxy object is the location's place (it rebuilds the decoration
    /// at its own transform, so moving the proxy moves the decoration on every client); the networked parts (walls, trader, chests, spawners) were made ONCE as
    /// independent objects around it and are moved with it (turned about the location's centre); the game's location list (<c>m_locationInstances</c>, keyed by
    /// zone) is updated so Vegvisir and the map icons point to the new spot, and the icons are sent again.
    /// </summary>
    internal static class LocationMover
    {
        static readonly MethodInfo SendIcons = AccessTools.Method(typeof(ZoneSystem), "SendLocationIcons");

        /// <summary>Extra metres (beyond the location radius) within which a GuckSack still belongs to its InfestedTree.</summary>
        const float GuckExtraReach = 10f;

        /// <summary>True when the prefab is a location's proxy (the object a player aims at to select a whole location).</summary>
        internal static bool IsProxy(GameObject prefab)
        {
            bool is_ = prefab != null && prefab.GetComponent<LocationProxy>() != null;
            ModLog.Verbose($"LocationMover.IsProxy({(prefab != null ? prefab.name : "<null>")}): {is_}");
            return is_;
        }

        /// <summary>True when the loaded location object holds a teleport into a dungeon or a dungeon generator (the real marks of a dungeon entrance, D-020); an interior radius alone does not count.</summary>
        internal static bool HoldsDungeon(GameObject loaded)
        {
            Teleport[] tps = loaded != null ? loaded.GetComponentsInChildren<Teleport>(true) : new Teleport[0];
            DungeonGenerator[] gens = loaded != null ? loaded.GetComponentsInChildren<DungeonGenerator>(true) : new DungeonGenerator[0];
            // Only a Teleport is the way in: every real entrance (crypts, caves, MorgenHole, boss rooms) holds two. A DungeonGenerator alone also builds open-air places in place:
            // CampRadial (goblin camps, Ashlands ruins) and even the Dungeon algorithm in Hildir_plainsfortress, which has no teleport (user 2026-12-02: all of those are movable).
            string algos = "";
            foreach (DungeonGenerator g in gens) algos += g.m_algorithm + " ";
            bool dungeon = tps.Length > 0;
            string names = "algorithms=" + algos + ", teleportObjects=";
            foreach (Teleport t in tps) names += t.gameObject.name + "(" + (t.transform.parent != null ? t.transform.parent.name : "-") + ") ";
            ModLog.Verbose($"LocationMover.HoldsDungeon({(loaded != null ? loaded.name : "<null>")}): {dungeon} [teleports={tps.Length}, generators={gens.Length}, {names}]");
            return dungeon;
        }

        /// <summary>The game's description of the location a proxy stands for (null when the list has no such name).</summary>
        internal static ZoneSystem.ZoneLocation ZoneLocationOf(ZDO proxy)
        {
            int hash = proxy.GetInt(ZDOVars.s_location);
            ZoneSystem.ZoneLocation found = null;
            if (ZoneSystem.instance != null)
                foreach (ZoneSystem.ZoneLocation z in ZoneSystem.instance.m_locations)
                    if (z.m_prefabName != null && z.m_prefabName.GetStableHashCode() == hash) { found = z; break; }
            ModLog.Verbose($"LocationMover.ZoneLocationOf({proxy.m_uid}): hash={hash}, found={(found != null ? found.m_prefabName : "<none>")}");
            return found;
        }

        /// <summary>The loaded network objects that belong to the location: inside its radius around the proxy, and not the proxy, a player's piece, a creature, an item, a player or terrain data.</summary>
        internal static List<ZNetView> Parts(ZDO proxy, float radius)
        {
            var parts = new List<ZNetView>();
            Vector3 centre = proxy.GetPosition();
            foreach (ZNetView v in Object.FindObjectsByType<ZNetView>(FindObjectsSortMode.None))
            {
                ZDO z = v != null && v.IsValid() ? v.GetZDO() : null;
                if (z == null || z.m_uid == proxy.m_uid) continue;
                Vector3 d = z.GetPosition() - centre;
                // the green goo (GuckSack, GuckSack_small) hangs high up the big trunk of an InfestedTree, up to about 10 m further out than the location's own radius of 5 m (user 2026-12-02)
                float reach = v.name.StartsWith("GuckSack") ? radius + GuckExtraReach : radius;
                if (new Vector2(d.x, d.z).magnitude > reach) continue;
                if (v.GetComponent<Piece>() != null && z.GetLong(ZDOVars.s_creator, 0L) != 0L) continue;      // a player's own building stays where it is
                if (!IsLocationPart(v)) continue;
                parts.Add(v);
            }
            ModLog.Verbose($"LocationMover.Parts({proxy.m_uid}, radius={radius:F0}): {parts.Count} part(s)");
            return parts;
        }

        /// <summary>Whitelist of what a location is made of (walls and furniture, its trader, containers, spawners, trees, rocks, pickables). Anything else near it (players, creatures, items, terrain data, other locations) is left alone.</summary>
        static bool IsLocationPart(ZNetView v)
        {
            bool part = v.GetComponent<Piece>() != null || v.GetComponent<Trader>() != null || v.GetComponent<Container>() != null || v.GetComponent<CreatureSpawner>() != null
                        || v.GetComponent<TreeBase>() != null || v.GetComponent<TreeLog>() != null || v.GetComponent<Pickable>() != null || v.GetComponent<Destructible>() != null
                        || v.GetComponent<MineRock>() != null || v.GetComponent<MineRock5>() != null;
            if (RuleLog.IsOn()) ModLog.Every("LocationMover.IsLocationPart", 2d, $"LocationMover.IsLocationPart({v.name}): returns {part}");
            return part;
        }

        /// <summary>The box (world, axis aligned) of every solid part of the location, for the size of the ground work.</summary>
        internal static Bounds Footprint(GameObject proxyObject, List<ZNetView> parts, Vector3 centre)
        {
            var box = new Bounds(centre, Vector3.zero);
            bool any = false;
            var roots = new List<GameObject>();
            if (proxyObject != null) roots.Add(proxyObject);
            foreach (ZNetView v in parts) roots.Add(v.gameObject);
            foreach (GameObject go in roots)
                foreach (Collider c in go.GetComponentsInChildren<Collider>())
                {
                    if (c.isTrigger) continue;
                    if (!any) { box = c.bounds; any = true; } else box.Encapsulate(c.bounds);
                }
            ModLog.Verbose($"LocationMover.Footprint(centre={centre:F1}): parts={parts.Count}, solid box size={box.size}");
            return box;
        }

        /// <summary>Server: moves every part by the same turn and shift as the proxy, updates the location list and resends the map icons. Returns the number of parts moved.</summary>
        internal static int MoveWith(ZDO proxy, MovePlan plan, List<ZNetView> parts)
        {
            Vector3 from = PoseConvert.Position(plan.From), to = PoseConvert.Position(plan.To);
            Quaternion turn = PoseConvert.Rotation(plan.To) * Quaternion.Inverse(PoseConvert.Rotation(plan.From));
            int moved = 0;
            foreach (ZNetView v in parts)
            {
                ZDO z = v != null && v.IsValid() ? v.GetZDO() : null;
                if (z == null) continue;
                Vector3 p = to + turn * (z.GetPosition() - from);
                Quaternion q = turn * z.GetRotation();
                MoveNetwork.Place(z, PoseConvert.From(p, q));
                moved++;
            }
            bool rekeyed = Rekey(from, to);
            ModLog.State("location", from.ToString("F1"), to.ToString("F1"), $"{plan.Op}: {moved} part(s) moved with it, location list updated={rekeyed}");
            return moved;
        }

        /// <summary>Puts the location's entry of the game's list on the new spot (its zone key changes when the new spot is in another zone) and resends the icons.</summary>
        static bool Rekey(Vector3 from, Vector3 to)
        {
            ZoneSystem zs = ZoneSystem.instance;
            if (zs == null) { ModLog.Verbose($"LocationMover.Rekey: no ZoneSystem (from={from:F1})"); return false; }
            Vector2s fromZone = ZoneSystem.GetZone(from), toZone = ZoneSystem.GetZone(to);
            if (!zs.m_locationInstances.TryGetValue(fromZone, out ZoneSystem.LocationInstance inst))
            { ModLog.Verbose($"LocationMover.Rekey: no location entry in zone {fromZone} (from={from:F1})"); return false; }
            if (!fromZone.Equals(toZone) && zs.m_locationInstances.ContainsKey(toZone))
            { ModLog.Warn($"LocationMover.Rekey: zone {toZone} already holds a location; the entry keeps its old zone (D-018 own list: later step)"); }
            else
            {
                zs.m_locationInstances.Remove(fromZone);
                zs.m_locationInstances[toZone] = inst;
            }
            inst.m_position = to;
            Vector2s key = zs.m_locationInstances.ContainsKey(toZone) && !fromZone.Equals(toZone) ? toZone : fromZone;
            zs.m_locationInstances[key] = inst;
            SendIcons?.Invoke(zs, new object[] { 0L });
            ModLog.Verbose($"LocationMover.Rekey: entry {inst.m_location.m_prefabName} now at {to:F1} in zone {key}, icons resent");
            return true;
        }
    }

    /// <summary>Test hooks ask which location a proxy is (no logic of their own).</summary>
    internal static class LocationMoverProbe
    {
        internal static ZoneSystem.ZoneLocation Of(ZDO proxy) { ModLog.Verbose($"LocationMoverProbe.Of({proxy.m_uid})"); return LocationMover.ZoneLocationOf(proxy); }
    }
}
