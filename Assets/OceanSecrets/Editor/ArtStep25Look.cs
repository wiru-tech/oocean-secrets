#if UNITY_EDITOR
using System.IO;
using System.Linq;
using OceanSecrets.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace OceanSecrets.EditorTools
{
    /// <summary>Step 25: look pass. Light shafts under the surface, darker rusted wreck wood, softer interior frames and neon. Safe to run again.</summary>
    public static class ArtStep25Look
    {
        const string Station = "Assets/OceanSecrets/Materials/Station/";
        const string InteriorFbx = "Assets/OceanSecrets/Models/ResearchStation/ResearchStation_NeptuneInterior.fbx";

        [MenuItem("OceanSecrets/Art/Step 25 - Look pass (light shafts, wreck, interior)")]
        public static void Apply() { Debug.Log(Run()); }

        static Material Lit(string name, Color colour, float metallic, float smooth, Color emission)
        {
            string path = Station + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", colour); m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smooth);
            if (emission.maxColorComponent > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            EditorUtility.SetDirty(m);
            return m;
        }
        public static Material Frame() => Lit("Interior_Frame", new Color(0.26f, 0.29f, 0.33f), 0.2f, 0.35f, Color.black);
        public static Material Neon() => Lit("Interior_Neon", new Color(0.2f, 0.4f, 0.4f), 0f, 0.4f, new Color(0.3f, 1f, 1f) * 2.6f);

        static Texture2D RayTexture()
        {
            string path = "Assets/OceanSecrets/Textures/GodRay.png";
            if (!File.Exists(path))
            {
                int w = 64, h = 256; var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float u = (x + 0.5f) / w * 2f - 1f, v = y / (float)(h - 1);       // v = 0 bottom, 1 top
                        float a = Mathf.Exp(-u * u * 4.5f) * Mathf.Pow(v, 1.4f);
                        tex.SetPixel(x, y, new Color(1, 1, 1, a));
                    }
                File.WriteAllBytes(path, tex.EncodeToPNG());
                AssetDatabase.ImportAsset(path);
                var imp = (TextureImporter)AssetImporter.GetAtPath(path);
                imp.alphaIsTransparency = true; imp.wrapMode = TextureWrapMode.Clamp; imp.mipmapEnabled = false; imp.sRGBTexture = false; imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Material RayMaterial()
        {
            string path = "Assets/OceanSecrets/Materials/Environment/GodRay.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 2f);                         // transparent, additive
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.One); m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3100;
            m.SetTexture("_BaseMap", RayTexture()); m.SetColor("_BaseColor", new Color(0.55f, 0.95f, 1f) * 0.2f);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep25] stop Play mode first";
            string report = "";
            var scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();

            // ---- wreck wood: darker, wetter, more rust
            var wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/OceanSecrets/Materials/PBR/Wreck_WoodGrown.mat");
            if (wood != null) { wood.SetColor("_Tint", new Color(0.30f, 0.24f, 0.18f)); wood.SetFloat("_RustAmount", 0.6f); wood.SetFloat("_AlgaeHeight", 2.0f); wood.SetFloat("_BarnacleAmount", 0.4f); wood.SetFloat("_Smoothness", 0.1f); EditorUtility.SetDirty(wood); report += "wood ok; "; }

            // ---- interior frames and neon
            var imp = (ModelImporter)AssetImporter.GetAtPath(InteriorFbx);
            if (imp != null)
            {
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "MAT_IntHull"), Frame());
                imp.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), "MAT_Neon"), Neon());
                imp.SaveAndReimport(); report += "interior ok; ";
            }

            // ---- light shafts under the surface
            foreach (var old in all.Where(t => t.name == "OceanSecrets_GodRays").Select(t => t.gameObject).ToList()) Object.DestroyImmediate(old);
            var water = all.FirstOrDefault(t => t.name == "Ocean_WaterSurface");
            float top = water != null ? water.position.y : 40f;
            var sun = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
            Vector3 axis = sun != null ? sun.transform.forward : new Vector3(0.3f, -1f, 0.2f).normalized;
            if (axis.y > -0.3f) axis = new Vector3(axis.x, -0.6f, axis.z).normalized;
            float bottom = -4f, length = (top - bottom) / Mathf.Abs(axis.y);
            var root = new GameObject("OceanSecrets_GodRays");
            var mat = RayMaterial();
            var rng = new System.Random(5);
            for (int i = 0; i < 22; i++)
            {
                float x = (float)(rng.NextDouble() * 150 - 75), z = (float)(rng.NextDouble() * 170 - 100);
                var origin = new Vector3(x, top, z);
                var shaft = new GameObject("Shaft_" + i); shaft.transform.SetParent(root.transform, false);
                float width = 3f + (float)rng.NextDouble() * 5f;
                for (int c = 0; c < 2; c++)
                {
                    var q = new GameObject("Q" + c); q.transform.SetParent(shaft.transform, false);
                    q.transform.position = origin + axis * (length * 0.5f);
                    q.transform.rotation = Quaternion.LookRotation(Vector3.Cross(axis, c == 0 ? Vector3.right : Vector3.forward).normalized, -axis) * Quaternion.Euler(0, 0, 0);
                    var mf = q.AddComponent<MeshFilter>(); mf.sharedMesh = Quad(width, length);
                    var mr = q.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                }
            }
            root.AddComponent<GodRayShimmer>();
            report += "shafts 22 (top " + top.ToString("0.0") + "); ";
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return "[ArtStep25] " + report;
        }

        static Mesh Quad(float w, float h)
        {
            var m = new Mesh { name = "ShaftQuad" };
            m.vertices = new[] { new Vector3(-w / 2, -h / 2, 0), new Vector3(w / 2, -h / 2, 0), new Vector3(-w / 2, h / 2, 0), new Vector3(w / 2, h / 2, 0) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }
    }
}
#endif
