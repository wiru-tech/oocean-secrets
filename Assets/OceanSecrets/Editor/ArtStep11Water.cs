#if UNITY_EDITOR
using System.Linq;
using OceanSecrets.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OceanSecrets.EditorTools
{
    /// <summary>Art steps 11 and 12: the diver's bubble trail, depth fog by height and god rays. Safe to run again.</summary>
    public static class ArtStep11Water
    {
        [MenuItem("OceanSecrets/Art/Step 11-12 - Bubbles, god rays, depth fog")]
        public static void Apply() { Debug.Log(Run()); }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep11] stop Play mode first";
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "[ArtStep11] cancelled";
                scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            }
            var atmosphere = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<UnderwaterAtmosphereController>(true)).FirstOrDefault();
            if (atmosphere == null) return "[ArtStep11] atmosphere controller not found in " + scene.path;

            var bubble = ArtStep1Textures.MaterialAt("Bubble", "OceanSecrets/Bubble");
            var depth = ArtStep1Textures.MaterialAt("DepthFx", "OceanSecrets/DepthFx");
            depth.SetColor("_Teal", new Color(0.1f, 0.58f, 0.66f));
            depth.SetColor("_Deep", new Color(0.022f, 0.19f, 0.33f));
            depth.SetFloat("_Density", 0.026f);
            depth.SetFloat("_Clear", 6f);
            depth.SetFloat("_MaxAmount", 0.72f);
            depth.SetColor("_RayColor", new Color(0.45f, 0.85f, 0.9f));
            depth.SetFloat("_RayStrength", 0.34f);

            depth.SetFloat("_WaterY", atmosphere.waterLevel);

            // the sea surface is see-through and covers the horizon: draw it before the fog and rays, not after them
            var surface = AssetDatabase.LoadAssetAtPath<Material>("Assets/OceanSecrets/Materials/Environment/Water_Surface.mat");
            if (surface == null) return "[ArtStep11] water surface material not found";
            surface.renderQueue = 2850;
            EditorUtility.SetDirty(surface);

            var trail = Holder<BubbleTrail>(scene, "OceanSecrets_BubbleTrail");
            trail.material = bubble;
            var fx = Holder<UnderwaterDepthFx>(scene, "OceanSecrets_DepthFx");
            fx.material = depth;
            fx.atmosphere = atmosphere;
            EditorUtility.SetDirty(trail);
            EditorUtility.SetDirty(fx);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            bool error = ShaderUtil.ShaderHasError(bubble.shader) || ShaderUtil.ShaderHasError(depth.shader);
            return "[ArtStep11] bubble trail and depth fx added, shaderError=" + error;
        }

        static T Holder<T>(Scene scene, string name) where T : Component
        {
            var holder = scene.GetRootGameObjects().FirstOrDefault(g => g.name == name);
            if (holder == null) { holder = new GameObject(name); SceneManager.MoveGameObjectToScene(holder, scene); }
            var component = holder.GetComponent<T>();
            return component != null ? component : holder.AddComponent<T>();
        }
    }
}
#endif
