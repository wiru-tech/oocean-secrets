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
    /// Art step 3: coral reef. Patterned coral materials per shape and colour, swaying kelp / seaweed / seagrass with
    /// their own speeds, pulsing bioluminescent plants and shell-strewn sand. Uses only textures already in the project.
    /// Material names are Reef3_{role}__{original}, so it is safe to run again.
    /// </summary>
    public static class ArtStep3Reef
    {
        const string Prefix = "Reef3_";

        [MenuItem("OceanSecrets/Art/Step 3 - Coral reef")]
        public static void Apply() { Debug.Log(Run()); }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep3] stop Play mode first";
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "[ArtStep3] cancelled";
                scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            }
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            var reef = all.FirstOrDefault(t => t.name == "03_CoralReef");
            var terrain = all.FirstOrDefault(t => t.name == "Terrain_Ocean");
            if (reef == null || terrain == null) return "[ArtStep3] reef or seabed not found in " + scene.path;
            var seabed = terrain.GetComponent<Renderer>().sharedMaterial;
            if (seabed == null || seabed.shader.name != "OceanSecrets/Seabed") return "[ArtStep3] run step 1 first";

            var made = new Dictionary<string, Material>();
            var renderers = reef.GetComponentsInChildren<Renderer>(true);
            var area = renderers[0].bounds;
            foreach (var r in renderers) area.Encapsulate(r.bounds);
            var rect = new Vector4(area.min.x, area.min.z, area.max.x, area.max.z);

            int changed = 0;
            foreach (var renderer in renderers)
            {
                var materials = renderer.sharedMaterials;
                bool dirty = false;
                for (int i = 0; i < materials.Length; i++)
                {
                    if (materials[i] == null) continue;
                    string source = materials[i].name;
                    if (source.StartsWith(Prefix)) source = source.Substring(source.IndexOf("__") + 2);
                    string role = Role(renderer.name, source);
                    if (role == null) continue;
                    string name = Prefix + role + "__" + source;
                    if (!made.TryGetValue(name, out var material)) made[name] = material = Create(name, role, source, seabed, rect);
                    if (materials[i] == material) continue;
                    materials[i] = material; dirty = true; changed++;
                }
                if (!dirty) continue;
                renderer.sharedMaterials = materials;
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
            }

            // shells on the open seabed inside the reef area
            seabed.SetFloat("_ShellAmount", 0.55f);
            seabed.SetVector("_ShellRect", rect);
            EditorUtility.SetDirty(seabed);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            bool error = made.Values.Any(m => ShaderUtil.ShaderHasError(m.shader));
            return "[ArtStep3] materials=" + made.Count + " slots changed=" + changed + " reefArea=" + rect + " shaderError=" + error;
        }

        internal static string Role(string renderer, string source)
        {
            if (source.StartsWith("Coral_"))
            {
                if (renderer.Contains("Brain")) return "Brain";
                if (renderer.Contains("Fan") && !renderer.Contains("Fragment")) return "Fan";
                if (renderer.Contains("Anemone")) return "Anemone";
                if (renderer.Contains("Tube") || renderer.Contains("Table")) return "Tube";
                return "Branch";
            }
            if (source == "Kelp_DarkGreen") return "Kelp";
            if (source.StartsWith("Seaweed_")) return "Weed";
            if (source == "Seagrass_Green") return "Grass";
            if (source == "Glow_Blue") return "Frond";
            if (source == "Glow_Cyan") return "GlowCoral";
            if (source == "Glow_Purple") return "Bulb";
            if (source == "Glow_Mineral") return "Mineral";
            if (source == "Shell_Pearl") return "Shell";
            // the walkable sand routes stay lighter than the open seabed, so they can still be followed
            if (source == "Sand_Light" && (renderer.StartsWith("SandPath") || renderer.StartsWith("SandPlaza"))) return "Path";
            if (source == "Sand_Light" || source == "Sediment_Patch") return "Sand";
            return null;
        }

        internal static Material Create(string name, string role, string source, Material seabed, Vector4 rect)
        {
            if (role == "Sand" || role == "Path")
            {
                var sand = ArtStep1Textures.MaterialAt(name, "OceanSecrets/Seabed");
                sand.CopyPropertiesFromMaterial(seabed);
                sand.SetTexture("_RockMap", seabed.GetTexture("_SandMap"));       // mounds are slopes, but still sand
                sand.SetColor("_RockTint", seabed.GetColor("_SandTint"));
                sand.SetFloat("_ParallaxDepth", 0f);
                sand.SetFloat("_PatchAmount", 0.16f);
                sand.SetFloat("_ShellAmount", 0.9f);
                sand.SetVector("_ShellRect", Vector4.zero);
                if (role == "Path")
                {
                    var light = seabed.GetColor("_SandTint") * 1.4f;
                    sand.SetColor("_SandTint", light);
                    sand.SetColor("_RockTint", light);
                    sand.SetFloat("_PatchAmount", 0.05f);
                    sand.SetFloat("_ShellAmount", 0.45f);
                }
                return sand;
            }

            var m = ArtStep1Textures.MaterialAt(name, "OceanSecrets/Reef");
            var original = AssetDatabase.LoadAssetAtPath<Material>("Assets/OceanSecrets/Materials/" + source + ".mat");
            bool glow = source.StartsWith("Glow_");
            var texture = !glow && original != null ? original.GetTexture("_BaseMap") as Texture2D : null;
            if (texture != null) texture = ArtStep1Textures.Configure(AssetDatabase.GetAssetPath(texture), false, false);
            m.SetTexture("_BaseMap", texture);
            m.SetColor("_Tint", Color.white);
            m.SetColor("_TipColor", Color.white);
            m.SetColor("_GlowColor", Color.black);
            m.SetFloat("_Translucency", 0f);
            m.SetFloat("_SwayAmount", 0f);
            m.SetFloat("_Tile", 0.9f);

            bool coral = source.StartsWith("Coral_") || role == "Shell";
            m.SetFloat("_SelfLight", coral ? 0.28f : 0f);

            switch (role)
            {
                case "Branch":    Look(m, 1.25f, 1.65f, 1.3f); Pattern(m, 1, 17f, 0.012f, 0.35f); break;
                case "Brain":     Look(m, 1.2f, 1.35f, 0.4f); Pattern(m, 2, 15f, 0.02f, 0.38f); break;
                case "Fan":       Look(m, 1.2f, 1.55f, 1.1f); Pattern(m, 3, 16f, 0.009f, 0.35f); Sway(m, 0.05f, 1f, 1.5f); m.SetFloat("_Translucency", 0.5f); break;
                case "Anemone":   Look(m, 1.25f, 1.9f, 0.46f); Pattern(m, 4, 55f, 0.006f, 0.3f); Sway(m, 0.07f, 2.1f, 7f); m.SetFloat("_Smoothness", 0.45f); break;
                case "Tube":      Look(m, 1.25f, 1.6f, 0.65f); Pattern(m, 4, 38f, 0.012f, 0.4f); break;
                case "Kelp":      Look(m, 1.05f, 1.7f, 5.1f); Pattern(m, 5, 24f, 0.008f, 0.35f); Sway(m, 0.5f, 0.85f, 0.9f); m.SetFloat("_Translucency", 0.9f); m.SetFloat("_Smoothness", 0.4f); break;
                case "Weed":
                    bool turquoise = source.Contains("Turquoise");
                    Look(m, 1.15f, 1.7f, turquoise ? 1.3f : 1.55f); Pattern(m, 5, 30f, 0.006f, 0.3f);
                    Sway(m, turquoise ? 0.2f : 0.25f, turquoise ? 1.15f : 1.4f, 2.2f); m.SetFloat("_Translucency", 0.8f); break;
                case "Grass":     Look(m, 1.15f, 1.8f, 0.65f); Pattern(m, 5, 60f, 0.003f, 0.2f); Sway(m, 0.13f, 1.9f, 3f); m.SetFloat("_Translucency", 0.7f); break;
                case "Frond":     Glow(m, new Color(0.1f, 0.3f, 1f), 4.5f, 1.26f); Pattern(m, 5, 28f, 0.006f, 0.3f); Sway(m, 0.15f, 1.2f, 2f); break;
                case "GlowCoral": Glow(m, new Color(0.05f, 0.85f, 0.9f), 3.8f, 1.35f); Pattern(m, 1, 18f, 0.01f, 0.4f); break;
                case "Bulb":      Glow(m, new Color(0.65f, 0.15f, 1f), 4.2f, 0.95f); Pattern(m, 4, 40f, 0.006f, 0.3f); Sway(m, 0.08f, 1.5f, 3f); break;
                case "Mineral":   Glow(m, new Color(0.2f, 0.9f, 0.7f), 3f, 0.63f); Pattern(m, 4, 22f, 0.008f, 0.3f); m.SetFloat("_Smoothness", 0.75f); break;
                case "Shell":     Look(m, 1.15f, 1.25f, 0.14f); Pattern(m, 4, 190f, 0.003f, 0.3f); m.SetFloat("_Smoothness", 0.65f); m.SetFloat("_Tile", 0.25f); break;
            }
            return m;
        }

        static void Look(Material m, float tint, float tip, float height)
        {
            m.SetColor("_Tint", new Color(tint, tint, tint));
            m.SetColor("_TipColor", new Color(tip, tip, tip));
            m.SetFloat("_Height", height);
            m.SetFloat("_Smoothness", 0.25f);
        }

        static void Glow(Material m, Color colour, float strength, float height)
        {
            m.SetColor("_Tint", colour * 0.45f);
            m.SetColor("_TipColor", colour * 0.8f);
            m.SetColor("_GlowColor", colour * strength);
            m.SetFloat("_Height", height);
            m.SetFloat("_Smoothness", 0.4f);
        }

        static void Pattern(Material m, int kind, float scale, float depth, float shade)
        {
            m.SetFloat("_Pattern", kind);
            m.SetFloat("_PatternScale", scale);
            m.SetFloat("_PatternDepth", depth);
            m.SetFloat("_PatternShade", shade);
        }

        static void Sway(Material m, float amount, float speed, float wave)
        {
            m.SetFloat("_SwayAmount", amount);
            m.SetFloat("_SwaySpeed", speed);
            m.SetFloat("_SwayWave", wave);
        }
    }
}
#endif
