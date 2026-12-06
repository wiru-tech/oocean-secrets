#if UNITY_EDITOR
using System.IO;
using System.Linq;
using OceanSecrets.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OceanSecrets.EditorTools
{
    /// <summary>
    /// Art step 4: moving caustics on every seabed material (a tileable pattern baked here, nothing downloaded)
    /// and marine snow around the player. Safe to run again.
    /// </summary>
    public static class ArtStep4Atmosphere
    {
        const string Folder = "Assets/OceanSecrets/Textures/PBR/Caustics";
        const string CausticPath = Folder + "/Caustics_Baked.png";
        const string SnowObject = "OceanSecrets_MarineSnow";

        [MenuItem("OceanSecrets/Art/Step 4 - Caustics and marine snow")]
        public static void Apply() { Debug.Log(Run()); }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep4] stop Play mode first";
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "[ArtStep4] cancelled";
                scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            }
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
            var atmosphere = all.Select(t => t.GetComponent<UnderwaterAtmosphereController>()).FirstOrDefault(a => a != null);
            if (atmosphere == null) return "[ArtStep4] atmosphere controller not found in " + scene.path;

            // caustics on every seabed material (open seabed and the reef sand made in step 3)
            BakeCaustics();
            AssetDatabase.Refresh();
            var caustics = AssetDatabase.LoadAssetAtPath<Texture2D>(CausticPath);
            if (caustics == null) return "[ArtStep4] caustics texture did not import: " + CausticPath;
            int seabeds = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/OceanSecrets/Materials" }))
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (m == null || m.shader.name != "OceanSecrets/Seabed") continue;
                m.SetTexture("_CausticMap", caustics);
                m.SetColor("_CausticColor", new Color(0.62f, 0.92f, 1f));
                m.SetFloat("_CausticStrength", 1.3f);
                m.SetFloat("_CausticTile", 3f);
                m.SetFloat("_CausticSpeed", 0.02f);
                m.SetFloat("_CausticDistance", 40f);
                m.SetFloat("_CausticWaterLevel", atmosphere.waterLevel);
                EditorUtility.SetDirty(m);
                seabeds++;
            }

            // marine snow
            var snowMaterial = ArtStep1Textures.MaterialAt("MarineSnow", "OceanSecrets/MarineSnow");
            snowMaterial.SetColor("_Color", new Color(1.2f, 1.35f, 1.45f));
            var holder = scene.GetRootGameObjects().FirstOrDefault(g => g.name == SnowObject);
            if (holder == null)
            {
                holder = new GameObject(SnowObject);
                SceneManager.MoveGameObjectToScene(holder, scene);
            }
            var snow = holder.GetComponent<MarineSnow>();
            if (snow == null) snow = holder.AddComponent<MarineSnow>();
            snow.material = snowMaterial;
            snow.opacity = 0.9f;
            snow.atmosphere = atmosphere;
            EditorUtility.SetDirty(snow);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            bool error = ShaderUtil.ShaderHasError(snowMaterial.shader) || ShaderUtil.ShaderHasError(Shader.Find("OceanSecrets/Seabed"));
            return "[ArtStep4] seabed materials=" + seabeds + " map=" + caustics.name + " snow added, shaderError=" + error;
        }

        /// <summary>A tileable net of thin bright lines: the borders between cells of a wrapped, gently warped cell grid.</summary>
        static void BakeCaustics()
        {
            const int size = 256, cells = 5;
            var texture = new Texture2D(size, size, TextureFormat.RGB24, false, true);
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                const float turn = Mathf.PI * 2f;
                // whole numbers of waves per tile keep the warp seamless
                float px = u * cells + 0.22f * Mathf.Sin(turn * (2f * v + u)) + 0.1f * Mathf.Sin(turn * (5f * v) + 1.7f);
                float py = v * cells + 0.22f * Mathf.Sin(turn * (2f * u - v) + 2.1f) + 0.1f * Mathf.Sin(turn * (4f * u) + 0.4f);
                int cx = Mathf.FloorToInt(px), cy = Mathf.FloorToInt(py);
                float first = 9f, second = 9f;
                for (int j = -2; j <= 2; j++)
                for (int i = -2; i <= 2; i++)
                {
                    int gx = cx + i, gy = cy + j;
                    int wx = (gx % cells + cells) % cells, wy = (gy % cells + cells) % cells;
                    float dx = gx + 0.15f + 0.7f * Hash(wx, wy, 1) - px;
                    float dy = gy + 0.15f + 0.7f * Hash(wx, wy, 2) - py;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d < first) { second = first; first = d; }
                    else if (d < second) second = d;
                }
                float border = 1f - Mathf.Clamp01((second - first) / 0.5f);
                float light = Mathf.Pow(border, 3f) * 0.92f + 0.08f * first * first;
                byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(light) * 255f);
                pixels[y * size + x] = new Color32(b, b, b, 255);
            }
            texture.SetPixels32(pixels);
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(CausticPath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(CausticPath, ImportAssetOptions.ForceSynchronousImport);
            ArtStep1Textures.Configure(CausticPath, false, true);
        }

        static float Hash(int x, int y, int salt)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + salt * 1442695041);
                h = (h ^ (h >> 13)) * 1274126177u;
                return ((h ^ (h >> 16)) & 0xffffff) / 16777216f;
            }
        }
    }
}
#endif
