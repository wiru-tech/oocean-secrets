#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanSecrets.EditorTools
{
    /// <summary>Step 31: hanging observation pod on a roof gantry (ResearchStation_NeptunePod.fbx), placed with the same transform as Station_Neptune. Visual only. Safe to run again.</summary>
    public static class ArtStep31Pod
    {
        const string FbxPath = "Assets/OceanSecrets/Models/ResearchStation/ResearchStation_NeptunePod.fbx";
        const string Root = "Station_NeptunePod";

        [MenuItem("OceanSecrets/Art/Step 31 - Hanging pod")]
        public static void Apply() { Debug.Log(Run()); }

        static Material Load(string p) { return AssetDatabase.LoadAssetAtPath<Material>(p); }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep31] stop Play mode first";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath) == null) AssetDatabase.ImportAsset(FbxPath);
            var importer = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            if (importer == null) return "[ArtStep31] FBX missing";
            importer.globalScale = 1f; importer.useFileScale = true; importer.addCollider = false; importer.importNormals = ModelImporterNormals.Import;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription; importer.materialLocation = ModelImporterMaterialLocation.External;
            importer.importCameras = false; importer.importLights = false; importer.SaveAndReimport();

            var map = new Dictionary<string, Material>
            {
                { "MAT_HullMetal", Load("Assets/OceanSecrets/Materials/PBR/Hull_Grey.mat") },
                { "MAT_WindowGlass", Load("Assets/OceanSecrets/Materials/Station/MAT_GlassDome.mat") },
                { "MAT_Pipes", Load("Assets/OceanSecrets/Materials/PBR/Hull_Grey.mat") },
                { "MAT_Lights", Load("Assets/OceanSecrets/Materials/Emissive_Cyan_Light.mat") },
                { "MAT_WarningStripe", Load("Assets/OceanSecrets/Materials/Hazard_Yellow_Black.mat") },
                { "MAT_PodGlow", Load("Assets/OceanSecrets/Materials/Screen_Glow_Cyan.mat") },
            };
            foreach (var kv in map) if (kv.Value == null) return "[ArtStep31] material missing: " + kv.Key;

            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene) scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            foreach (var old in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => t != null && t.name == Root).Select(t => t.gameObject).ToList()) Object.DestroyImmediate(old);
            var reference = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t != null && t.name == "Station_Neptune");
            if (reference == null) return "[ArtStep31] Station_Neptune not found (run Step 21)";

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath), scene);
            inst.name = Root;
            inst.transform.SetParent(reference.parent, false);
            inst.transform.localPosition = reference.localPosition; inst.transform.localRotation = reference.localRotation; inst.transform.localScale = reference.localScale;
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.sharedMaterials = r.sharedMaterials.Select(m => m != null && map.TryGetValue(m.name, out var real) ? real : m).ToArray();
            }
            var lightsRoot = new GameObject("Lights").transform; lightsRoot.SetParent(inst.transform, false);
            var glow = new GameObject("PodGlow"); glow.transform.SetParent(lightsRoot, false);
            glow.transform.position = inst.transform.TransformPoint(new Vector3(-6f, 3.6f, 26.5f)) ;
            var l = glow.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(0.5f, 0.95f, 1f); l.intensity = 5f; l.range = 14f; l.shadows = LightShadows.None;
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return "[ArtStep31] pod placed under " + reference.parent.name + ", parts " + inst.GetComponentsInChildren<MeshRenderer>(true).Length;
        }
    }
}
#endif
