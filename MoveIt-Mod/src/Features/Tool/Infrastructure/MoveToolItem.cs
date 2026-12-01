using System.Collections.Generic;
using KydlCore.Common;
using KydlCore.Features.Items.Contracts;
using MoveIt.Bootstrap;
using UnityEngine;
using MoveIt.Core;

namespace MoveIt.Features.Tool.Infrastructure
{
    /// <summary>
    /// The Move Tool item (D-012 / D-013 / D-015 / D-025 / D-027): a clone of the vanilla Hammer (it brings the held-tool animation and the build-mode raycast
    /// the tool input patch replaces), with an empty build table so it builds nothing, quality levels 1-3, listed in KY-Items. Recipe: 5 Bronze, 3 Tin,
    /// 5 Fine Wood, 5 Leather scraps at the Forge level 1; each upgrade level costs 2 of each base material.
    /// </summary>
    internal static class MoveToolItem
    {
        internal const string PrefabName = "MoveItTool", VanillaBase = "Hammer", DisplayName = "Move Tool";
        internal const int MaxQuality = 3, UpgradeAmountPerLevel = 2;
        internal static string Id => "moveit:" + PrefabName.ToLowerInvariant();

        private static readonly KeyValuePair<string, int>[] Cost =
        {
            new KeyValuePair<string, int>("Bronze", 5), new KeyValuePair<string, int>("Tin", 3),
            new KeyValuePair<string, int>("FineWood", 5), new KeyValuePair<string, int>("LeatherScraps", 5)
        };

        /// <summary>Registers the item for when the vanilla prefabs exist (it runs again on every later ObjectDB copy; an existing item is skipped). Expected outcome: true.</summary>
        internal static bool Start()
        {
            KyPrefabs.WhenVanillaAvailable(Add);
            ModLog.Verbose("MoveToolItem: registered " + Id + ", waiting for the vanilla prefabs");
            return true;
        }

        /// <summary>Is the tool item in the game now (test hook).</summary>
        internal static bool Exists() => KyPrefabs.Get(PrefabName) != null;

        /// <summary>True when the item is the Move Tool (by its prefab name).</summary>
        internal static bool IsTool(ItemDrop.ItemData item) =>
            item != null && item.m_dropPrefab != null && item.m_dropPrefab.name == PrefabName;

        private static void Add()
        {
            if (KyPrefabs.Get(PrefabName) != null) { if (RuleLog.IsOn()) ModLog.Every("MoveToolItem.Add:44", 2d, "MoveToolItem.Add: nothing to add, " + PrefabName + " exists already (line 44)"); return; }
            GameObject prefab = KyPrefabs.Clone(PrefabName, VanillaBase);
            ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            if (drop == null) { ModLog.Error("MoveToolItem: could not clone '" + VanillaBase + "' (prefab " + (prefab != null) + ") - the Move Tool is NOT added"); return; }

            ItemDrop.ItemData.SharedData shared = drop.m_itemData.m_shared;
            shared.m_name = DisplayName;
            shared.m_description = "Pick up a building piece and put it somewhere else.";
            shared.m_maxQuality = MaxQuality;
            shared.m_useDurability = false;
            shared.m_buildPieces = EmptyTable();
            KyPrefabs.Add(prefab);

            KyResult r = KyItems.Contribute(new KyContribution
            {
                Id = Id,
                ModGuid = Plugin.ModGuid,
                DisplayName = DisplayName,
                Prefab = prefab,
                Kind = KyKind.Item,
                Recipe = Recipe(),
                RegisterInGame = true,
                Tags = new[] { "MoveIt", "tool" }
            });
            if (!r.Accepted) ModLog.Warn("MoveToolItem: KY-Items refused " + Id + ": " + r.Reason);
            else ModLog.Verbose("MoveToolItem: added " + Id + " (clone of " + VanillaBase + ", max quality " + MaxQuality + ")");
        }

        private static KyRecipe Recipe()
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolItem.Recipe", 2d, $"MoveToolItem.Recipe(lines={Cost.Length}, perLevel={UpgradeAmountPerLevel})");
            var resources = new KyResource[Cost.Length];
            for (int i = 0; i < resources.Length; i++)
                resources[i] = new KyResource(Cost[i].Key, Cost[i].Value) { AmountPerLevel = UpgradeAmountPerLevel, Recover = true };
            { var returnedAt78 = new KyRecipe { CraftingStation = "forge", MinStationLevel = 1, Amount = 1, Resources = resources }; if (RuleLog.IsOn()) ModLog.Every("MoveToolItem.Recipe:78", 2d, $"MoveToolItem.Recipe: returns {returnedAt78} (line 78)"); return returnedAt78; }
        }

        private static PieceTable EmptyTable()
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolItem.EmptyTable", 2d, $"MoveToolItem.EmptyTable(for={Id})");
            var holder = new GameObject("MoveItEmptyPieceTable");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            PieceTable table = holder.AddComponent<PieceTable>();
            table.m_pieces = new List<GameObject>();
            { var returnedAt89 = table; if (RuleLog.IsOn()) ModLog.Every("MoveToolItem.EmptyTable:89", 2d, $"MoveToolItem.EmptyTable: returns {returnedAt89} (line 89)"); return returnedAt89; }
        }
    }
}
