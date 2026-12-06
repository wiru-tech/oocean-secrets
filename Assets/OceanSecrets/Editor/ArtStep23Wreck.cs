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

        const string TexDir = "Assets/OceanSecrets/Textures/Wreck/";

        static Texture2D Tex(string file, bool normal)
        {
            string path = TexDir + file;
            var imp = (TextureImporter)AssetImporter.GetAtPath(path);
            if (imp != null)
            {
                bool want = normal;
                if ((imp.textureType == TextureImporterType.NormalMap) != want || imp.sRGBTexture == normal)
                {
                    imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                    imp.sRGBTexture = !normal; imp.mipmapEnabled = true; imp.anisoLevel = 4;
                    imp.SaveAndReimport();
                }
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material Pbr(string name, string colour, string normal, Color tint, float smooth, Vector2 tiling)
        {
            var m = Make(name, tint, smooth, Color.black);
            m.SetTexture("_BaseMap", Tex(colour, false)); m.SetTexture("_MainTex", Tex(colour, false));
            m.SetTextureScale("_BaseMap", tiling);
            m.SetTexture("_BumpMap", Tex(normal, true)); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Planks with rust staining, algae and barnacles that grow with height above the seabed (the project's StationHull shader).</summary>
        static Material Grown()
        {
            var m = ArtStep1Textures.MaterialAt("Wreck_WoodGrown", "OceanSecrets/StationHull");
            m.SetTexture("_MetalMap", Tex("Planks_Color.jpg", false));
            m.SetTexture("_MetalNormal", Tex("Planks_Normal.jpg", true));
            m.SetTexture("_RustMap", Tex("Rust_Color.jpg", false));
            var algae = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/OceanSecrets/Textures/Marine_Growth_BaseColor.png");
            if (algae != null) m.SetTexture("_AlgaeMap", algae);
            m.SetColor("_Tint", new Color(0.3f, 0.24f, 0.18f));
            m.SetFloat("_Tile", 5f); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.15f);
            m.SetFloat("_RustAmount", 0.6f); m.SetColor("_RustTint", new Color(1.1f, 0.8f, 0.6f));
            m.SetFloat("_AlgaeHeight", 2f); m.SetColor("_AlgaeTint", new Color(0.55f, 0.85f, 0.5f));
            m.SetFloat("_BarnacleAmount", 0.4f);
            m.SetVector("_StationCenter", new Vector4(88f, -2.5f, 0f, 0f));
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
                { "MAT_WreckWood", Grown() },
                { "MAT_WreckRope", Pbr("MAT_WreckRope", "Rope_Color.jpg", "Rope_Normal.jpg", new Color(0.7f, 0.65f, 0.55f), 0.05f, new Vector2(1f, 1f)) },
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
            foreach (var r in inst.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.sharedMaterials = r.sharedMaterials.Select(m => m != null && map.TryGetValue(m.name, out var real) ? real : m).ToArray();      // the importer remap alone does not stick for these
            }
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
