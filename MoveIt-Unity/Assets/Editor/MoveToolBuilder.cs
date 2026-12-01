// Editor-only. Builds the Move Tool model prefab from the Blender export (MoveIt-Blender/exports/MoveItTool.fbx, copied to Assets/MoveIt_Tool):
// flat-colour materials by name (mt_*), prefab "MoveItToolModel" in the AssetBundle "moveit". The mod swaps the game shader in at load.
//   Menu: Valheim/Build Move Tool prefab        Batch: -executeMethod MoveIt.EditorTools.MoveToolBuilder.Build
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MoveIt.EditorTools
{
    public static class MoveToolBuilder
    {
        private const string Folder = "Assets/MoveIt_Tool";
        private const string FbxPath = Folder + "/MoveItTool.fbx";
        private const string PrefabPath = Folder + "/MoveItToolModel.prefab";

        [MenuItem("Valheim/Build Move Tool prefab")]
        public static void Build()
        {
            AssetDatabase.Refresh();
            var importer = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            if (importer == null) { Debug.LogError("[MoveToolBuilder] no FBX at " + FbxPath); return; }
            importer.isReadable = true;
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.SaveAndReimport();

            Material bronze = Mat("mt_bronze", new Color(0.62f, 0.40f, 0.18f), 0.75f, 0.45f, null);
            Material tin = Mat("mt_tin", new Color(0.66f, 0.68f, 0.70f), 0.8f, 0.4f, null);
            Material wood = Mat("mt_finewood", new Color(0.55f, 0.36f, 0.20f), 0f, 0.7f, null);
            Material leather = Mat("mt_leather", new Color(0.30f, 0.17f, 0.09f), 0f, 0.8f, null);
            Material glow = Mat("mt_core_glow", new Color(0.35f, 0.75f, 1f), 0f, 0.3f, new Color(0.35f, 0.75f, 1f) * 2.5f);

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(model);
            int renderers = 0;
            foreach (Renderer r in instance.GetComponentsInChildren<Renderer>(true))
            {
                string n = r.name;
                Material m = leather;
                if (n.StartsWith("head_core")) m = glow;
                else if (n.Contains("bronze") || n.StartsWith("plate_")) m = bronze;
                else if (n.Contains("tin") || n.StartsWith("rivet") || n.StartsWith("prong") || n.StartsWith("vent")) m = tin;
                else if (n.Contains("finewood")) m = wood;
                r.sharedMaterial = m;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderers++;
            }
            instance.name = "MoveItToolModel";
            var prefab = PrefabUtility.SaveAsPrefabAsset(instance, PrefabPath);
            Object.DestroyImmediate(instance);

            AssetImporter.GetAtPath(PrefabPath).assetBundleName = "moveit";
            AssetDatabase.SaveAssets();
            Debug.Log("[MoveToolBuilder] prefab " + PrefabPath + " built, renderers=" + renderers + ", bundle 'moveit' assigned (" + (prefab != null) + ")");
        }

        private static Material Mat(string name, Color color, float metallic, float smooth, Color? emission)
        {
            string path = Folder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Standard")); AssetDatabase.CreateAsset(m, path); }
            m.color = color;
            m.SetFloat("_Metallic", metallic);
            m.SetFloat("_Glossiness", smooth);
            if (emission.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value); }
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
