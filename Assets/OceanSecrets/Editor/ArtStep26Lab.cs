#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanSecrets.EditorTools
{
    /// <summary>
    /// Step 26: realistic laboratory furniture from Blender (ResearchStation_NeptuneLab.fbx): cabinets with glass doors and bottles, benches with
    /// microscope / workstation, an island with drawers, wall displays and specimen tanks. The old blocky objects keep their colliders and scripts;
    /// only their renderers are switched off. Safe to run again.
    /// </summary>
    public static class ArtStep26Lab
    {
        const string FbxPath = "Assets/OceanSecrets/Models/ResearchStation/ResearchStation_NeptuneLab.fbx";
        const string Root = "Station_NeptuneLab";
        static readonly string[] Old = { "Cabinet_Lab_01", "Cabinet_Lab_02", "Cabinet_Lab_03", "Cabinet_Lab_04", "Display_Lab_01", "Display_Lab_02",
                                         "Table_Lab_01", "Table_Lab_02", "Table_Lab_Island", "Specimen_Tank_01", "Specimen_Tank_02" };

        [MenuItem("OceanSecrets/Art/Step 26 - Laboratory furniture")]
        public static void Apply() { Debug.Log(Run()); }

        static Material Load(string p) => AssetDatabase.LoadAssetAtPath<Material>(p);

        static Material Lit(string name, Color c, float metallic, float smooth, Color emission)
        {
            string path = "Assets/OceanSecrets/Materials/Station/" + name + ".mat";
            var m = Load(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smooth);
            if (emission.maxColorComponent > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission); }
            EditorUtility.SetDirty(m);
            return m;
        }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep26] stop Play mode first";
            if (AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath) == null) AssetDatabase.ImportAsset(FbxPath);
            var importer = (ModelImporter)AssetImporter.GetAtPath(FbxPath);
            if (importer == null) return "[ArtStep26] FBX not found";
            importer.globalScale = 1f; importer.useFileScale = true; importer.addCollider = false;
            importer.meshCompression = ModelImporterMeshCompression.Medium;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.CalculateMikk;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.materialLocation = ModelImporterMaterialLocation.External;
            importer.importCameras = false; importer.importLights = false;
            importer.SaveAndReimport();

            var map = new Dictionary<string, Material>
            {
                { "MAT_LabWhite", Load("Assets/OceanSecrets/Materials/Painted_Metal_White.mat") },
                { "MAT_LabSteel", Load("Assets/OceanSecrets/Materials/Painted_Metal_Grey.mat") },
                { "MAT_LabEpoxy", Lit("Lab_Epoxy", new Color(0.03f, 0.035f, 0.04f), 0.1f, 0.85f, Color.black) },
                { "MAT_LabGlass", Load("Assets/OceanSecrets/Materials/Reinforced_Glass.mat") },
                { "MAT_LabLiquid", Load("Assets/OceanSecrets/Materials/Specimen_Liquid.mat") },
                { "MAT_LabScreen", Load("Assets/OceanSecrets/Materials/Screen_Glow_Cyan.mat") },
                { "MAT_LabScreenB", Load("Assets/OceanSecrets/Materials/Screen_Glow_Blue.mat") },
                { "MAT_LabDark", Load("Assets/OceanSecrets/Materials/Station/Interior_Frame.mat") },
                { "MAT_LabPlastic", Load("Assets/OceanSecrets/Materials/Plastic_Panel_White.mat") },
                { "MAT_LabCoral", Load("Assets/OceanSecrets/Materials/Station/MAT_Coral.mat") },
                { "MAT_LabAmber", Lit("Lab_Amber", new Color(0.7f, 0.38f, 0.08f), 0f, 0.7f, new Color(0.5f, 0.22f, 0.02f)) },
            };
            foreach (var kv in map) if (kv.Value == null) return "[ArtStep26] material missing: " + kv.Key;

            var scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            foreach (var old in all.Where(t => t.name == Root).Select(t => t.gameObject).ToList()) Object.DestroyImmediate(old);
            all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var reference = all.FirstOrDefault(t => t.name == "Station_NeptuneInterior");
            if (reference == null) return "[ArtStep26] run Step 22 first (Station_NeptuneInterior missing)";

            var inst = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath), scene);
            inst.name = Root;
            inst.transform.SetParent(reference.parent, false);
            inst.transform.localPosition = reference.localPosition; inst.transform.localRotation = reference.localRotation; inst.transform.localScale = reference.localScale;
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.sharedMaterials = r.sharedMaterials.Select(m => m != null && map.TryGetValue(m.name, out var real) ? real : m).ToArray();
            }

            int hidden = 0;
            foreach (var n in Old)
                foreach (var t in all.Where(x => x != null && x.name == n))
                    foreach (var r in t.GetComponents<Renderer>()) { r.enabled = false; hidden++; }

            var flash = all.FirstOrDefault(t => t != null && t.name == "EmergencyFlashlight");
            if (flash != null) { var p = flash.position; flash.position = new Vector3(p.x, 1.5f, p.z); }

            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            return "[ArtStep26] lab furniture placed, old renderers hidden " + hidden + ", parts " + inst.GetComponentsInChildren<MeshRenderer>(true).Length;
        }
    }
}
#endif
