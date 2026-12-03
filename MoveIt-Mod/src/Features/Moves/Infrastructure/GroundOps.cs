using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using KydlCore.Common;
using MoveIt.Features.Moves.Domain;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MoveIt.Features.Moves.Infrastructure
{
    /// <summary>
    /// The ground work of a move (D-008, user 2026-12-01): level the new spot, give it the biome's natural ground (grass in the Meadows, snow in the Deep North,
    /// ash in the Ashlands: paint "Reset" is the game's own "natural ground"), and give the old spot its natural ground, height and plants back.
    /// Uses the SmarterHoe way that SteveTheTroll already proved (DepotGround): own copies of the hoe's terrain op with level / paint set, one per whole-metre size,
    /// registered in ObjectDB on every load (the game finds an op's settings by its name, on every client); every terrain tile under the op is initialised, loaded and
    /// owned before it and force-sent after it. ONE square op per spot, so no ground vertex is levelled twice (TEST-044 of SteveTheTroll: spikes and pits).
    /// </summary>
    internal static partial class GroundOps
    {
        const string OwnBase = "mud_road_v2";
        const float PaintReach = 1.45f;       // the paint is a circle: reaches the corners of the square
        const int MaxPlants = 60;

        static readonly Dictionary<string, GameObject> Ops = new Dictionary<string, GameObject>();
        static readonly MethodInfo CompInit = AccessTools.Method(typeof(TerrainComp), "Initialize");
        static readonly MethodInfo CompCheckLoad = AccessTools.Method(typeof(TerrainComp), "CheckLoad");
        static readonly MethodInfo CompSave = AccessTools.Method(typeof(TerrainComp), "Save");
        static readonly FieldInfo CompInitialized = AccessTools.Field(typeof(TerrainComp), "m_initialized");
        static readonly FieldInfo CompView = AccessTools.Field(typeof(TerrainComp), "m_nview");
        static readonly FieldInfo CompModifiedHeight = AccessTools.Field(typeof(TerrainComp), "m_modifiedHeight");
        static readonly FieldInfo CompLevelDelta = AccessTools.Field(typeof(TerrainComp), "m_levelDelta");
        static readonly FieldInfo CompSmoothDelta = AccessTools.Field(typeof(TerrainComp), "m_smoothDelta");
        static readonly List<Heightmap> Maps = new List<Heightmap>();
        static readonly System.Random Dice = new System.Random();

        /// <summary>The number of ready-made ops (test hooks and the log read it).</summary>
        internal static int OpCount => Ops.Count;

        /// <summary>Makes the ops once the game's prefabs exist.</summary>
        internal static void Start()
        {
            ModLog.Verbose($"GroundOps.Start: ops so far={Ops.Count}");
            KyPrefabs.WhenVanillaAvailable(MakeAll);
        }

        static void MakeAll()
        {
            for (int h = GroundRules.MinHalfSide; h <= GroundRules.MaxHalfSide; h++)
            {
                Make(GroundRules.OpName("Level", h), h, true);
                Make(GroundRules.OpName("Paint", h), h, false);
            }
            ModLog.Info($"GroundOps.MakeAll: {Ops.Count} terrain ops made from {OwnBase}");
        }

        static void Make(string name, int half, bool level)
        {
            if (Ops.ContainsKey(name)) { ModLog.Verbose($"GroundOps.Make({name}): already made"); return; }
            GameObject clone = KyPrefabs.Clone(name, OwnBase);
            TerrainOp op = clone != null ? clone.GetComponent<TerrainOp>() : null;
            if (op == null) { ModLog.Warn($"GroundOps.Make({name}): could not copy '{OwnBase}' (clone found={clone != null})"); return; }
            foreach (ZNetView v in clone.GetComponents<ZNetView>()) Object.DestroyImmediate(v);      // local only: the op applies itself and is gone
            foreach (Piece p in clone.GetComponents<Piece>()) Object.DestroyImmediate(p);
            TerrainOp.Settings s = op.m_settings;
            s.m_level = level;
            s.m_levelRadius = half;
            s.m_square = true;
            s.m_levelOffset = 0f;
            s.m_raise = false;
            s.m_smooth = false;
            s.m_paintCleared = true;
            s.m_paintType = TerrainModifier.PaintType.Reset;      // the game's own "natural ground" of the biome
            s.m_paintRadius = half * PaintReach;
            s.m_paintHeightCheck = false;
            op.m_spawnOnPlaced = null;
            Ops[name] = clone;
            ModLog.Verbose($"GroundOps.Make({name}): level={level}, half side={half}, paint radius={s.m_paintRadius}");
        }

        /// <summary>ObjectDB is made anew for the main menu and every world: the ops go into its list each time (Integrations/Harmony/GroundOpsPatches.cs).</summary>
        internal static void RegisterOwn()
        {
            ObjectDB db = ObjectDB.instance;
            if (db == null) { ModLog.Verbose($"GroundOps.RegisterOwn: no ObjectDB yet (ops made={Ops.Count})"); return; }
            foreach (KeyValuePair<string, GameObject> pair in Ops)
            {
                TerrainOp op = pair.Value.GetComponent<TerrainOp>();
                if (!db.m_terrainOps.Contains(op)) db.m_terrainOps.Add(op);
                db.m_terrainOpsByHash[pair.Key.GetStableHashCode()] = op;
            }
            ModLog.Verbose($"GroundOps.RegisterOwn: {Ops.Count} ops registered, ObjectDB now holds {db.m_terrainOps.Count}");
        }

        /// <summary>Levels a square of the given half side to <paramref name="height"/> around <paramref name="centre"/> and gives it the natural ground. Expected outcome: true when the op ran.</summary>
        internal static bool Level(Vector3 centre, float height, int half)
        {
            bool ran = Run(GroundRules.OpName("Level", half), new Vector3(centre.x, height, centre.z), half);
            ModLog.Decision("level ground", ran ? "levelled" : "not levelled", $"centre={centre:F1}, height={height:F2}, half side={half}");
            return ran;
        }

        /// <summary>Gives the old spot its natural height, ground and plants back. Expected outcome: true when the ground was restored.</summary>
        internal static bool Restore(Vector3 centre, int half)
        {
            int cells = ResetHeights(centre, half);
            bool painted = Run(GroundRules.OpName("Paint", half), centre, half);
            int plants = Regrow(centre, half);
            ModLog.Decision("restore ground", painted ? "restored" : "not painted", $"centre={centre:F1}, half side={half}, height cells reset={cells}, plants grown={plants}");
            return painted;
        }

        static bool Run(string name, Vector3 at, int half)
        {
            if (!Ops.TryGetValue(name, out GameObject op) || op == null || ObjectDB.instance == null || !ObjectDB.instance.TryGetTerrainOp(name, out TerrainOp found) || found == null)
            { ModLog.Warn($"GroundOps.Run({name}): op is not made or not registered"); return false; }
            var views = new List<ZNetView>();
            int tiles = Prepare(at, half * PaintReach * 1.2f, views);
            Object.Instantiate(op, at, Quaternion.identity);      // TerrainOp.Awake applies itself to the terrain and destroys the object
            Flush(views);
            ModLog.Verbose($"GroundOps.Run({name}): {tiles} terrain tile(s) prepared and sent at {at:F1}");
            return true;
        }

        static int Prepare(Vector3 centre, float radius, List<ZNetView> views)
        {
            Maps.Clear();
            Heightmap.FindHeightmap(centre, radius, Maps);
            int n = 0;
            foreach (Heightmap hm in Maps)
            {
                TerrainComp comp = hm != null ? hm.GetAndCreateTerrainCompiler() : null;
                if (comp == null) continue;
                try
                {
                    if (CompInitialized != null && CompInit != null && !(bool)CompInitialized.GetValue(comp)) CompInit.Invoke(comp, null);
                    ZNetView nv = CompView != null ? CompView.GetValue(comp) as ZNetView : null;
                    if (nv != null && nv.IsValid())
                    {
                        CompCheckLoad?.Invoke(comp, null);
                        if (!nv.IsOwner()) nv.ClaimOwnership();
                        views?.Add(nv);
                    }
                    n++;
                }
                catch (Exception e) { ModLog.Warn($"GroundOps.Prepare: could not prepare a terrain tile: {e.GetType().Name}: {e.Message}"); }
            }
            ModLog.Verbose($"GroundOps.Prepare(centre={centre:F1}, radius={radius:F1}): {n} tile(s)");
            return n;
        }

        static void Flush(List<ZNetView> views)
        {
            if (ZDOMan.instance == null) { ModLog.Verbose($"GroundOps.Flush: no ZDOMan (views={views.Count})"); return; }
            foreach (ZNetView nv in views)
            {
                ZDO z = nv != null && nv.IsValid() ? nv.GetZDO() : null;
                if (z != null) ZDOMan.instance.ForceSendZDO(z.m_uid);
            }
            ModLog.Verbose($"GroundOps.Flush: {views.Count} terrain tile ZDO(s) force-sent");
        }

        /// <summary>Clears every hoe / location change of the HEIGHT inside the square (the game then shows the world generator's own height again). Returns the number of ground points reset.</summary>
        static int ResetHeights(Vector3 centre, int half)
        {
            var views = new List<ZNetView>();
            Prepare(centre, half * PaintReach * 1.2f, views);
            int reset = 0;
            foreach (Heightmap hm in Maps)
            {
                TerrainComp comp = hm != null ? hm.GetAndCreateTerrainCompiler() : null;
                if (comp == null || CompModifiedHeight == null) continue;
                var modified = CompModifiedHeight.GetValue(comp) as bool[];
                var level = CompLevelDelta.GetValue(comp) as float[];
                var smooth = CompSmoothDelta.GetValue(comp) as float[];
                if (modified == null || level == null || smooth == null) continue;
                int pitch = hm.m_width + 1;
                int here = 0;
                for (int y = 0; y < pitch; y++)
                    for (int x = 0; x < pitch; x++)
                    {
                        float wx = hm.transform.position.x + (x - hm.m_width / 2) * hm.m_scale;
                        float wz = hm.transform.position.z + (y - hm.m_width / 2) * hm.m_scale;
                        if (Mathf.Abs(wx - centre.x) > half || Mathf.Abs(wz - centre.z) > half) continue;
                        int i = y * pitch + x;
                        if (!modified[i]) continue;
                        modified[i] = false;
                        level[i] = 0f;
                        smooth[i] = 0f;
                        here++;
                    }
                if (here == 0) continue;
                try { CompSave?.Invoke(comp, new object[] { false }); hm.Poke(); }
                catch (Exception e) { ModLog.Warn($"GroundOps.ResetHeights: could not save a terrain tile: {e.GetType().Name}: {e.Message}"); }
                reset += here;
            }
            if (ClutterSystem.instance != null) ClutterSystem.instance.ResetGrass(centre, half * PaintReach);
            Flush(views);
            ModLog.Verbose($"GroundOps.ResetHeights(centre={centre:F1}, half={half}): {reset} point(s) reset");
            return reset;
        }

        /// <summary>Puts plants (trees, bushes, rocks that have a network object) of the biome back on the restored ground, with the density the world generator uses. Returns how many were made.</summary>
        static int Regrow(Vector3 centre, int half)
        {
            ZoneSystem zs = ZoneSystem.instance;
            if (zs == null) { ModLog.Verbose($"GroundOps.Regrow: no ZoneSystem (centre={centre:F1})"); return 0; }
            float area = 4f * half * half;
            int made = 0;
            foreach (ZoneSystem.ZoneVegetation veg in zs.m_vegetation)
            {
                if (made >= MaxPlants) break;
                if (!veg.m_enable || veg.m_prefab == null || veg.m_prefab.GetComponent<ZNetView>() == null) continue;
                if ((veg.m_biome & Heightmap.FindBiome(centre)) == 0) continue;
                float wanted = (veg.m_min + veg.m_max) * 0.5f * area / (64f * 64f);
                int count = (int)wanted + (Dice.NextDouble() < wanted - (int)wanted ? 1 : 0);
                for (int i = 0; i < count && made < MaxPlants; i++)
                {
                    float x = centre.x + (float)(Dice.NextDouble() * 2d - 1d) * half;
                    float z = centre.z + (float)(Dice.NextDouble() * 2d - 1d) * half;
                    float y = zs.GetGroundHeight(new Vector3(x, 0f, z));
                    if (y < veg.m_minAltitude || y > veg.m_maxAltitude) continue;
                    var at = new Vector3(x, y + veg.m_groundOffset, z);
                    if (Physics.CheckSphere(at + Vector3.up, 0.8f, LayerMask.GetMask("piece", "static_solid"))) continue;
                    float scale = Mathf.Lerp(veg.m_scaleMin, veg.m_scaleMax, (float)Dice.NextDouble());
                    GameObject go = Object.Instantiate(veg.m_prefab, at, Quaternion.Euler(0f, (float)Dice.NextDouble() * 360f, 0f));
                    go.transform.localScale = veg.m_prefab.transform.localScale * scale;
                    made++;
                }
            }
            ModLog.Verbose($"GroundOps.Regrow(centre={centre:F1}, half={half}): {made} plant(s) made, vegetation entries={zs.m_vegetation.Count}");
            return made;
        }
    }
}
