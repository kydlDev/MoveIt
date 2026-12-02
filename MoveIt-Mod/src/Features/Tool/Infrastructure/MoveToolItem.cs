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
            item != null && ((item.m_dropPrefab != null && item.m_dropPrefab.name.StartsWith(PrefabName)) || (item.m_shared != null && item.m_shared.m_name == DisplayName));

        /// <summary>The tool item the player holds in the right hand (a Hammer-type tool is not always the "current weapon"), or null.</summary>
        internal static ItemDrop.ItemData HeldBy(Player player)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolItem.HeldBy", 2d, $"MoveToolItem.HeldBy(player={player})");
            if (player == null) { if (RuleLog.IsOn()) ModLog.Every("MoveToolItem.HeldBy:46", 2d, $"MoveToolItem.HeldBy: returns null (line 46) - inputs (player={player})"); return null; }
            Inventory inventory = player.GetInventory();
            if (inventory != null)
                foreach (ItemDrop.ItemData equipped in inventory.GetEquippedItems())
                    if (IsTool(equipped)) { var returnedEquipped = equipped; if (RuleLog.IsOn()) ModLog.Every("MoveToolItem.HeldBy:equipped", 2d, $"MoveToolItem.HeldBy: returns equipped {returnedEquipped}"); return returnedEquipped; }
            ItemDrop.ItemData weapon = player.GetCurrentWeapon();
            { var returnedAt50 = IsTool(weapon) ? weapon : null; if (RuleLog.IsOn()) ModLog.Every("MoveToolItem.HeldBy:50", 2d, $"MoveToolItem.HeldBy: returns {returnedAt50} (line 50)"); return returnedAt50; }
        }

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
            ApplyModel(prefab);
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

        internal const string ModelAsset = "MoveItToolModel";

        /// <summary>
        /// Replaces the cloned Hammer's look with the Blender model from the "moveit" bundle (it sits in a child of the "attach" node: the game resets the
        /// node's own rotation on equip). The bundle materials are Standard; they take the shader of the Hammer's own material (kept from the game).
        /// Expected outcome: true when the model was put in, false when the bundle or the model is missing (the Hammer look stays).
        /// </summary>
        private static bool ApplyModel(GameObject prefab)
        {
            AssetBundle bundle = Plugin.Bundle;
            GameObject model = bundle != null ? bundle.LoadAsset<GameObject>(ModelAsset) : null;
            if (model == null) { ModLog.Warn("MoveToolItem.ApplyModel: no model '" + ModelAsset + "' in the bundle (bundle " + (bundle != null) + ") - the Hammer look stays"); return false; }
            Transform attach = prefab.transform.Find("attach");
            if (attach == null)
            {
                ModLog.Warn("MoveToolItem.ApplyModel: the cloned Hammer '" + prefab.name + "' has no 'attach' child (children " + prefab.transform.childCount + ") - the Hammer look stays");
                return false;
            }

            Shader gameShader = null;
            foreach (Renderer old in prefab.GetComponentsInChildren<Renderer>(true))
            {
                // the Hammer's first renderer was a particle renderer (shader "Legacy Shaders/Particles/Alpha Blended", log 2026-12-02 03:38): the model came out transparent; only a mesh renderer's shader is taken
                bool meshRenderer = old is MeshRenderer || old is SkinnedMeshRenderer;
                if (gameShader == null && meshRenderer && old.sharedMaterial != null && !old.sharedMaterial.shader.name.StartsWith("Legacy Shaders/Particles")) gameShader = old.sharedMaterial.shader;
                old.enabled = false;
            }
            GameObject visual = Object.Instantiate(model, attach);
            visual.name = "MoveItToolVisual";
            visual.transform.localPosition = Vector3.zero;
            // The model: front beam (muzzle) = its +Z, top = its +Y, grip underneath. The hand's "attach" node (measured in game, MoveIt.toolAim, 2026-12-02):
            // with the pistol-hold arm pose of MoveToolHand (upper arm down, forearm forward, knuckle line vertical) the node's axes are tilted; Euler(50.3, 71.6, 59.8) is the measured
            // correction for that pose (MoveIt.toolAim "wantedLocal"). The earlier Euler(-90,0,0) put the beam on +Y,
            // i.e. sideways to the player's right (user: "its front beam should be directed forward"). This rotation puts the beam on +Z (where the player looks)
            // and the top upwards; it is the measured correction that cancels the hand pose's tilt (checked by the lab test tool-aim).
            visual.transform.localRotation = Quaternion.Euler(50.3f, 71.6f, 59.8f);
            visual.transform.localScale = Vector3.one;
            int fixedMats = 0;
            foreach (Renderer r in visual.GetComponentsInChildren<Renderer>(true))
            {
                r.enabled = true;
                if (r.sharedMaterial == null) continue;
                var copy = new Material(r.sharedMaterial);
                Color color = copy.HasProperty("_Color") ? copy.color : Color.white;
                Color emission = copy.IsKeywordEnabled("_EMISSION") && copy.HasProperty("_EmissionColor") ? copy.GetColor("_EmissionColor") : Color.black;
                if (gameShader != null) copy.shader = gameShader;
                if (copy.HasProperty("_Color")) copy.color = color;
                if (copy.HasProperty("_EmissionColor")) copy.SetColor("_EmissionColor", emission);
                r.sharedMaterial = copy;
                fixedMats++;
            }
            ModLog.Verbose("MoveToolItem.ApplyModel: model put in (" + visual.GetComponentsInChildren<Renderer>(true).Length + " renderers, " + fixedMats + " materials, shader " + (gameShader != null ? gameShader.name : "none") + ")");
            return true;
        }

        private static KyRecipe Recipe()
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolItem.Recipe", 2d, $"MoveToolItem.Recipe(lines={Cost.Length}, perLevel={UpgradeAmountPerLevel})");
            var resources = new KyResource[Cost.Length];
            for (int i = 0; i < resources.Length; i++)
                resources[i] = new KyResource(Cost[i].Key, Cost[i].Value) { AmountPerLevel = UpgradeAmountPerLevel, Recover = true };
            { var returnedAt89 = new KyRecipe { CraftingStation = "forge", MinStationLevel = 1, Amount = 1, Resources = resources }; if (RuleLog.IsOn()) ModLog.Every("MoveToolItem.Recipe:89", 2d, $"MoveToolItem.Recipe: returns {returnedAt89} (line 89)"); return returnedAt89; }
        }

        private static PieceTable EmptyTable()
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolItem.EmptyTable", 2d, $"MoveToolItem.EmptyTable(for={Id})");
            var holder = new GameObject("MoveItEmptyPieceTable");
            holder.SetActive(false);
            Object.DontDestroyOnLoad(holder);
            PieceTable table = holder.AddComponent<PieceTable>();
            table.m_pieces = new List<GameObject>();
            { var returnedAt100 = table; if (RuleLog.IsOn()) ModLog.Every("MoveToolItem.EmptyTable:100", 2d, $"MoveToolItem.EmptyTable: returns {returnedAt100} (line 100)"); return returnedAt100; }
        }
    }
}
