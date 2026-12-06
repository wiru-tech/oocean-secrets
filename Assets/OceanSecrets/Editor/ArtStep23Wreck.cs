#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace OceanSecrets.EditorTools
{
    /// <summary>
    /// Step 23: the aged shipwreck dressing from Blender (Shipwreck_Wooden.fbx): leaning mast, yards, rigging, broken ribs, kelp.
    /// Placed with the same parent and transform as the existing Shipwreck_Exterior, so it sits on the old hull. Visual only. Safe to run again.
    /// </summary>
    public static class ArtStep23Wreck
    {
        const string FbxPath = "Assets/OceanSecrets/Models/Shipwreck/Shipwreck_Wooden.fbx";
        const string Root = "Shipwreck_Wooden";
        const string Folder = "Assets/OceanSecrets/Materials/Station";

        [MenuItem("OceanSecrets/Art/Step 23 - Shipwreck dressing")]
        public static void Apply() { Debug.Log(Run()); }

        static Material Make(string name, Color colour, float smooth, Color emission)
        {
            string path = Folder + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", colour); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            if (emission.maxColorComponent > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission); }
            EditorUtility.SetDirty(m);
            return m;
        }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep23] stop Play mode first";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath) == null) AssetDatabase.ImportAsset(FbxPath);
            var importer = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            if (importer == null) return "[ArtStep23] FBX not found: " + FbxPath;
            importer.globalScale = 1f; importer.useFileScale = true;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.addCollider = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.External;
            importer.importCameras = false; importer.importLights = false;
            var map = new Dictionary<string, Material>
            {
                { "MAT_WreckWood", AssetDatabase.LoadAssetAtPath<Material>("Assets/OceanSecrets/Materials/Weathered_Wood.mat") ?? Make("MAT_WreckWood", new Color(0.30f, 0.22f, 0.15f), 0.12f, Color.black) },
                { "MAT_WreckRope", Make("MAT_WreckRope", new Color(0.48f, 0.42f, 0.30f), 0.05f, Color.black) },
                { "MAT_WreckKelp", Make("MAT_WreckKelp", new Color(0.18f, 0.5f, 0.2f), 0.2f, new Color(0.05f, 0.25f, 0.08f)) },
            };
            foreach (var kv in map) importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            importer.SaveAndReimport();
            AssetDatabase.SaveAssets();

            var scene = SceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene) scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            foreach (var old in all.Where(t => t.name == Root || t.name == "Shipwreck_Aged").Select(t => t.gameObject).ToList()) Object.DestroyImmediate(old);

            var hull = all.FirstOrDefault(t => t.name == "Ship_Hull_Shell");
            if (hull == null) return "[ArtStep23] Ship_Hull_Shell not found in scene";
            var outer = PrefabUtility.GetOutermostPrefabInstanceRoot(hull.gameObject);
            Transform reference = outer != null ? outer.transform : hull.parent;

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath), scene);
            inst.name = Root;
            inst.transform.SetParent(reference.parent, false);
            inst.transform.localPosition = reference.localPosition;
            inst.transform.localRotation = reference.localRotation;
            inst.transform.localScale = reference.localScale;
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true)) r.shadowCastingMode = ShadowCastingMode.Off;
            // the old steel ship stays as invisible collision; the wooden hull replaces what the player sees
            int hidden = 0;
            foreach (var r in reference.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.name.StartsWith("Ship_"))) { r.enabled = false; hidden++; }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "[ArtStep23] shipwreck dressing placed under " + reference.parent.name + " (reference " + reference.name + ") hidden " + hidden + " parts " + inst.GetComponentsInChildren<MeshRenderer>(true).Length;
        }
    }
}
#endif
