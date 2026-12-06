#if UNITY_EDITOR
using System.Linq;
using OceanSecrets.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OceanSecrets.EditorTools
{
    /// <summary>Step 20: a guide beam over the research terminal. Safe to run again.</summary>
    public static class ArtStep20Terminal
    {
        [MenuItem("OceanSecrets/Art/Step 20 - Terminal guide beam")]
        public static void Apply() { Debug.Log(Run()); }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep20] stop Play mode first";
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene) scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);

            string path = "Assets/OceanSecrets/Materials/Beacon_Goal.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("OceanSecrets/Beacon")); AssetDatabase.CreateAsset(m, path); }
            m.shader = Shader.Find("OceanSecrets/Beacon");
            m.SetColor("_Color", new Color(0.4f, 1f, 0.55f));
            m.SetFloat("_Strength", 2.4f);
            m.renderQueue = 3000;
            EditorUtility.SetDirty(m);

            int n = 0;
            foreach (var t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<ResearchTerminal>(true)))
            {
                var b = t.GetComponent<TerminalBeacon>() ?? t.gameObject.AddComponent<TerminalBeacon>();
                b.material = m;
                EditorUtility.SetDirty(b); n++;
            }
            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "[ArtStep20] terminal beams added: " + n;
        }
    }
}
#endif
