#if UNITY_EDITOR
using System.Linq;
using OceanSecrets.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanSecrets.EditorTools
{
    /// <summary>Step 24: hair on the player, and clears the rock and kelp that the opening cinematic camera flew through. Safe to run again.</summary>
    public static class ArtStep24Fixes
    {
        const string HairFbx = "Assets/OceanSecrets/Models/Player/Player_Hair.fbx";

        [MenuItem("OceanSecrets/Art/Step 24 - Hair and cinematic clearance")]
        public static void Apply() { Debug.Log(Run()); }

        static Material HairMaterial()
        {
            string path = "Assets/OceanSecrets/Materials/Station/MAT_Hair.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", new Color(0.13f, 0.085f, 0.055f));
            m.SetFloat("_Smoothness", 0.45f); m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep24] stop Play mode first";
            var scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            var report = "";

            // ---- hair
            var importer = (ModelImporter)AssetImporter.GetAtPath(HairFbx);
            if (importer != null)
            {
                importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
                importer.materialLocation = ModelImporterMaterialLocation.External;
                importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "MAT_Hair"), HairMaterial());
                importer.SaveAndReimport();
            }
            var pc = Object.FindFirstObjectByType<PlayerController>();
            var lab = pc != null ? pc.labVisual : null;
            if (lab == null) return "[ArtStep24] player lab visual not found";
            foreach (var old in lab.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Player_Hair_Root").Select(t => t.gameObject).ToList()) Object.DestroyImmediate(old);
            var bone = lab.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "head");
            var headRenderer = lab.transform.Find("Scn_Head");
            if (bone == null || headRenderer == null) return "[ArtStep24] head bone/renderer not found";
            var b = headRenderer.GetComponent<Renderer>().bounds;
            var hair = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(HairFbx), scene);
            hair.name = "Player_Hair_Root";
            hair.transform.position = new Vector3(b.center.x, b.max.y - 0.112f, b.center.z - 0.01f);
            hair.transform.rotation = lab.transform.rotation;
            hair.transform.SetParent(bone, true);
            var hairMat = HairMaterial();
            foreach (var r in hair.GetComponentsInChildren<Renderer>(true)) { r.shadowCastingMode = ShadowCastingMode.Off; r.sharedMaterials = r.sharedMaterials.Select(_ => hairMat).ToArray(); }
            report += "hair ok; ";

            // ---- rock and kelp across the camera path (Shot 2 to 3)
            foreach (var n in new[] { "Rock_Big_13", "Kelp_Extra_48" })
            {
                var t = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(x => x.name == n);
                if (t == null) { report += n + " missing; "; continue; }
                var r = t.GetComponentInChildren<Renderer>();
                if (r != null && r.bounds.center.z > -50f) { t.position += new Vector3(0f, 0f, -18f); report += n + " moved; "; }
                else report += n + " already clear; ";
            }
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "[ArtStep24] " + report;
        }
    }
}
#endif
