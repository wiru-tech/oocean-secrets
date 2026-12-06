#if UNITY_EDITOR
using System.Linq;
using OceanSecrets.Environment;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OceanSecrets.EditorTools
{
    /// <summary>
    /// Art step 13, performance: texture size limit and sharper mipmaps, GPU instancing on the materials, the unusable
    /// GPU Resident Drawer switched off (Forward renderer) and distance culling for small scenery. Safe to run again.
    /// </summary>
    public static class ArtStep13Performance
    {
        const string Art = "Assets/OceanSecrets";
        const int MaxSize = 1024;
        const float MipBias = -0.5f;

        [MenuItem("OceanSecrets/Art/Step 13 - Performance")]
        public static void Apply() { Debug.Log(Run()); }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep13] stop Play mode first";
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene)
            {
                if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return "[ArtStep13] cancelled";
                scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            }

            int textures = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Art + "/Textures" }))
            {
                var importer = AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
                if (importer == null || !importer.mipmapEnabled) continue;
                bool compressed = importer.textureCompression != TextureImporterCompression.Uncompressed;
                if (importer.maxTextureSize <= MaxSize && Mathf.Approximately(importer.mipMapBias, MipBias) && compressed) continue;
                importer.maxTextureSize = Mathf.Min(importer.maxTextureSize, MaxSize);
                importer.mipMapBias = MipBias;
                if (!compressed) importer.textureCompression = TextureImporterCompression.Compressed;
                importer.SaveAndReimport();
                textures++;
            }

            int materials = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { Art + "/Materials" }))
            {
                var material = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(guid));
                if (material == null || material.enableInstancing) continue;
                material.enableInstancing = true;
                EditorUtility.SetDirty(material);
                materials++;
            }

            int pipelines = 0;
            var pipeline = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Assets/Settings/PC_Optimized_RPAsset.asset");
            if (pipeline == null) return "[ArtStep13] PC_Optimized_RPAsset not found";
            var settings = new SerializedObject(pipeline);
            var drawer = settings.FindProperty("m_GPUResidentDrawerMode");
            if (drawer != null && drawer.intValue != 0)
            {
                drawer.intValue = 0;
                settings.ApplyModifiedProperties();
                EditorUtility.SetDirty(pipeline);
                pipelines++;
            }

            var holder = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "OceanSecrets_DistanceCulling");
            if (holder == null) { holder = new GameObject("OceanSecrets_DistanceCulling"); SceneManager.MoveGameObjectToScene(holder, scene); }
            if (holder.GetComponent<DistanceCulling>() == null) holder.AddComponent<DistanceCulling>();

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            bool error = ShaderUtil.ShaderHasError(Shader.Find("OceanSecrets/Creature"));
            return "[ArtStep13] textures changed=" + textures + " materials instanced=" + materials + " pipelineChanged=" + pipelines + " shaderError=" + error;
        }
    }
}
#endif
