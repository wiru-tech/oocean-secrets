using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace OceanSecrets.Gameplay
{
    /// <summary>
    /// DEV ONLY benchmark runner (Phase 2). Works in the Editor and in standalone (Development) builds.
    ///   Editor : Temp/ocean_playtest.flag = "bench:&lt;tag&gt;[:key=value;key=value]"
    ///   Player : command line  -oceanbench &lt;tag&gt; [-benchopts "key=value;key=value"] [-benchout &lt;dir&gt;]
    /// Teleports the player to fixed benchmark locations (existing scene markers), samples frame time and profiler counters
    /// (warm-up excluded) and writes CSV + log + screenshots. Optional key=value tokens apply TEMPORARY runtime overrides
    /// (cloned URP asset / quality settings) so single settings can be A/B tested without touching project assets.
    /// Nothing in here ships in gameplay: it only starts when the flag/argument is present.
    /// </summary>
    public class Phase2Bench : MonoBehaviour
    {
        const string EditorFlag = "Temp/ocean_playtest.flag";
        string tag, optsRaw, outDir;
        readonly Dictionary<string, string> opts = new Dictionary<string, string>();
        readonly StringBuilder log = new StringBuilder();
        readonly StringBuilder frames = new StringBuilder();
        readonly StringBuilder summary = new StringBuilder();
        int errors;

        PlayerController p; CharacterController cc; ThirdPersonCamera cam; AirlockController ac;

        struct Loc { public string name; public bool diver; public bool swim; public Vector3 pos; public float yaw, pitch; public bool flood; }
        static readonly Loc[] Locs =
        {
            new Loc { name = "1_StationInterior", diver = false, swim = false, pos = new Vector3(0f, 0.57f, -6.0f), yaw = 0f, pitch = 10f },
            new Loc { name = "2_AirlockClosed", diver = false, swim = false, pos = new Vector3(0f, 0.57f, -15.8f), yaw = 180f, pitch = 10f },
            new Loc { name = "3_AirlockFlooding", diver = true, swim = false, pos = new Vector3(0f, 0.57f, -15.8f), yaw = 180f, pitch = 10f, flood = true },
            new Loc { name = "4_OpenOceanStation", diver = true, swim = true, pos = new Vector3(0f, 0.3f, -26.0f), yaw = 0f, pitch = 10f },
            new Loc { name = "5_CoralReef", diver = true, swim = true, pos = new Vector3(-7.3f, 2.5f, 78.7f), yaw = 0f, pitch = 10f },
            new Loc { name = "6_Cave", diver = true, swim = true, pos = new Vector3(-98f, 16.8f, 24f), yaw = 0f, pitch = 10f },
            new Loc { name = "7_Shipwreck", diver = true, swim = true, pos = new Vector3(78.8f, -0.2f, 1.8f), yaw = 90f, pitch = 10f },
            new Loc { name = "8_Industrial", diver = true, swim = true, pos = new Vector3(0f, 0.1f, -72f), yaw = 180f, pitch = 10f },
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            string t = null, o = "", od = null;
#if UNITY_EDITOR
            if (File.Exists(EditorFlag))
            {
                string f = File.ReadAllText(EditorFlag).Trim();
                if (f.StartsWith("bench:"))
                {
                    var parts = f.Substring(6).Split(new[] { ':' }, 2);
                    t = parts[0]; if (parts.Length > 1) o = parts[1];
                    od = "Docs/Phase_2_Performance/raw";
                }
            }
#endif
            var args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-oceanbench") t = args[i + 1];
                else if (args[i] == "-benchopts") o = args[i + 1];
                else if (args[i] == "-benchout") od = args[i + 1];
            }
            if (t == null) return;
            if (od == null) od = Path.Combine(Application.dataPath, "..", "BenchOutput");
            var go = new GameObject("Phase2Bench");
            DontDestroyOnLoad(go);
            var b = go.AddComponent<Phase2Bench>(); b.tag_ = t; b.optsRaw = o; b.outDir = od;
        }
        string tag_ { set { tag = value; } }

        void OnEnable() { Application.logMessageReceived += OnLog; }
        void OnDisable() { Application.logMessageReceived -= OnLog; }
        void OnLog(string c, string s, LogType t) { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) { errors++; log.AppendLine("CONSOLE " + t + ": " + c); } }

        float F(string k, float d) { return opts.TryGetValue(k, out var v) && float.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var r) ? r : d; }
        bool Has(string k) { return opts.ContainsKey(k); }

        // ----------------------------------------------------------------- temporary runtime overrides
        UniversalRenderPipelineAsset origRp, cloneRp;
        readonly List<Action> restore = new List<Action>();

        void ApplyOverrides()
        {
            foreach (var tok in optsRaw.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = tok.Split('=');
                opts[kv[0].Trim()] = kv.Length > 1 ? kv[1].Trim() : "1";
            }
            if (Has("quality"))
            {
                int prevQ = QualitySettings.GetQualityLevel();
                QualitySettings.SetQualityLevel((int)F("quality", prevQ), true);
                restore.Add(() => QualitySettings.SetQualityLevel(prevQ, true));
                log.AppendLine("quality level -> " + QualitySettings.names[QualitySettings.GetQualityLevel()]);
            }
            if (Has("rp"))
            {
                var variant = Resources.Load<UniversalRenderPipelineAsset>(opts["rp"]);
                if (variant == null) log.AppendLine("WARNING: RP variant '" + opts["rp"] + "' not found in Resources");
                else { var prevRp = QualitySettings.renderPipeline; QualitySettings.renderPipeline = variant; restore.Add(() => QualitySettings.renderPipeline = prevRp); log.AppendLine("render pipeline asset -> " + variant.name); }
            }
            origRp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            bool needRp = false;
            foreach (var k in new[] { "shadowDistance", "cascades", "shadowRes", "softShadows", "addlShadows", "mainShadows", "opaqueTex", "depthTex", "ssao", "renderScale", "hdr", "msaa", "srpBatcher", "addlLights", "addlLimit" }) if (Has(k)) needRp = true;
            if (needRp && origRp != null)
            {
                cloneRp = Instantiate(origRp);
                var prevQ = QualitySettings.renderPipeline;
                QualitySettings.renderPipeline = cloneRp;
                restore.Add(() => QualitySettings.renderPipeline = prevQ);
                if (Has("shadowDistance")) cloneRp.shadowDistance = F("shadowDistance", 50f);
                if (Has("cascades")) cloneRp.shadowCascadeCount = (int)F("cascades", 4);
                if (Has("shadowRes")) cloneRp.mainLightShadowmapResolution = (int)F("shadowRes", 2048);
                if (Has("opaqueTex")) cloneRp.supportsCameraOpaqueTexture = F("opaqueTex", 1) > 0;
                if (Has("depthTex")) cloneRp.supportsCameraDepthTexture = F("depthTex", 1) > 0;
                if (Has("renderScale")) cloneRp.renderScale = F("renderScale", 1f);
                if (Has("hdr")) cloneRp.supportsHDR = F("hdr", 1) > 0;
                if (Has("msaa")) cloneRp.msaaSampleCount = (int)F("msaa", 1);
                if (Has("srpBatcher")) cloneRp.useSRPBatcher = F("srpBatcher", 1) > 0;
                if (Has("addlLimit")) cloneRp.maxAdditionalLightsCount = (int)F("addlLimit", 4);
            }
            if (Has("ssao") || Has("addlShadows"))
            {
                // renderer features are on the shared renderer asset: toggled at runtime and restored afterwards
                var rd = Resources_FindRendererData();
                if (rd != null && Has("ssao"))
                    foreach (var f in rd.rendererFeatures) if (f != null && f.name.Contains("Ambient")) { bool was = f.isActive; f.SetActive(F("ssao", 1) > 0); restore.Add(() => f.SetActive(was)); }
            }
            if (Has("aniso")) { var was = QualitySettings.anisotropicFiltering; QualitySettings.anisotropicFiltering = (AnisotropicFiltering)(int)F("aniso", 2); restore.Add(() => QualitySettings.anisotropicFiltering = was); }
            if (Has("lodBias")) { var was = QualitySettings.lodBias; QualitySettings.lodBias = F("lodBias", 2f); restore.Add(() => QualitySettings.lodBias = was); }
            if (Has("pixelLights")) { var was = QualitySettings.pixelLightCount; QualitySettings.pixelLightCount = (int)F("pixelLights", 2); restore.Add(() => QualitySettings.pixelLightCount = was); }
            if (Has("lightsOff"))
            {
                // disable all point lights (bottleneck isolation only)
                string grp = opts["lightsOff"];
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                {
                    if (l.type != LightType.Point || !l.enabled) continue;
                    if (grp != "1" && (l.transform.parent == null || l.transform.parent.name.IndexOf(grp, StringComparison.OrdinalIgnoreCase) < 0)) continue;
                    var ll = l; ll.enabled = false; restore.Add(() => ll.enabled = true);
                }
            }
            if (Has("shadowCastersOff"))
            {
                foreach (var r in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                    if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) { var rr = r; var m = rr.shadowCastingMode; rr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; restore.Add(() => rr.shadowCastingMode = m); }
            }
            if (Has("terrainColliderOff"))
            {
                foreach (var c in FindObjectsByType<MeshCollider>(FindObjectsSortMode.None)) if (c.name.StartsWith("COL_Terrain") || c.name == "Terrain_Ocean") { var cc2 = c; cc2.enabled = false; restore.Add(() => cc2.enabled = true); }
            }
            log.AppendLine("overrides: " + (optsRaw.Length == 0 ? "(none)" : optsRaw));
        }

        UniversalRendererData Resources_FindRendererData()
        {
            var asset = origRp;
            if (asset == null) return null;
#if UNITY_EDITOR
            // the renderer data asset is only reachable by asset path in the Editor
            var guids = UnityEditor.AssetDatabase.FindAssets("t:UniversalRendererData PC_Renderer");
            if (guids.Length > 0) return UnityEditor.AssetDatabase.LoadAssetAtPath<UniversalRendererData>(UnityEditor.AssetDatabase.GUIDToAssetPath(guids[0]));
#endif
            return null;
        }

        // ----------------------------------------------------------------- profiler counters
        struct Rec { public string name; public ProfilerRecorder rec; public bool bytes; public double scale; public List<double> v; }
        readonly List<Rec> recs = new List<Rec>();
        void AddRec(ProfilerCategory cat, string name, double scale = 1.0)
        {
            var r = ProfilerRecorder.StartNew(cat, name, 1);
            recs.Add(new Rec { name = name, rec = r, scale = scale, v = new List<double>() });
        }

        void StartRecorders()
        {
            AddRec(ProfilerCategory.Render, "Draw Calls Count");
            AddRec(ProfilerCategory.Render, "SetPass Calls Count");
            AddRec(ProfilerCategory.Render, "Batches Count");
            AddRec(ProfilerCategory.Render, "Triangles Count");
            AddRec(ProfilerCategory.Render, "Vertices Count");
            AddRec(ProfilerCategory.Render, "Shadow Casters Count");
            AddRec(ProfilerCategory.Memory, "Total Used Memory", 1.0 / (1024 * 1024));
            AddRec(ProfilerCategory.Memory, "System Used Memory", 1.0 / (1024 * 1024));
            AddRec(ProfilerCategory.Memory, "GC Used Memory", 1.0 / (1024 * 1024));
            AddRec(ProfilerCategory.Memory, "GC Reserved Memory", 1.0 / (1024 * 1024));
            AddRec(ProfilerCategory.Memory, "Gfx Used Memory", 1.0 / (1024 * 1024));
            AddRec(ProfilerCategory.Memory, "Texture Memory", 1.0 / (1024 * 1024));
            AddRec(ProfilerCategory.Memory, "Mesh Memory", 1.0 / (1024 * 1024));
            AddRec(ProfilerCategory.Memory, "GC Allocated In Frame", 1.0 / 1024);   // KB
            AddRec(ProfilerCategory.Memory, "GC Allocation In Frame Count");
            AddRec(ProfilerCategory.Physics, "Physics.Simulate", 1e-6);              // ms
            AddRec(ProfilerCategory.Internal, "Main Thread", 1e-6);                  // ms
        }

        // ----------------------------------------------------------------- run
        IEnumerator Start()
        {
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1;
            yield return new WaitForSecondsRealtime(2f);
            p = FindFirstObjectByType<PlayerController>(); cam = FindFirstObjectByType<ThirdPersonCamera>(); ac = FindFirstObjectByType<AirlockController>();
            if (p == null || cam == null || ac == null) { log.AppendLine("SETUP FAILED: player/camera/airlock missing"); Finish(); yield break; }
            cc = p.GetComponent<CharacterController>();
            try { ApplyOverrides(); } catch (Exception e) { log.AppendLine("override error: " + e.Message); }
            StartRecorders();

            log.AppendLine("tag=" + tag + " unity=" + Application.unityVersion + " platform=" + Application.platform + " editor=" + Application.isEditor + " devBuild=" + Debug.isDebugBuild);
            log.AppendLine("gpu=" + SystemInfo.graphicsDeviceName + " api=" + SystemInfo.graphicsDeviceType + " vram=" + SystemInfo.graphicsMemorySize + "MB ram=" + SystemInfo.systemMemorySize + "MB cpu=" + SystemInfo.processorType + " cores=" + SystemInfo.processorCount);
            log.AppendLine("resolution=" + Screen.width + "x" + Screen.height + " fullscreen=" + Screen.fullScreenMode + " quality=" + QualitySettings.names[QualitySettings.GetQualityLevel()] + " rp=" + (GraphicsSettings.currentRenderPipeline != null ? GraphicsSettings.currentRenderPipeline.name : "none"));
            log.AppendLine("frameTimingManagerEnabled=" + FrameTimingManager.IsFeatureEnabled());
            var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (rp != null)
                log.AppendLine("urp: shadowDistance=" + rp.shadowDistance + " cascades=" + rp.shadowCascadeCount + " shadowRes=" + rp.mainLightShadowmapResolution + " opaqueTex=" + rp.supportsCameraOpaqueTexture + " depthTex=" + rp.supportsCameraDepthTexture + " msaa=" + rp.msaaSampleCount + " renderScale=" + rp.renderScale + " hdr=" + rp.supportsHDR + " softShadows=" + rp.supportsSoftShadows + " srpBatcher=" + rp.useSRPBatcher + " maxAddl=" + rp.maxAdditionalLightsCount);
            log.AppendLine("quality: aniso=" + QualitySettings.anisotropicFiltering + " lodBias=" + QualitySettings.lodBias + " pixelLights=" + QualitySettings.pixelLightCount + " vsync=" + QualitySettings.vSyncCount);

            frames.AppendLine("location,frame,ms,mainThreadMs,cpuMainFT,cpuRenderFT,gpuFT");
            summary.AppendLine("location,frames,avgFps,medianFps,low1pctFps,avgMs,medianMs,p99Ms,maxMs,cpuMainFT_ms,cpuRenderFT_ms,gpuFT_ms," + RecHeader() + ",camPos,camFwd");

            float warm = F("warm", 4f), sample = F("sample", 10f);
            HashSet<int> only = null;
            if (opts.TryGetValue("loc", out var ls)) { only = new HashSet<int>(); foreach (var s in ls.Split(',')) if (int.TryParse(s, out var n)) only.Add(n); }

            // suit up once in the (dry) chamber; the appearance switch is the same call the suit station uses
            int idx = 0;
            foreach (var L in Locs)
            {
                idx++;
                if (only != null && !only.Contains(idx)) continue;
                yield return RunLocation(L, warm, sample);
            }
            // restore: drain if flooded, return to Scientist in the station
            if (ac.Fill > 0.01f || ac.State != AirlockState.DryReady) { yield return ResetAirlock(); }
            Finish();
        }

        IEnumerator ResetAirlock()
        {
            string m;
            float t = 0f;
            while (t < 25f && !(ac.State == AirlockState.DryReady && ac.Fill < 0.001f))
            {
                if (ac.State == AirlockState.WetReady) ac.RequestFloodOrDrain(out m);
                else if (ac.State == AirlockState.OuterDoorOpen) ac.RequestOuter(out m);
                else if (ac.State == AirlockState.InnerDoorOpen) ac.RequestInner(out m);
                t += 0.5f; yield return new WaitForSecondsRealtime(0.5f);
            }
        }

        void Tp(Vector3 v) { cc.enabled = false; p.transform.position = v; cc.enabled = true; }

        float GroundAt(Vector3 pos)
        {
            float best = float.NegativeInfinity;
            foreach (var h in Physics.RaycastAll(new Vector3(pos.x, 60f, pos.z), Vector3.down, 120f, ~0, QueryTriggerInteraction.Ignore))
                if (!h.collider.transform.IsChildOf(p.transform) && h.point.y > best && h.point.y < pos.y + 1f) best = h.point.y;
            return best;
        }

        IEnumerator RunLocation(Loc L, float warm, float sample)
        {
            string m;
            // appearance
            if (L.diver) p.TrySetAppearance(PlayerMode.Diver, out m);
            else if (p.Movement == MovementMode.Walking) p.TrySetAppearance(PlayerMode.Lab, out m);
            else { p.Input.TestPressToggle(); yield return new WaitForSecondsRealtime(0.6f); p.TrySetAppearance(PlayerMode.Lab, out m); }
            // leaving the water-based previous location: make sure we are not mid-airlock
            Vector3 pos = L.pos;
            if (L.swim) { float g = GroundAt(pos); if (!float.IsNegativeInfinity(g)) pos.y = g + 0.1f; }
            Tp(pos);
            yield return new WaitForSecondsRealtime(0.6f);
            if (L.swim && p.Movement == MovementMode.Walking) { p.Input.TestPressToggle(); yield return new WaitForSecondsRealtime(2.0f); }
            else if (!L.swim && p.Movement == MovementMode.Swimming) { p.Input.TestPressToggle(); yield return new WaitForSecondsRealtime(0.8f); }
            cam.Yaw = L.yaw; cam.Pitch = L.pitch;

            // warm-up (shader compilation / streaming excluded from the sample window)
            float tt = 0f; while (tt < warm) { cam.Yaw = L.yaw; cam.Pitch = L.pitch; tt += Time.unscaledDeltaTime; yield return null; }
            foreach (var r in recs) r.v.Clear();
            var ms = new List<float>(4096);
            var cpuMain = new List<float>(); var cpuRender = new List<float>(); var gpu = new List<float>();
            int gcBefore = GC.CollectionCount(0);
            double t0 = Time.realtimeSinceStartupAsDouble;
            bool floodRequested = false;
            string startState = p.Mode + "/" + p.Movement + "/" + p.Environment;
            int f = 0;
            var ft = new FrameTiming[1];
            while (Time.realtimeSinceStartupAsDouble - t0 < sample)
            {
                if (L.flood && !floodRequested) { ac.RequestFloodOrDrain(out m); floodRequested = true; }
                cam.Yaw = L.yaw; cam.Pitch = L.pitch;
                yield return null;
                float dt = Time.unscaledDeltaTime * 1000f; ms.Add(dt);
                FrameTimingManager.CaptureFrameTimings();
                double cm = 0, cr = 0, gp = 0;
                if (FrameTimingManager.GetLatestTimings(1, ft) > 0) { cm = ft[0].cpuMainThreadFrameTime; cr = ft[0].cpuRenderThreadFrameTime; gp = ft[0].gpuFrameTime; }
                if (cm > 0) cpuMain.Add((float)cm); if (cr > 0) cpuRender.Add((float)cr); if (gp > 0) gpu.Add((float)gp);
                double mt = 0;
                foreach (var r in recs) { double val = r.rec.Valid ? r.rec.LastValue * r.scale : double.NaN; r.v.Add(val); if (r.name == "Main Thread") mt = val; }
                frames.AppendLine(L.name + "," + f + "," + dt.ToString("F3", CultureInfo.InvariantCulture) + "," + (double.IsNaN(mt) ? "" : mt.ToString("F3", CultureInfo.InvariantCulture)) + "," + cm.ToString("F3", CultureInfo.InvariantCulture) + "," + cr.ToString("F3", CultureInfo.InvariantCulture) + "," + gp.ToString("F3", CultureInfo.InvariantCulture));
                f++;
            }
            int gcs = GC.CollectionCount(0) - gcBefore;
            // screenshot of the real framebuffer (includes HUD)
            yield return new WaitForEndOfFrame();
            try
            {
                Directory.CreateDirectory(outDir + "/shots_" + tag);
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                File.WriteAllBytes(outDir + "/shots_" + tag + "/" + L.name + ".png", tex.EncodeToPNG());
                Destroy(tex);
            }
            catch (Exception e) { log.AppendLine("screenshot failed: " + e.Message); }

            var sorted = new List<float>(ms); sorted.Sort();
            float avg = 0f; foreach (var v in ms) avg += v; avg /= Mathf.Max(1, ms.Count);
            float med = sorted.Count > 0 ? sorted[sorted.Count / 2] : 0f;
            float p99 = sorted.Count > 0 ? sorted[Mathf.Min(sorted.Count - 1, (int)(sorted.Count * 0.99f))] : 0f;
            float max = sorted.Count > 0 ? sorted[sorted.Count - 1] : 0f;
            // 1% low = FPS of the average of the slowest 1% frames (needs >= 100 frames)
            string low1 = "UNAVAILABLE";
            if (sorted.Count >= 100)
            {
                int n = Mathf.Max(1, sorted.Count / 100); float s = 0f; for (int i = 0; i < n; i++) s += sorted[sorted.Count - 1 - i];
                low1 = (1000f / (s / n)).ToString("F1", CultureInfo.InvariantCulture);
            }
            var cp = Camera.main != null ? Camera.main.transform.position : Vector3.zero; var cf = Camera.main != null ? Camera.main.transform.forward : Vector3.zero;
            var line = new StringBuilder();
            line.Append(L.name + "," + ms.Count + "," + (1000f / Mathf.Max(0.001f, avg)).ToString("F1", CultureInfo.InvariantCulture) + "," + (1000f / Mathf.Max(0.001f, med)).ToString("F1", CultureInfo.InvariantCulture) + "," + low1 + "," + avg.ToString("F2", CultureInfo.InvariantCulture) + "," + med.ToString("F2", CultureInfo.InvariantCulture) + "," + p99.ToString("F2", CultureInfo.InvariantCulture) + "," + max.ToString("F2", CultureInfo.InvariantCulture) + ",");
            line.Append(Avg(cpuMain) + "," + Avg(cpuRender) + "," + Avg(gpu) + ",");
            line.Append(RecValues(gcs));
            line.Append(",\"" + cp.ToString("F1") + "\",\"" + cf.ToString("F2") + "\"");
            summary.AppendLine(line.ToString());
            log.AppendLine(L.name + ": state=" + startState + " -> " + p.Mode + "/" + p.Movement + "/" + p.Environment + " frames=" + ms.Count + " avgMs=" + avg.ToString("F2") + " cam=" + cp.ToString("F1") + " air=" + ac.State + " fill=" + ac.Fill.ToString("F2"));
        }

        static string Avg(List<float> l)
        {
            if (l.Count == 0) return "UNAVAILABLE";
            float s = 0f; foreach (var v in l) s += v; return (s / l.Count).ToString("F2", CultureInfo.InvariantCulture);
        }

        string RecHeader()
        {
            var sb = new StringBuilder();
            foreach (var r in recs) { if (sb.Length > 0) sb.Append(','); sb.Append(r.name.Replace(' ', '_').Replace(',', '_') + "_avg"); if (!r.name.Contains("Memory") && !r.name.Contains("Thread")) { sb.Append(',' + r.name.Replace(' ', '_') + "_max"); } }
            sb.Append(",gcCollections");
            return sb.ToString();
        }

        string RecValues(int gcs)
        {
            var sb = new StringBuilder();
            foreach (var r in recs)
            {
                if (sb.Length > 0) sb.Append(',');
                double s = 0, mx = double.MinValue; int n = 0;
                foreach (var v in r.v) { if (double.IsNaN(v)) continue; s += v; n++; if (v > mx) mx = v; }
                sb.Append(n == 0 ? "UNAVAILABLE" : (s / n).ToString("F2", CultureInfo.InvariantCulture));
                if (!r.name.Contains("Memory") && !r.name.Contains("Thread")) sb.Append(',' + (n == 0 ? "UNAVAILABLE" : mx.ToString("F2", CultureInfo.InvariantCulture)));
            }
            sb.Append("," + gcs);
            return sb.ToString();
        }

        void Finish()
        {
            foreach (var a in restore) { try { a(); } catch { } }
            foreach (var r in recs) r.rec.Dispose();
            log.AppendLine("consoleErrors=" + errors);
            try
            {
                Directory.CreateDirectory(outDir);
                File.WriteAllText(outDir + "/bench_" + tag + "_summary.csv", summary.ToString());
                File.WriteAllText(outDir + "/bench_" + tag + "_frames.csv", frames.ToString());
                File.WriteAllText(outDir + "/bench_" + tag + "_log.txt", log.ToString());
            }
            catch (Exception e) { Debug.LogError("bench write failed: " + e); }
#if UNITY_EDITOR
            try { File.Delete(EditorFlag); } catch { }
            UnityEditor.EditorApplication.ExitPlaymode();
#else
            Application.Quit();
#endif
        }
    }
}
