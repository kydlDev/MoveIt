using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using KydlCore.Common;
using MoveIt.Bootstrap;

namespace MoveIt.Testing.TestHooks
{
    /// <summary>
    /// T-006i NEXT 2 (user 2026-12-03: placement limits come from the game's own ZoneLocation data): writes the data the world generator
    /// uses to place each location (every simple public field of <c>ZoneSystem.ZoneLocation</c>, read by reflection so a game update that
    /// adds a field shows up without a code change) and the building-support numbers of every WearNTear material, so the placement rules
    /// can be written from real values. Read-only: nothing in the world changes.
    /// </summary>
    internal static class PlacementDumpHooks
    {
        static readonly CultureInfo C = CultureInfo.InvariantCulture;
        const string DefaultFile = "placement-rules.tsv";
        const BindingFlags InstanceFields = BindingFlags.Public | BindingFlags.Instance;

        /// Dumps the placement data to <paramref name="path"/> (empty = BepInEx\cache\MoveIt\placement-rules.tsv). <paramref name="filter"/>
        /// keeps only locations whose prefab name starts with it (empty = all). Returns "dumped N locations, M materials to <file>".
        [TestHook("MoveIt.dumpPlacementRules")]
        static string DumpPlacementRules(string path = "", string filter = "")
        {
            string file = string.IsNullOrEmpty(path) ? ModCache.File(Plugin.ModName, DefaultFile) : path;
            ModLog.Verbose($"PlacementDumpHooks.DumpPlacementRules: start - file={file}, filter={(filter.Length == 0 ? "<none>" : filter)}");
            ZoneSystem zs = ZoneSystem.instance;
            if (zs == null)
            {
                ModLog.Verbose("PlacementDumpHooks.DumpPlacementRules: no ZoneSystem (not in a world) - nothing written");
                return "no ZoneSystem";
            }
            var sb = new StringBuilder();
            int locations = AppendLocations(sb, zs.m_locations, filter);
            int materials = AppendMaterials(sb);
            string result = Write(file, sb.ToString());
            string r = result.Length == 0 ? $"dumped {locations} locations, {materials} materials to {file}" : result;
            ModLog.Info($"PlacementDumpHooks.DumpPlacementRules: {r}");
            return r;
        }

        /// One line per ZoneLocation: "location<TAB>prefab<TAB>field=value<TAB>...". Returns the number of lines written.
        static int AppendLocations(StringBuilder sb, List<ZoneSystem.ZoneLocation> list, string filter)
        {
            if (list == null)
            {
                ModLog.Verbose("PlacementDumpHooks.AppendLocations: ZoneSystem.m_locations is null - 0 locations");
                return 0;
            }
            FieldInfo[] fields = typeof(ZoneSystem.ZoneLocation).GetFields(InstanceFields);
            ModLog.Verbose($"PlacementDumpHooks.AppendLocations: {list.Count} locations in the game, {fields.Length} public fields per location");
            int n = 0;
            foreach (ZoneSystem.ZoneLocation loc in list)
            {
                string prefab = loc?.m_prefabName ?? "<none>";
                if (filter.Length > 0 && !prefab.StartsWith(filter, StringComparison.OrdinalIgnoreCase)) continue;
                sb.Append("location\t").Append(prefab);
                foreach (FieldInfo f in fields)
                {
                    string value = SimpleValue(f, loc);
                    if (value != null) sb.Append('\t').Append(f.Name).Append('=').Append(value);
                }
                sb.Append('\n');
                n++;
            }
            ModLog.Verbose($"PlacementDumpHooks.AppendLocations: {n} lines (filter matched {n} of {list.Count})");
            return n;
        }

        /// The field's value as invariant text when it is a bool, number, string or enum; null for anything else (prefab references, lists).
        static string SimpleValue(FieldInfo f, object owner)
        {
            if (owner == null) return null;
            Type t = f.FieldType;
            bool simple = t.IsPrimitive || t.IsEnum || t == typeof(string);
            if (!simple) return null;
            object v = f.GetValue(owner);
            return v is IFormattable fv ? fv.ToString(null, C) : (v?.ToString() ?? "<none>");
        }

        /// One line per WearNTear material: "material<TAB>name<TAB>maxSupport=..<TAB>minSupport=..<TAB>horizontalLoss=..<TAB>verticalLoss=..<TAB>example=prefab".
        /// The numbers come from the game's own private GetMaterialProperties on a prefab of that material. Returns the number of materials written.
        static int AppendMaterials(StringBuilder sb)
        {
            MethodInfo props = typeof(WearNTear).GetMethod("GetMaterialProperties", BindingFlags.NonPublic | BindingFlags.Instance);
            if (props == null || ZNetScene.instance == null)
            {
                ModLog.Verbose($"PlacementDumpHooks.AppendMaterials: GetMaterialProperties found={props != null}, ZNetScene={ZNetScene.instance != null} - no material lines");
                return 0;
            }
            var seen = new HashSet<WearNTear.MaterialType>();
            foreach (UnityEngine.GameObject prefab in ZNetScene.instance.m_prefabs)
            {
                WearNTear wnt = prefab != null ? prefab.GetComponent<WearNTear>() : null;
                if (wnt == null || !seen.Add(wnt.m_materialType)) continue;
                sb.Append(MaterialLine(props, wnt, prefab.name)).Append('\n');
            }
            ModLog.Verbose($"PlacementDumpHooks.AppendMaterials: {seen.Count} materials of {Enum.GetValues(typeof(WearNTear.MaterialType)).Length} found in {ZNetScene.instance.m_prefabs.Count} prefabs");
            return seen.Count;
        }

        static string MaterialLine(MethodInfo props, WearNTear wnt, string prefabName)
        {
            object[] args = { 0f, 0f, 0f, 0f };
            try
            {
                props.Invoke(wnt, args);
            }
            catch (TargetInvocationException ex)
            {
                ModLog.Warn($"PlacementDumpHooks.MaterialLine: {ex.GetType().FullName} ({ex.InnerException?.GetType().FullName}: {ex.InnerException?.Message}) reading the support numbers of {wnt.m_materialType} on {prefabName} - written as unknown");
                return $"material\t{wnt.m_materialType}\tsupport=<unknown>\texample={prefabName}";
            }
            return string.Format(C, "material\t{0}\tmaxSupport={1}\tminSupport={2}\thorizontalLoss={3}\tverticalLoss={4}\texample={5}",
                wnt.m_materialType, args[0], args[1], args[2], args[3], prefabName);
        }

        /// Writes the text; returns "" on success or the reason it failed.
        static string Write(string file, string text)
        {
            try
            {
                System.IO.File.WriteAllText(file, text);
            }
            catch (System.IO.IOException ex)
            {
                string reason = $"write failed: {ex.GetType().FullName}: {ex.Message}";
                ModLog.Warn($"PlacementDumpHooks.Write: {reason} (file={file}) - nothing dumped");
                return reason;
            }
            catch (UnauthorizedAccessException ex)
            {
                string reason = $"write refused: {ex.GetType().FullName}: {ex.Message}";
                ModLog.Warn($"PlacementDumpHooks.Write: {reason} (file={file}) - nothing dumped");
                return reason;
            }
            bool written = System.IO.File.Exists(file);
            ModLog.Verbose($"PlacementDumpHooks.Write: {text.Length} chars to {file}, exists={written}");
            return written ? "" : "write failed: file missing after the write";
        }
    }
}
