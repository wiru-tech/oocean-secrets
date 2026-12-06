#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using OceanSecrets.Environment;

namespace OceanSecrets.EditorTools
{
    /// <summary>Step 28: colour grading and fog tuning so the underwater scene has colour contrast instead of one flat cyan. Safe to run again.</summary>
    public static class ArtStep28Atmosphere
    {
        [MenuItem("OceanSecrets/Art/Step 28 - Atmosphere grading")]
        public static void Apply() { Debug.Log(Run()); }

        static T Get<T>(VolumeProfile p) where T : VolumeComponent { return p.TryGet(out T c) ? c : p.Add<T>(true); }

        static void Grade(VolumeProfile p, float sat, float contrast, float exposure, Color filter, Color shadows, Color highlights, float vignette, float grain)
        {
            var ca = Get<ColorAdjustments>(p);
            ca.saturation.Override(sat); ca.contrast.Override(contrast); ca.postExposure.Override(exposure); ca.colorFilter.Override(filter);
            var smh = Get<ShadowsMidtonesHighlights>(p);
            smh.shadows.Override(new Vector4(shadows.r, shadows.g, shadows.b, 0f));
            smh.midtones.Override(new Vector4(1f, 1f, 1f, 0f));
            smh.highlights.Override(new Vector4(highlights.r, highlights.g, highlights.b, 0f));
            var v = Get<Vignette>(p); v.intensity.Override(vignette); v.smoothness.Override(0.6f);
            var fg = Get<FilmGrain>(p); fg.type.Override(FilmGrainLookup.Thin1); fg.intensity.Override(grain); fg.response.Override(0.8f);
            var b = Get<Bloom>(p); b.intensity.Override(0.5f); b.threshold.Override(1.0f); b.scatter.Override(0.65f);
            EditorUtility.SetDirty(p);
        }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep28] stop Play mode first";
            var uw = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/OceanSecrets/Settings/Underwater_VolumeProfile.asset");
            var dry = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/OceanSecrets/Settings/Dry_VolumeProfile.asset");
            if (uw == null || dry == null) return "[ArtStep28] volume profiles missing";
            // underwater: less saturated blue-green, teal shadows, slightly warm highlights (sun shafts), a touch of grain
            Grade(uw, -14f, 16f, 0.15f, new Color(0.96f, 1f, 1f), new Color(0.86f, 0.97f, 1.08f), new Color(1.08f, 1.02f, 0.9f), 0.30f, 0.12f);
            // dry interior: neutral, crisp, slight warm highlights
            Grade(dry, -2f, 8f, 0.5f, Color.white, new Color(0.94f, 0.98f, 1.04f), new Color(1.04f, 1.01f, 0.95f), 0.22f, 0.06f);
            var wood = AssetDatabase.LoadAssetAtPath<Material>("Assets/OceanSecrets/Materials/PBR/Wreck_WoodGrown.mat");
            if (wood != null) { wood.SetColor("_Tint", new Color(0.46f, 0.37f, 0.28f)); EditorUtility.SetDirty(wood); }
            AssetDatabase.SaveAssets();

            var scene = EditorSceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene) scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            var c = Object.FindFirstObjectByType<UnderwaterAtmosphereController>();
            if (c == null) return "[ArtStep28] atmosphere controller not found";
            c.shallowFogColor = new Color(0.13f, 0.43f, 0.50f);
            c.deepFogColor = new Color(0.02f, 0.15f, 0.25f);
            c.underwaterAmbientScale = 1.0f;
            c.sunIntensityShallow = 2.0f;
            c.ApplyUnderwaterDefaults();
            EditorUtility.SetDirty(c);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            return "[ArtStep28] grading and fog tuned";
        }
    }
}
#endif
