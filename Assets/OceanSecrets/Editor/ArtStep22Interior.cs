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
    /// Step 22: the Neptune interior from Blender (pipes, neon, ribs, aquarium windows, tanks, ring lights).
    /// Visual only - the old rooms, doors and colliders stay, so every mission and interaction works as before. Safe to run again.
    /// </summary>
    public static class ArtStep22Interior
    {
        const string FbxPath = "Assets/OceanSecrets/Models/ResearchStation/ResearchStation_NeptuneInterior.fbx";
        const string Root = "Station_NeptuneInterior";

        [MenuItem("OceanSecrets/Art/Step 22 - Neptune interior")]
        public static void Apply() { Debug.Log(Run()); }

        static Material Load(string p) => AssetDatabase.LoadAssetAtPath<Material>(p);

        static Material Emissive(string name, Color glow, float strength)
        {
            string path = "Assets/OceanSecrets/Materials/Station/" + name + ".mat";
            var m = Load(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", glow * 0.25f);
            m.SetFloat("_Smoothness", 0.4f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", glow * strength);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep22] stop Play mode first";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath) == null) AssetDatabase.ImportAsset(FbxPath);
            var importer = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            if (importer == null) return "[ArtStep22] FBX not found: " + FbxPath;
            importer.globalScale = 1f; importer.useFileScale = true;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.addCollider = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.importCameras = false; importer.importLights = false;
            var map = new Dictionary<string, Material>
            {
                { "MAT_IntHull", ArtStep25Look.Frame() },
                { "MAT_IntPipe", Load("Assets/OceanSecrets/Materials/Painted_Metal_Grey.mat") },
                { "MAT_Neon", ArtStep25Look.Neon() },
                { "MAT_Screen", Load("Assets/OceanSecrets/Materials/Screen_Glow_Blue.mat") },
                { "MAT_Aquarium", Emissive("MAT_Aquarium", new Color(0.55f, 1f, 0.3f), 1.4f) },
                { "MAT_AquariumBlue", Emissive("MAT_AquariumBlue", new Color(0.1f, 0.55f, 1f), 1.6f) },
                { "MAT_Coral", Emissive("MAT_Coral", new Color(0.4f, 1f, 0.5f), 2.2f) },
                { "MAT_IntGlass", Load("Assets/OceanSecrets/Materials/Reinforced_Glass.mat") },
                { "MAT_Hazard", Load("Assets/OceanSecrets/Materials/Hazard_Yellow_Black.mat") },
            };
            foreach (var kv in map)
            {
                if (kv.Value == null) return "[ArtStep22] material missing: " + kv.Key;
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            }
            importer.SaveAndReimport();
            AssetDatabase.SaveAssets();

            var scene = SceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene) scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            foreach (var old in all.Where(t => t.name == Root).Select(t => t.gameObject).ToList()) Object.DestroyImmediate(old);
            all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();

            var reference = all.FirstOrDefault(t => t.name == "Station_Neptune");     // placed by step 21 with the old exterior's transform
            if (reference == null) return "[ArtStep22] run Step 21 first (Station_Neptune not found)";

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath), scene);
            inst.name = Root;
            inst.transform.SetParent(reference.parent, false);
            inst.transform.localPosition = reference.localPosition; inst.transform.localRotation = reference.localRotation; inst.transform.localScale = reference.localScale;

            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            }

            // light under the big lab ring (Blender (-12.75, -0.25) height 3.7 == Unity x, z, y)
            var lightsRoot = new GameObject("Lights").transform; lightsRoot.SetParent(inst.transform, false);
            var ring = new GameObject("LabRingGlow"); ring.transform.SetParent(lightsRoot, false);
            ring.transform.position = inst.transform.TransformPoint(new Vector3(-12.75f, 3.3f, -0.25f));
            var l = ring.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(0.55f, 0.9f, 1f); l.intensity = 2.2f; l.range = 9f; l.shadows = LightShadows.None;

            // cool the existing interior lights a little towards cyan so the new neon and old lamps agree
            int tinted = 0;
            foreach (var light in all.Where(t => t.name.StartsWith("Light_") && t.parent != null && t.parent.name == "Interior_Lights").Select(t => t.GetComponent<Light>()).Where(x => x != null))
            {
                light.color = Color.Lerp(light.color, new Color(0.7f, 0.95f, 1f), 0.45f); tinted++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return "[ArtStep22] interior placed, meshes " + inst.GetComponentsInChildren<MeshRenderer>(true).Length + ", lights tinted " + tinted;
        }
    }
}
#endif
