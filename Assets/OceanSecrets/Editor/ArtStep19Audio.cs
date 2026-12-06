#if UNITY_EDITOR
using System.IO;
using OceanSecrets.Audio;
using UnityEditor;
using UnityEngine;

namespace OceanSecrets.EditorTools
{
    /// <summary>Step 19: import settings for the sound files and the AudioLibrary asset (Resources). Safe to run again; keeps clips you replaced.</summary>
    public static class ArtStep19Audio
    {
        const string Root = "Assets/OceanSecrets/Audio";
        const string LibraryPath = "Assets/OceanSecrets/Resources/" + AudioLibrary.ResourceName + ".asset";

        [MenuItem("OceanSecrets/Art/Step 19 - Audio library")]
        public static void Apply() { Debug.Log(Run()); }

        public static string Run()
        {
            Directory.CreateDirectory("Assets/OceanSecrets/Resources");
            var library = AssetDatabase.LoadAssetAtPath<AudioLibrary>(LibraryPath);
            if (library == null) { library = ScriptableObject.CreateInstance<AudioLibrary>(); AssetDatabase.CreateAsset(library, LibraryPath); }

            int count = 0, missing = 0;
            foreach (var path in Directory.GetFiles(Root, "*.wav", SearchOption.AllDirectories))
            {
                string asset = path.Replace((char)92, '/');
                string id = Path.GetFileNameWithoutExtension(asset);
                bool isMusic = asset.Contains("/Music/");
                var importer = (AudioImporter)AssetImporter.GetAtPath(asset);
                if (importer != null)
                {
                    var settings = importer.defaultSampleSettings;
                    settings.loadType = isMusic ? AudioClipLoadType.Streaming : AudioClipLoadType.CompressedInMemory;
                    settings.compressionFormat = AudioCompressionFormat.Vorbis;
                    settings.quality = isMusic ? 0.6f : 0.7f;
                    importer.defaultSampleSettings = settings;
                    importer.forceToMono = true;
                    importer.loadInBackground = isMusic;
                    importer.SaveAndReimport();
                }
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(asset);
                if (clip == null) { missing++; continue; }
                var entry = library.entries.Find(e => e.id == id);
                if (entry == null) { entry = new AudioLibrary.Entry { id = id, volume = DefaultVolume(id, asset) }; library.entries.Add(entry); }
                if (entry.clip == null) entry.clip = clip;
                count++;
            }
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssets();
            return "[ArtStep19] audio library: " + count + " clips, missing " + missing;
        }

        static float DefaultVolume(string id, string path)
        {
            if (path.Contains("/Music/")) return 0.75f;
            if (path.Contains("/Ambient/")) return 0.6f;
            if (id.StartsWith("step_")) return 0.55f;
            if (id.EndsWith("_loop") || id == "machine_hum" || id == "shark_hum") return 0.6f;
            return 0.9f;
        }
    }
}
#endif
