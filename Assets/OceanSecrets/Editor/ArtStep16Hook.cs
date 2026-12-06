#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using OceanSecrets.Gameplay;
using OceanSecrets.MarineLife;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OceanSecrets.EditorTools
{
    /// <summary>Step 16: light shafts over collectables, a fuller sea (more fish, sharks, kelp). Safe to run again.</summary>
    public static class ArtStep16Hook
    {
        [MenuItem("OceanSecrets/Art/Step 16 - Beacons, more life, more kelp")]
        public static void Apply() { Debug.Log(Run()); }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep16] stop Play mode first";
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene) scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);

            // 1. light shafts
            var sample = BeaconMaterial("Beacon_Sample", new Color(0.3f, 0.85f, 1f));
            var part = BeaconMaterial("Beacon_Part", new Color(1f, 0.6f, 0.2f));
            int beacons = 0;
            foreach (var pickup in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<CollectiblePickup>(true)))
            {
                var b = pickup.GetComponent<ItemBeacon>() ?? pickup.gameObject.AddComponent<ItemBeacon>();
                b.radius = 0.5f; b.height = 10f;
                b.material = pickup.Item.category == ItemCategory.RepairPart ? part : sample;
                EditorUtility.SetDirty(b); beacons++;
            }

            // 2. fuller sea
            int fish = 0;
            foreach (var m in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<FishManager>(true)))
            {
                m.schools = 7; m.fishPerSchool = 40; m.largeFish = 16; m.sharks = 4; m.turtles = 4;
                EditorUtility.SetDirty(m); fish++;
            }

            // 3. more, taller kelp along the routes the diver takes
            var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "OceanSecrets_Kelp_Extra");
            if (root != null) Object.DestroyImmediate(root);
            root = new GameObject("OceanSecrets_Kelp_Extra");
            var kelp = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true))
                .Where(r => r.transform.root != root.transform && r.sharedMaterial != null && r.sharedMaterial.name.Contains("Kelp")).ToList();
            int made = 0;
            if (kelp.Count > 0)
            {
                Random.InitState(16);
                Vector2[] centres = { new Vector2(-14, 32), new Vector2(14, 36), new Vector2(30, 14), new Vector2(34, -24), new Vector2(-30, -12), new Vector2(-24, -34), new Vector2(0, -48), new Vector2(-6, 58), new Vector2(60, 12), new Vector2(-60, 14) };
                foreach (var c in centres)
                    for (int i = 0; i < 9; i++)
                    {
                        var at = c + Random.insideUnitCircle * 9f;
                        if (!Ground(at, out float y)) continue;
                        var source = kelp[Random.Range(0, kelp.Count)];
                        var copy = Object.Instantiate(source.gameObject, root.transform);
                        copy.name = "Kelp_Extra_" + made;
                        copy.transform.rotation = Quaternion.Euler(0f, Random.value * 360f, 0f);
                        float s = Random.Range(1.2f, 2f);
                        copy.transform.localScale = source.transform.lossyScale * s;
                        var r = copy.GetComponent<Renderer>();
                        var b = r.bounds;
                        copy.transform.position += new Vector3(at.x - b.center.x, y - 0.1f - b.min.y, at.y - b.center.z);
                        made++;
                    }
            }

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            bool error = ShaderUtil.ShaderHasError(sample.shader);
            return "[ArtStep16] beacons=" + beacons + " fishManagers=" + fish + " kelpSources=" + kelp.Count + " kelpAdded=" + made + " shaderError=" + error;
        }

        static bool Ground(Vector2 at, out float y)
        {
            y = 0f;
            if (Mathf.Abs(at.x) < 24f && Mathf.Abs(at.y) < 24f) return false;
            var hits = Physics.RaycastAll(new Vector3(at.x, 28f, at.y), Vector3.down, 80f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance).ToArray();
            if (hits.Length == 0 || !hits[0].collider.name.Contains("Terrain") || hits[0].normal.y < 0.8f) return false;
            y = hits[0].point.y;
            return true;
        }

        static Material BeaconMaterial(string name, Color colour)
        {
            string path = "Assets/OceanSecrets/Materials/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("OceanSecrets/Beacon")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("OceanSecrets/Beacon");
            m.SetColor("_Color", colour);
            m.SetFloat("_Strength", 1.9f);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
#endif
