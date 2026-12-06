#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanSecrets.EditorTools
{
    /// <summary>
    /// Step 29: Quaternius Modular SciFi MegaKit (CC0) wall panels and props dressing the station interior.
    /// Visual only (props get simple colliders where they fit). Safe to run again.
    /// </summary>
    public static class ArtStep29Kit
    {
        const string Dir = "Assets/OceanSecrets/ThirdParty/Quaternius/";
        const string MatDir = Dir + "Materials/";
        const string Root = "Station_NeptuneKit";
        const float Floor = 0.5f, Ceil = 4.2f;

        static readonly Dictionary<string, Vector4> Rooms = new Dictionary<string, Vector4>   // x0, x1, y0, y1 (Blender plan coords == Unity x, z)
        {
            { "Hub", new Vector4(-17.4f, 17.4f, -9.4f, -5.7f) }, { "Lab", new Vector4(-17.4f, -8.1f, -5.3f, 4.8f) }, { "Control", new Vector4(-7.8f, 7.8f, -5.3f, 4.9f) },
            { "Oxygen", new Vector4(8.1f, 17.4f, -5.3f, 4.8f) }, { "Generator", new Vector4(-17.4f, -0.1f, 5.2f, 17.4f) }, { "Storage", new Vector4(0.1f, 17.4f, 5.2f, 17.4f) },
            { "DivePrep", new Vector4(-17.4f, -4.2f, -17.4f, -9.6f) }, { "Electrical", new Vector4(4.2f, 17.4f, -17.4f, -9.6f) },
        };

        [MenuItem("OceanSecrets/Art/Step 29 - Kit interior")]
        public static void Apply() { Debug.Log(Run()); }

        // ---------------------------------------------------------------- materials
        static Texture2D Tex(string file, bool normal)
        {
            string path = Dir + "Textures/" + file;
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp == null) return null;
            if ((imp.textureType == TextureImporterType.NormalMap) != normal || imp.sRGBTexture == normal)
            {
                imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                imp.sRGBTexture = !normal; imp.mipmapEnabled = true; imp.anisoLevel = 4; imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material Lit(string name, string trim, Color tint, float metal, float smooth, bool emissive)
        {
            Directory.CreateDirectory(MatDir);
            string path = MatDir + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", tint); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
            if (trim != null)
            {
                var bc = Tex("T_" + trim + "_BaseColor.png", false); var nm = Tex("T_" + trim + "_Normal.png", true);
                m.SetTexture("_BaseMap", bc); m.SetTexture("_MainTex", bc);
                if (nm != null) { m.SetTexture("_BumpMap", nm); m.EnableKeyword("_NORMALMAP"); }
                if (emissive)
                {
                    string ef = trim == "PaddedWall" ? "T_PaddingWall_Emissive.png" : "T_" + trim + "_Emissive.png";
                    var em = Tex(ef, false);
                    if (em != null) { m.SetTexture("_EmissionMap", em); m.SetColor("_EmissionColor", Color.white * 1.2f); m.EnableKeyword("_EMISSION"); }
                }
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material Plain(string name, Color c, float metal, float smooth, Color emission)
        {
            var m = Lit(name, null, c, metal, smooth, false);
            if (emission.maxColorComponent > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission); }
            return m;
        }

        static Dictionary<string, Material> BuildMaterials()
        {
            return new Dictionary<string, Material>
            {
                { "MI_Trim_01", Lit("Kit_Trim_01", "Trim_01", Color.white, 0.08f, 0.4f, true) },
                { "MI_Trim_02", Lit("Kit_Trim_02", "Trim_02", Color.white, 0.08f, 0.4f, false) },
                { "MI_Trim_03", Lit("Kit_Trim_03", "Trim_03", Color.white, 0.08f, 0.4f, false) },
                { "MI_Trim_03_Dark", Lit("Kit_Trim_03_Dark", "Trim_03", new Color(0.55f, 0.57f, 0.6f), 0.1f, 0.4f, false) },
                { "MI_Trim_03_Cables_Blue", Lit("Kit_Trim_Cables", "Trim_03", new Color(0.4f, 0.5f, 0.7f), 0.3f, 0.4f, false) },
                { "MI_PaddedWall", Lit("Kit_PaddedWall", "PaddedWall", Color.white, 0.1f, 0.35f, true) },
                { "MI_Decal_Red", Plain("Kit_DecalRed", new Color(0.8f, 0.1f, 0.08f), 0f, 0.3f, Color.black) },
                { "M_Decal_White", Plain("Kit_DecalWhite", new Color(0.85f, 0.87f, 0.9f), 0f, 0.3f, Color.black) },
                { "M_Decal_Screen", AssetDatabase.LoadAssetAtPath<Material>("Assets/OceanSecrets/Materials/Screen_Glow_Cyan.mat") },
                { "M_Black", Plain("Kit_Black", new Color(0.03f, 0.03f, 0.035f), 0.3f, 0.5f, Color.black) },
                { "M_Light", Plain("Kit_Light", new Color(0.9f, 0.98f, 1f), 0f, 0.5f, new Color(0.6f, 0.95f, 1f) * 2.2f) },
                { "M_Glass", AssetDatabase.LoadAssetAtPath<Material>("Assets/OceanSecrets/Materials/Reinforced_Glass.mat") },
            };
        }

        // ---------------------------------------------------------------- placement helpers
        static GameObject Load(string rel) { return AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "Models/" + rel + ".fbx"); }

        static GameObject Place(Transform parent, Dictionary<string, Material> mats, string rel, Vector3 localPos, float yaw, Vector3? scale = null)
        {
            var prefab = Load(rel); if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f); go.transform.localScale = scale ?? Vector3.one;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.sharedMaterials = r.sharedMaterials.Select(m => m != null && mats.TryGetValue(m.name, out var real) && real != null ? real : m).ToArray();
            }
            return go;
        }

        // inward normal and yaw so a kit module's -x side faces into the room (the module's wall plane is its local +x edge)
        static void EdgeFrame(string e, out Vector3 n, out float yaw)
        {
            switch (e) { case "S": n = new Vector3(0, 0, 1); yaw = 90f; break; case "N": n = new Vector3(0, 0, -1); yaw = 270f; break; case "W": n = new Vector3(1, 0, 0); yaw = 180f; break; default: n = new Vector3(-1, 0, 0); yaw = 0f; break; }
        }

        static Vector3 WallPoint(Vector4 r, string e, float a, float off)     // Unity local: (x, height, z)
        {
            switch (e) { case "S": return new Vector3(a, 0, r.z + off); case "N": return new Vector3(a, 0, r.w - off); case "W": return new Vector3(r.x + off, 0, a); default: return new Vector3(r.y - off, 0, a); }
        }

        static List<(float, float)> Runs(string bits, float a0, float minLen)
        {
            var o = new List<(float, float)>(); int start = -1;
            for (int i = 0; i <= bits.Length; i++)
            {
                bool one = i < bits.Length && bits[i] == '1';
                if (one && start < 0) start = i;
                if (!one && start >= 0) { float lo = a0 + start * 0.25f + 0.1f, hi = a0 + i * 0.25f - 0.1f; if (hi - lo >= minLen) o.Add((lo, hi)); start = -1; }
            }
            return o;
        }

        static Dictionary<string, Dictionary<string, string>> ReadWalls()
        {
            var txt = File.ReadAllText("Tools/blender/out/wall_ok.json"); var d = new Dictionary<string, Dictionary<string, string>>();
            foreach (Match m in Regex.Matches(txt, "\"(\\w+)\"\\s*:\\s*\\{([^}]*)\\}"))
            {
                var e = new Dictionary<string, string>();
                foreach (Match q in Regex.Matches(m.Groups[2].Value, "\"([SNWE])\"\\s*:\\s*\"([01]*)\"")) e[q.Groups[1].Value] = q.Groups[2].Value;
                d[m.Groups[1].Value] = e;
            }
            return d;
        }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep29] stop Play mode first";
            var mats = BuildMaterials(); AssetDatabase.SaveAssets();
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene) scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            foreach (var old in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => t != null && t.name == Root).Select(t => t.gameObject).ToList()) Object.DestroyImmediate(old);
            var reference = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Station_NeptuneInterior");
            if (reference == null) return "[ArtStep29] run Step 22 first (Station_NeptuneInterior missing)";

            var root = new GameObject(Root).transform; root.SetParent(reference.parent, false);
            root.localPosition = reference.localPosition; root.localRotation = reference.localRotation; root.localScale = reference.localScale;

            var walls = ReadWalls(); int panels = 0, props = 0;
            foreach (var kv in Rooms)
            {
                if (!walls.TryGetValue(kv.Key, out var edges)) continue;
                foreach (var ed in edges)
                {
                    EdgeFrame(ed.Key, out var n, out var yaw);
                    float a0 = ed.Key == "S" || ed.Key == "N" ? kv.Value.x : kv.Value.z;
                    foreach (var (lo, hi) in Runs(ed.Value, a0, 4f))
                    {
                        int count = Mathf.FloorToInt((hi - lo) / 4f); float start = (lo + hi) / 2f - count * 2f;
                        for (int i = 0; i < count; i++)
                        {
                            float a = start + 2f + i * 4f;
                            var wp = WallPoint(kv.Value, ed.Key, a, 0.06f); wp.y = Floor;
                            var go = Place(root, mats, "Walls/WallBand_Straight", wp + n * 2f, yaw);
                            if (go != null) { go.name = "Panel_" + kv.Key + "_" + ed.Key + "_" + i; panels++; }
                        }
                    }
                }
            }
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return "[ArtStep29] kit panels " + panels + " props " + props;
        }
    }
}
#endif
