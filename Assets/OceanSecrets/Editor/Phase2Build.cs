#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace OceanSecrets.EditorTools
{
    /// <summary>
    /// Windows x86-64 build helper (Phase 2). Builds splash, main menu and gameplay; Showcase/MainScene are never touched.
    /// Menu: OceanSecrets/Build/...   Scripted: Phase2Build.Build(outputFolder, development).
    /// Results are written to Builds/_last_build_result.txt so asynchronous (delayCall) builds can be checked from outside the Editor.
    /// </summary>
    public static class Phase2Build
    {
        public const string GameplayScene = "Assets/OceanSecrets/Scenes/OceanSecrets_Gameplay.unity";
        /// <summary>Scenes in a build, in launch order.</summary>
        static readonly string[] BuildScenes = { "Assets/OceanSecrets/Scenes/OceanSecrets_Splash.unity", "Assets/OceanSecrets/Scenes/OceanSecrets_MainMenu.unity", GameplayScene };
        public const string ReleaseDir = "Builds/Windows/OceanSecrets_Phase2";

        [MenuItem("OceanSecrets/Build/Windows Release (Phase 2)")]
        public static void BuildRelease() { Build(ReleaseDir, false); }

        [MenuItem("OceanSecrets/Build/Windows Development (profiling)")]
        public static void BuildDev() { Build("Builds/Windows/OceanSecrets_Phase2_Dev", true); }

        /// <summary>Sets the Build Settings to the splash, main menu and gameplay scenes.</summary>
        public static void ApplyBuildSettings()
        {
            EditorBuildSettings.scenes = System.Array.ConvertAll(BuildScenes, path => new EditorBuildSettingsScene(path, true));
        }

        public static string Build(string outDir, bool development)
        {
            ApplyBuildSettings();
            Directory.CreateDirectory(outDir);
            var opts = new BuildPlayerOptions
            {
                scenes = BuildScenes,
                locationPathName = outDir + "/OceanSecrets.exe",
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                options = development ? (BuildOptions.Development | BuildOptions.ConnectWithProfiler) : BuildOptions.None
            };
            if (development) opts.options = BuildOptions.Development;   // no auto-connect: the benchmark writes its own CSV
            var report = BuildPipeline.BuildPlayer(opts);
            var s = report.summary;
            string text = "result=" + s.result + " platform=" + s.platform + " output=" + s.outputPath + " size=" + (s.totalSize / (1024 * 1024)) + "MB time=" + s.totalTime +
                          " errors=" + s.totalErrors + " warnings=" + s.totalWarnings + " development=" + development;
            foreach (var step in report.steps)
                foreach (var m in step.messages)
                    if (m.type == LogType.Error || m.type == LogType.Exception || m.type == LogType.Warning) text += "\n" + m.type + ": " + m.content;
            Directory.CreateDirectory("Builds");
            File.WriteAllText("Builds/_last_build_result.txt", text);
            Debug.Log("[Phase2Build] " + text.Split('\n')[0]);
            return text;
        }

        /// <summary>Entry point for delayed builds started from the MCP/command line without blocking the caller.</summary>
        public static void BuildLater(string outDir, bool development)
        {
            EditorApplication.delayCall += () => Build(outDir, development);
        }
    }
}
#endif
