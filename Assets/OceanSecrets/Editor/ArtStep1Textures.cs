#if UNITY_EDITOR
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OceanSecrets.EditorTools
{
    /// <summary>
    /// Art step 1: PBR seabed and station exterior. Creates the materials in Materials/PBR and assigns them in the
    /// gameplay scene. Textures come from Textures/PBR/&lt;ambientCG id&gt;/ when present, otherwise the project's own
    /// colour textures are used (no normal / roughness detail then). Safe to run again after adding textures.
    /// </summary>
    public static class ArtStep1Textures
    {
        const string Root = "Assets/OceanSecrets/";
        const string Downloads = Root + "Textures/PBR/";
        const string Output = Root + "Materials/PBR";
        const string Sand = "Ground054", Pebbles = "Gravel023", Plates = "MetalPlates006", Rust = "Rust004", Algae = "Moss002";

        [MenuItem("OceanSecrets/Art/Step 1 - Seabed and station exterior")]
        public static void Apply() { Debug.Log(Run()); }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep1] stop Play mode first";
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "[ArtStep1] cancelled";
                scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            }

            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            var terrain = all.FirstOrDefault(t => t.name == "Terrain_Ocean");
            var exterior = all.FirstOrDefault(t => t.name == "Station_Exterior");
            var foundation = all.FirstOrDefault(t => t.name == "Station_Foundation");
            if (terrain == null || exterior == null || foundation == null) return "[ArtStep1] seabed or station not found in " + scene.path;
            var bounds = foundation.GetComponent<Renderer>().bounds;
            var centre = new Vector4(bounds.center.x, bounds.max.y, bounds.center.z, 0f);   // y = station floor level

            Directory.CreateDirectory(Output);
            AssetDatabase.Refresh();

            var seabed = MaterialAt("Seabed_PBR", "OceanSecrets/Seabed");
            Set(seabed, "_SandMap", Pick(Sand, "Color", "Sand_Light_BaseColor"));
            Set(seabed, "_SandNormal", Pick(Sand, "NormalGL", null, true));
            var height = Pick(Sand, "Displacement", null, false, true);
            Set(seabed, "_SandHeight", height);
            Set(seabed, "_PebbleMap", Pick(Pebbles, "Color", "Sediment_Patch_BaseColor"));
            Set(seabed, "_PebbleNormal", Pick(Pebbles, "NormalGL", null, true));
            Set(seabed, "_RockMap", Pick(null, null, "Reef_Rock_BaseColor"));
            seabed.SetFloat("_ParallaxDepth", height != null ? 0.05f : 0f);
            seabed.SetVector("_StationCenter", centre);
            bool downloaded = Find(Sand, "Color") != null;     // the downloaded sand is darker and browner than the project's own
            seabed.SetColor("_SandTint", downloaded ? new Color(1.35f, 1.35f, 1.42f) : new Color(0.84f, 0.82f, 0.78f));
            seabed.SetColor("_PebbleTint", new Color(0.72f, 0.72f, 0.7f));
            seabed.SetFloat("_PatchAmount", 0.3f);

            var white = Hull("Hull_White", "Painted_Metal_White_BaseColor", new Color(1.35f, 1.38f, 1.4f), 0.25f, centre);
            var grey = Hull("Hull_Grey", "Painted_Metal_Grey_BaseColor", new Color(1.05f, 1.12f, 1.2f), 0.25f, centre);
            var steel = Hull("Hull_Steel", "Dark_Steel_BaseColor", new Color(0.8f, 0.86f, 0.94f), 0.15f, centre);

            terrain.GetComponent<Renderer>().sharedMaterial = seabed;
            int changed = 0;
            foreach (var renderer in exterior.GetComponentsInChildren<Renderer>(true))
            {
                var materials = renderer.sharedMaterials;
                bool dirty = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    var swap = materials[i].name == "Painted_Metal_White" ? white
                             : materials[i].name == "Painted_Metal_Grey" ? grey
                             : materials[i].name == "Dark_Steel" ? steel : null;
                    if (swap == null) continue;
                    materials[i] = swap; dirty = true; changed++;
                }
                if (!dirty) continue;
                renderer.sharedMaterials = materials;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }
            PrefabUtility.RecordPrefabInstancePropertyModifications(terrain.GetComponent<Renderer>());

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);

            string errors = string.Join(",", new[] { seabed, white }.Where(m => ShaderUtil.ShaderHasError(m.shader)).Select(m => m.shader.name));
            return "[ArtStep1] hull material slots=" + changed + " centre=" + centre + " downloadedTextures=" + Directory.Exists(Downloads) +
                   " shaderErrors=" + (errors.Length == 0 ? "none" : errors);
        }

        internal static Material Hull(string name, string fallback, Color tint, float metallic, Vector4 centre)
        {
            var material = MaterialAt(name, "OceanSecrets/StationHull");
            var plates = Find(Plates, "Color");
            Set(material, "_MetalMap", plates != null ? Configure(plates, false, false) : Pick(null, null, fallback));
            // the project's own textures are already coloured; the neutral downloaded plates need the tint
            material.SetColor("_Tint", plates != null ? tint : Color.white);
            Set(material, "_MetalNormal", Pick(Plates, "NormalGL", null, true));
            Set(material, "_MetalMetallic", Pick(Plates, "Metalness", null, false, true));
            Set(material, "_MetalRoughness", Pick(Plates, "Roughness", null, false, true));
            Set(material, "_RustMap", Pick(Rust, "Color", "Rusted_Metal_BaseColor"));
            Set(material, "_AlgaeMap", Pick(Algae, "Color", "Marine_Growth_BaseColor"));
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_BarnacleAmount", 0.3f);
            material.SetVector("_StationCenter", centre);
            material.SetColor("_RustTint", new Color(1.25f, 1.05f, 0.9f));
            material.SetColor("_AlgaeTint", new Color(0.85f, 0.95f, 0.75f));
            return material;
        }

        internal static Material MaterialAt(string name, string shaderName)
        {
            var shader = Shader.Find(shaderName);
            if (shader == null) throw new System.Exception("Shader missing: " + shaderName);
            string path = Output + "/" + name + ".mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null) { material = new Material(shader); AssetDatabase.CreateAsset(material, path); }
            material.shader = shader;
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
            return material;
        }

        static void Set(Material material, string property, Texture2D texture) { material.SetTexture(property, texture); }

        internal static string Find(string id, string map)
        {
            if (id == null || !Directory.Exists(Downloads + id)) return null;
            return Directory.GetFiles(Downloads + id)
                .Where(f => !f.EndsWith(".meta") && Path.GetFileNameWithoutExtension(f).EndsWith("_" + map))
                .Select(f => f.Replace('\\', '/')).FirstOrDefault();
        }

        internal static Texture2D Pick(string id, string map, string fallback, bool normal = false, bool linear = false)
        {
            string path = Find(id, map);
            if (path == null && fallback != null) path = Root + "Textures/" + fallback + ".png";
            return path == null ? null : Configure(path, normal, linear);
        }

        // 1024 max, block compressed (DXT1 / DXT5 on Windows), sharpened mips for the target GPU
        internal static Texture2D Configure(string path, bool normal, bool linear)
        {
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) return null;
            importer.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (!normal) importer.sRGBTexture = !linear;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Compressed;
            importer.mipmapEnabled = true;
            importer.mipMapBias = -0.5f;
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = 4;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
#endif
