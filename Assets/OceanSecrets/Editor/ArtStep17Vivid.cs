#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace OceanSecrets.EditorTools
{
    /// <summary>Step 17: richer blue colour grade, a little more bloom, extra glowing coral and large rocks. Safe to run again.</summary>
    public static class ArtStep17Vivid
    {
        [MenuItem("OceanSecrets/Art/Step 17 - Vivid colour, glow coral, big rocks")]
        public static void Apply() { Debug.Log(Run()); }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep17] stop Play mode first";
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene) scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);

            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/OceanSecrets/Settings/Underwater_VolumeProfile.asset");
            string grade = "no profile";
            if (profile != null)
            {
                if (profile.TryGet(out ColorAdjustments ca))
                {
                    ca.saturation.Override(30f); ca.contrast.Override(16f); ca.postExposure.Override(0.3f);
                    ca.colorFilter.Override(new Color(0.66f, 0.92f, 1f));
                }
                if (profile.TryGet(out Bloom bloom)) { bloom.intensity.Override(0.6f); bloom.threshold.Override(0.9f); bloom.scatter.Override(0.7f); }
                EditorUtility.SetDirty(profile);
                grade = "ok";
            }

            var oldRoot = scene.GetRootGameObjects().Where(g => g.name == "OceanSecrets_Vivid_Extra").ToArray();
            foreach (var o in oldRoot) Object.DestroyImmediate(o);
            var root = new GameObject("OceanSecrets_Vivid_Extra");

            var all = scene.GetRootGameObjects().Where(g => g != root).SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).ToList();
            var glow = all.Where(r => r.sharedMaterial != null && r.sharedMaterial.HasProperty("_GlowColor") &&
                                      Mathf.Max(r.sharedMaterial.GetColor("_GlowColor").r, r.sharedMaterial.GetColor("_GlowColor").g, r.sharedMaterial.GetColor("_GlowColor").b) > 0.5f).ToList();
            var rocks = all.Where(r => r.sharedMaterial != null && r.sharedMaterial.name.StartsWith("Rock_Matte")).ToList();

            Random.InitState(17);
            int glowMade = 0, rocksMade = 0;
            Vector2[] glowAt = { new Vector2(-14, 32), new Vector2(14, 36), new Vector2(30, 14), new Vector2(34, -24), new Vector2(-30, -12), new Vector2(-24, -34), new Vector2(0, -52), new Vector2(-6, 56), new Vector2(60, 14), new Vector2(-60, 16), new Vector2(18, 60), new Vector2(-22, 70) };
            if (glow.Count > 0)
                foreach (var c in glowAt)
                    for (int i = 0; i < 7; i++)
                        if (Place(glow, root.transform, c + Random.insideUnitCircle * 10f, Random.Range(1f, 1.6f), "Glow_Extra_" + glowMade)) glowMade++;
            Vector2[] rockAt = { new Vector2(-30, 40), new Vector2(34, 36), new Vector2(46, -4), new Vector2(40, -36), new Vector2(-40, -24), new Vector2(-18, -46), new Vector2(20, -52), new Vector2(-34, 62), new Vector2(44, 70), new Vector2(66, 30) };
            if (rocks.Count > 0)
                foreach (var c in rockAt)
                    for (int i = 0; i < 3; i++)
                        if (Place(rocks, root.transform, c + Random.insideUnitCircle * 6f, Random.Range(2.2f, 3.8f), "Rock_Big_" + rocksMade)) rocksMade++;

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "[ArtStep17] grade=" + grade + " glowSources=" + glow.Count + " glowAdded=" + glowMade + " rockSources=" + rocks.Count + " rocksAdded=" + rocksMade;
        }

        static bool Place(System.Collections.Generic.List<Renderer> sources, Transform parent, Vector2 at, float scale, string name)
        {
            if (Mathf.Abs(at.x) < 26f && Mathf.Abs(at.y) < 26f) return false;     // not on the station
            if (Mathf.Abs(at.x) < 7f || Mathf.Abs(at.y) < 7f) return false;       // keep the sand routes open
            var hits = Physics.RaycastAll(new Vector3(at.x, 28f, at.y), Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).ToArray();
            if (hits.Length == 0 || !hits[0].collider.name.Contains("Terrain") || hits[0].normal.y < 0.85f) return false;
            var source = sources[Random.Range(0, sources.Count)];
            var copy = Object.Instantiate(source.gameObject, parent);
            copy.name = name;
            copy.transform.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f);
            copy.transform.localScale = source.transform.lossyScale * scale;
            var b = copy.GetComponent<Renderer>().bounds;
            copy.transform.position += new Vector3(at.x - b.center.x, hits[0].point.y - 0.15f - b.min.y, at.y - b.center.z);
            return true;
        }
    }
}
#endif
