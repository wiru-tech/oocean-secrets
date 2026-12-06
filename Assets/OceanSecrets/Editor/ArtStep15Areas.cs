#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OceanSecrets.EditorTools
{
    /// <summary>
    /// The four areas that had only flat colour textures: the airlock, the cave, the shipwreck and the industrial zone.
    /// Reuses the station interior, hull and reef shaders and adds one new shader for cave rock. Uses the ambientCG packs
    /// already downloaded. Safe to run again.
    /// </summary>
    public static class ArtStep15Areas
    {
        const string Plates = "MetalPlates006", Rust = "Rust004", Gravel = "Gravel023", Moss = "Moss002";
        static int swapped;

        [MenuItem("OceanSecrets/Art/Step 15 - Airlock, cave, shipwreck, industrial")]
        public static void Apply() { Debug.Log(Run()); }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep15] stop Play mode first";
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "[ArtStep15] cancelled";
                scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            }
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            Transform Find(string name) => all.FirstOrDefault(t => t.name == name);
            var station = Find("Station_Interior");
            var cave = Find("04_Cave"); var wreck = Find("05_Shipwreck"); var industrial = Find("06_IndustrialZone");
            var seabed = AssetDatabase.LoadAssetAtPath<Material>("Assets/OceanSecrets/Materials/PBR/Seabed_PBR.mat");
            if (station == null || cave == null || wreck == null || industrial == null || seabed == null) return "[ArtStep15] areas not found, run the earlier art steps first";
            swapped = 0;
            var report = new List<string>();

            report.Add("airlock=" + Airlock(all));
            report.Add("cave=" + Cave(cave, seabed));
            report.Add("wreck=" + Wreck(wreck, seabed));
            report.Add("industrial=" + Industrial(industrial));

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            bool error = new[] { "OceanSecrets/CaveRock", "OceanSecrets/StationHull", "OceanSecrets/Interior", "OceanSecrets/Reef" }.Any(n => ShaderUtil.ShaderHasError(Shader.Find(n)));
            return "[ArtStep15] slots changed=" + swapped + " shaderError=" + error + " " + string.Join(" | ", report);
        }

        // ------------------------------------------------------------ airlock
        static string Airlock(Transform[] all)
        {
            var parts = all.Where(t => t.name.Contains("Airlock") || t.name.Contains("Vestibule")).Select(t => t.GetComponent<Renderer>()).Where(r => r != null).ToArray();
            var white = Load("Interior_Wall_White"); var grey = Load("Interior_Wall_Grey"); var steel = Load("Hull_Steel");
            int n = 0;
            foreach (var r in parts)
            {
                if (r.name.StartsWith("Floor_"))
                {
                    var b = r.bounds;
                    var floor = ArtStep2Interior.Surface("Interior_" + r.name, ArtStep2Interior.Tread, "Dark_Steel_BaseColor", 1.2f);
                    bool own = ArtStep1Textures.Find(ArtStep2Interior.Tread, "Color") == null;
                    // wet metal: smoother than the dry rooms, darker edges where water has run
                    ArtStep2Interior.Wear(floor, own ? new Color(1.6f, 1.75f, 1.9f) : new Color(1.5f, 1.65f, 1.8f), 0.3f, 0.62f, 0.15f, 0.9f);
                    floor.SetVector("_RoomRect", new Vector4(b.min.x, b.min.z, b.max.x, b.max.z));
                    floor.SetFloat("_FloorY", b.max.y);
                    r.sharedMaterials = r.sharedMaterials.Select(m => floor).ToArray();
                    PrefabUtility.RecordPrefabInstancePropertyModifications(r); n++;
                    continue;
                }
                n += Swap(r, m => m.name == "Painted_Metal_Grey" ? grey : m.name == "Plastic_Panel_White" ? white : m.name == "Dark_Steel" ? steel : null);
            }
            return n.ToString();
        }

        // ------------------------------------------------------------ cave
        static string Cave(Transform cave, Material seabed)
        {
            var rock = CaveRock("Cave_Rock", new Color(1.6f, 1.6f, 1.7f), 0.55f, 0.32f);
            var stone = CaveRock("Cave_Stone", new Color(1.5f, 1.45f, 1.35f), 0.3f, 0.5f);
            var silt = CaveRock("Cave_Silt", new Color(1.1f, 1.1f, 1.1f), 0.1f, 1f);
            var plants = new Dictionary<string, Material>();
            int n = 0;
            foreach (var r in cave.GetComponentsInChildren<Renderer>(true))
            {
                n += Swap(r, m =>
                {
                    switch (m.name)
                    {
                        case "Cave_Rock_Dark": case "Reef_Rock": return rock;
                        case "Sand_Light": return stone;
                        case "Sediment_Patch": case "Cave_Sediment": return silt;
                    }
                    return PlantMaterial(r.name, m.name, seabed, plants);
                });
            }
            return n.ToString();
        }

        static Material CaveRock(string name, Color tint, float moss, float silt)
        {
            var m = ArtStep1Textures.MaterialAt(name, "OceanSecrets/CaveRock");
            m.SetTexture("_RockMap", ArtStep1Textures.Pick(null, null, "Cave_Rock_Dark_BaseColor"));
            m.SetTexture("_RockNormal", ArtStep1Textures.Pick(Gravel, "NormalGL", null, true));
            m.SetTexture("_MossMap", ArtStep1Textures.Pick(Moss, "Color", "Marine_Growth_BaseColor"));
            m.SetTexture("_SiltMap", ArtStep1Textures.Pick(null, null, "Cave_Sediment_BaseColor"));
            m.SetColor("_Tint", tint);
            m.SetColor("_MossTint", new Color(0.55f, 0.75f, 0.5f));
            m.SetColor("_SiltTint", new Color(1.15f, 1.15f, 1.1f));
            m.SetFloat("_Tile", 1.6f);
            m.SetFloat("_NormalStrength", 0.6f);
            m.SetFloat("_MossAmount", moss);
            m.SetFloat("_SiltAmount", silt);
            m.SetFloat("_Smoothness", 0.12f);
            m.SetFloat("_Wet", 0.45f);
            return m;
        }

        /// <summary>Corals, kelp and glowing plants get the same swaying reef materials in the cave and at the wreck.</summary>
        static Material PlantMaterial(string renderer, string source, Material seabed, Dictionary<string, Material> made)
        {
            string role = ArtStep3Reef.Role(renderer, source);
            if (role == null || role == "Sand" || role == "Path") return null;
            string name = "Reef3_" + role + "__" + source;
            if (!made.TryGetValue(name, out var material))
            {
                material = AssetDatabase.LoadAssetAtPath<Material>("Assets/OceanSecrets/Materials/PBR/" + name + ".mat");
                if (material == null) material = ArtStep3Reef.Create(name, role, source, seabed, Vector4.zero);
                made[name] = material;
            }
            return material;
        }

        // ------------------------------------------------------------ shipwreck
        static string Wreck(Transform wreck, Material seabed)
        {
            var hull = wreck.GetComponentsInChildren<Renderer>(true).FirstOrDefault(r => r.name == "Ship_Hull_Shell");
            var b = hull != null ? hull.bounds : new Bounds(new Vector3(89f, 0f, 0f), Vector3.one * 20f);
            var centre = new Vector4(b.center.x, -2.5f, b.center.z, 0f);        // y = where the wreck meets the seabed
            var rusty = Metal("Wreck_Rust", new Color(1.0f, 0.68f, 0.5f), 0.7f, 0.25f, 0.2f, centre);
            var paint = Metal("Wreck_Paint", new Color(0.85f, 1.0f, 1.15f), 0.55f, 0.3f, 0.35f, centre);
            var steel = Metal("Wreck_Steel", new Color(0.95f, 1.0f, 1.05f), 0.5f, 0.55f, 0.3f, centre);
            var orange = Metal("Wreck_Orange", new Color(1.2f, 0.62f, 0.25f), 0.75f, 0.35f, 0.3f, centre);
            var plants = new Dictionary<string, Material>();
            int n = 0;
            foreach (var r in wreck.GetComponentsInChildren<Renderer>(true))
                n += Swap(r, m =>
                {
                    switch (m.name)
                    {
                        case "Shipwreck_Rust": return rusty;
                        case "Shipwreck_PaintedMetal": return paint;
                        case "Dark_Steel": return steel;
                        case "Industrial_Orange": return orange;
                    }
                    return PlantMaterial(r.name, m.name, seabed, plants);
                });
            return n.ToString();
        }

        // ------------------------------------------------------------ industrial zone
        static string Industrial(Transform zone)
        {
            var centre = new Vector4(0f, -1.5f, -90f, 0f);
            var metal = Metal("Industrial_Metal", new Color(0.5f, 0.55f, 0.62f), 0.55f, 0.55f, 0.35f, centre);
            var paint = Metal("Industrial_Paint", new Color(1.7f, 0.82f, 0.28f), 0.7f, 0.4f, 0.4f, centre);
            var machinery = Metal("Industrial_Machinery", new Color(0.46f, 0.44f, 0.42f), 0.85f, 0.65f, 0.3f, centre);
            var steel = Metal("Industrial_Steel", new Color(0.42f, 0.44f, 0.48f), 0.6f, 0.7f, 0.3f, centre);
            var grate = Metal("Industrial_Grate", new Color(0.9f, 0.9f, 0.92f), 0.5f, 0.6f, 0.25f, centre);
            grate.SetTexture("_MetalMap", ArtStep1Textures.Pick("DiamondPlate008C", "Color", "Dark_Steel_BaseColor"));
            grate.SetTexture("_MetalNormal", ArtStep1Textures.Pick("DiamondPlate008C", "NormalGL", null, true));
            grate.SetTexture("_MetalMetallic", ArtStep1Textures.Pick("DiamondPlate008C", "Metalness", null, false, true));
            grate.SetTexture("_MetalRoughness", ArtStep1Textures.Pick("DiamondPlate008C", "Roughness", null, false, true));
            grate.SetFloat("_Tile", 1.6f);
            var concrete = Metal("Industrial_Concrete_PBR", new Color(1f, 1f, 1f), 0.8f, 0.1f, 0.5f, centre);
            concrete.SetTexture("_MetalMap", ArtStep1Textures.Pick(null, null, "Industrial_Concrete_BaseColor"));
            concrete.SetTexture("_MetalNormal", ArtStep1Textures.Pick(Gravel, "NormalGL", null, true));
            concrete.SetTexture("_MetalMetallic", null);
            concrete.SetTexture("_MetalRoughness", null);
            concrete.SetFloat("_Metallic", 0f);
            concrete.SetFloat("_Tile", 3.5f);
            int n = 0;
            foreach (var r in zone.GetComponentsInChildren<Renderer>(true))
                n += Swap(r, m =>
                {
                    switch (m.name)
                    {
                        case "Industrial_DarkMetal": return metal;
                        case "Industrial_Orange": return paint;
                        case "Machinery_Damaged": return machinery;
                        case "Dark_Steel": return steel;
                        case "Floor_Grate": return grate;
                        case "Industrial_Concrete": return concrete;
                    }
                    return null;
                });
            return n.ToString();
        }

        // ------------------------------------------------------------ shared
        /// <summary>Weathered painted metal with rust streaks and, near the base, algae and barnacles (the station hull shader).</summary>
        static Material Metal(string name, Color tint, float rust, float metallic, float smoothness, Vector4 centre)
        {
            var m = ArtStep1Textures.Hull(name, "Dark_Steel_BaseColor", tint, metallic, centre);
            m.SetColor("_Tint", tint);
            m.SetFloat("_RustAmount", rust);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Tile", 2.4f);
            m.SetFloat("_AlgaeHeight", 2.2f);
            m.SetFloat("_BarnacleAmount", 0.45f);
            m.SetColor("_RustTint", new Color(1.3f, 1.0f, 0.8f));
            return m;
        }

        static Material Load(string name) => AssetDatabase.LoadAssetAtPath<Material>("Assets/OceanSecrets/Materials/PBR/" + name + ".mat");

        static int Swap(Renderer renderer, System.Func<Material, Material> pick)
        {
            var materials = renderer.sharedMaterials;
            int changed = 0;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] == null) continue;
                var swap = pick(materials[i]);
                if (swap == null || swap == materials[i]) continue;
                materials[i] = swap; changed++;
            }
            if (changed == 0) return 0;
            renderer.sharedMaterials = materials;
            PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            swapped += changed;
            return changed;
        }
    }
}
#endif
