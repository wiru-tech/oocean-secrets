#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace OceanSecrets.EditorTools
{
    /// <summary>
    /// Step 30: fixes found while playing: black door frames, glowing extinguishers, no collision on the lab specimen tanks,
    /// and removal of the dark kit wall panels / props (they rendered almost black next to the light interior). Safe to run again.
    /// </summary>
    public static class ArtStep30Fixes
    {
        [MenuItem("OceanSecrets/Art/Step 30 - Play-test fixes")]
        public static void Apply() { Debug.Log(Run()); }

        static Material Mat(string name, Color c, float metal, float smooth)
        {
            string path = "Assets/OceanSecrets/Materials/Station/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", metal); m.SetFloat("_Smoothness", smooth);
            m.DisableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black);
            EditorUtility.SetDirty(m);
            return m;
        }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep30] stop Play mode first";
            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene) scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => t != null).ToList();
            string report = "";

            // 1. dark kit panels and props out
            foreach (var k in all.Where(t => t.name == "Station_NeptuneKit").Select(t => t.gameObject).ToList()) Object.DestroyImmediate(k);
            all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => t != null).ToList();
            report += "kit removed; ";

            // 2. lighter frames (interior ribs/posts and door frames were nearly black)
            var frame = ArtStep25Look.Frame();
            frame.SetColor("_BaseColor", new Color(0.56f, 0.61f, 0.66f)); frame.SetFloat("_Metallic", 0.05f); frame.SetFloat("_Smoothness", 0.35f); EditorUtility.SetDirty(frame);
            var doorFrame = Mat("Door_Frame_Light", new Color(0.52f, 0.57f, 0.62f), 0.1f, 0.4f);
            int doors = 0;
            foreach (var d in all.Where(t => t.name.StartsWith("Door_") && t.GetComponent<MeshRenderer>() != null).Select(t => t.GetComponent<MeshRenderer>()))
            {
                var ms = d.sharedMaterials; bool ch = false;
                for (int i = 0; i < ms.Length; i++) if (ms[i] != null && ms[i].name == "Dark_Steel") { ms[i] = doorFrame; ch = true; }
                if (ch) { d.sharedMaterials = ms; doors++; }
            }
            foreach (var d in all.Where(t => t.name.StartsWith("Wall_Int_") && t.GetComponent<MeshRenderer>() != null).Select(t => t.GetComponent<MeshRenderer>()))
            {
                var ms = d.sharedMaterials; bool ch = false;
                for (int i = 0; i < ms.Length; i++) if (ms[i] != null && ms[i].name == "Dark_Steel") { ms[i] = doorFrame; ch = true; }
                if (ch) { d.sharedMaterials = ms; doors++; }
            }
            report += "door frames " + doors + "; ";

            // 3. extinguishers and other red hub items: matte red paint, not an 8x emissive
            var red = Mat("Paint_Red_Matte", new Color(0.72f, 0.07f, 0.05f), 0f, 0.45f);
            int reds = 0;
            var ctrl = all.FirstOrDefault(t => t.name == "Station_NeptuneControl");
            if (ctrl != null)
                foreach (var r in ctrl.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var ms = r.sharedMaterials; bool ch = false;
                    for (int i = 0; i < ms.Length; i++) if (ms[i] != null && ms[i].name == "Emissive_Red_Warning") { ms[i] = red; ch = true; }
                    if (ch) { r.sharedMaterials = ms; reds++; }
                }
            report += "red items " + reds + "; ";

            // 4. specimen tanks in the lab need collision
            var interior = all.FirstOrDefault(t => t.name == "Station_NeptuneInterior");
            if (interior != null)
            {
                foreach (var o in interior.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("Col_Tank")).Select(t => t.gameObject).ToList()) Object.DestroyImmediate(o);
                int n = 0;
                foreach (var p in new[] { new Vector2(-13.1f, 3.85f), new Vector2(-13.1f, -4.4f) })
                {
                    var go = new GameObject("Col_Tank_" + (n++)); go.transform.SetParent(interior, false);
                    go.transform.localPosition = new Vector3(p.x, 0.5f + 1.25f, p.y);
                    var c = go.AddComponent<CapsuleCollider>(); c.direction = 1; c.radius = 0.95f; c.height = 2.5f;
                }
                report += "tank colliders 2; ";
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return "[ArtStep30] " + report;
        }
    }
}
#endif
