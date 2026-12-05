#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace OceanSecrets.Gameplay
{
    /// <summary>
    /// DEV ONLY. Stage C1+C2 tests (flag "stageC"): analysis -> 65 % power failure -> emergency lights -> flashlight -> diagnostics.
    /// Earlier stages are fast-forwarded through the mission API (their gameplay is covered by Stage B1/B2/B3 tests).
    /// Uses PlayerInteractor + E/F/M test hooks; teleports. NOT physical keyboard/mouse.
    /// </summary>
    public class StageCTests : MonoBehaviour
    {
        const string Flag = "Temp/ocean_playtest.flag";
        const string Dir = "Screenshots/StageC";
        readonly StringBuilder log = new StringBuilder();
        int passes, fails, errors, stageEvents;

        GameManager gm; MissionManager mm; InventoryManager inv; PlayerController p; CharacterController cc; PlayerInputReader reader; PlayerInteractor interactor;
        ResearchAnalyzer analyzer; ResearchAnalysis analysis; PowerFailureController power; DiagnosticTerminal diag; FlashlightPickup pickup; FlashlightController fl;
        ResearchPanelUI panel; ResearchTerminal terminal; GameplayHUD hud; AirlockController ac; OxygenManager ox; NavigationMapUI map;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (File.Exists(Flag) && File.ReadAllText(Flag).Trim() == "stageC") new GameObject("StageCTests").AddComponent<StageCTests>(); }

        void OnEnable() { Application.logMessageReceived += OnLog; GameplayEvents.MissionStageChanged += OnStage; }
        void OnDisable() { Application.logMessageReceived -= OnLog; GameplayEvents.MissionStageChanged -= OnStage; }
        void OnLog(string c, string s, LogType t) { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) { errors++; log.AppendLine("  CONSOLE " + t + ": " + c); } }
        void OnStage(int i, string id) => stageEvents++;
        void R(string id, bool ok, string d) { if (ok) passes++; else fails++; log.AppendLine((ok ? "PASS " : "FAIL ") + id + " - " + d); }
        void Tp(Vector3 v) { cc.enabled = false; p.transform.position = v; cc.enabled = true; }
        IEnumerator Wait(float s) { yield return new WaitForSecondsRealtime(s); }
        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
        IEnumerator PressE() { reader.TestPressInteract(); yield return Frames(3); }
        string Obj => mm.CurrentObjective != null ? mm.CurrentObjective.id : "(none)";

        bool StandSpot(Interactable target, out Vector3 spot)
        {
            spot = Vector3.zero; float best = float.MaxValue;
            for (float x = -2f; x <= 2f; x += 0.2f) for (float z = -2f; z <= 2f; z += 0.2f)
            {
                var f = new Vector3(target.Point.x + x, 0.57f, target.Point.z + z);
                if (Physics.CheckCapsule(f + Vector3.up * 0.35f, f + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var o = f + Vector3.up * interactor.heightOffset;
                if (!target.IsEligible(p, o)) continue;
                float d = Vector3.Distance(o, target.Point); if (d < best) { best = d; spot = f; }
            }
            return best < float.MaxValue;
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            yield return Wait(1.5f);
            gm = GameManager.Instance; mm = FindAnyObjectByType<MissionManager>(); inv = FindAnyObjectByType<InventoryManager>(); p = FindAnyObjectByType<PlayerController>();
            cc = p.GetComponent<CharacterController>(); reader = p.GetComponent<PlayerInputReader>(); interactor = p.GetComponent<PlayerInteractor>();
            analyzer = FindAnyObjectByType<ResearchAnalyzer>(); analysis = FindAnyObjectByType<ResearchAnalysis>(); power = FindAnyObjectByType<PowerFailureController>();
            diag = FindAnyObjectByType<DiagnosticTerminal>(); pickup = FindAnyObjectByType<FlashlightPickup>(); fl = FindAnyObjectByType<FlashlightController>(); panel = FindAnyObjectByType<ResearchPanelUI>();
            terminal = FindAnyObjectByType<ResearchTerminal>(); hud = FindAnyObjectByType<GameplayHUD>(); ac = FindAnyObjectByType<AirlockController>(); ox = FindAnyObjectByType<OxygenManager>(); map = FindAnyObjectByType<NavigationMapUI>();
            int run = 1; string cf = "Temp/stageC_run.txt"; if (File.Exists(cf)) int.TryParse(File.ReadAllText(cf), out run); File.WriteAllText(cf, (run + 1).ToString());
            log.AppendLine("STAGE C1+C2 TESTS run#" + run + " (API fast-forward to the deposit, then E/F/M test hooks + teleports; NOT physical keyboard/mouse)");
            R("S0 systems wired", analysis && power && diag && pickup && fl && fl.spot && analyzer.analysis == analysis && terminal.analysis == analysis && power.stationLights.Length == 9 && power.emergencyLights.Length == 3,
                "station=" + (power ? power.stationLights.Length : 0) + " emergency=" + (power ? power.emergencyLights.Length : 0) + " fixtures=" + (power ? power.emergencyFixtures.Length : 0));
            if (!(analysis && power && diag && pickup && fl)) { Finish(run); yield break; }
            int baseSubs = GameplayEvents.StageASubscriberCount;
            analysis.secondsToStop = 4f;      // shortened for the test (shipping value 20 s)

            // ---- C1: analysis gating
            R("C1.1 analysis cannot start before the samples are deposited", !analysis.CanStart && analysis.State == AnalysisState.Idle, "stage=" + mm.CurrentStageId);
            mm.ReportFlag("terminal.research_checked");
            foreach (var c in new[] { StoryProgressBridge.InAirlock, StoryProgressBridge.InnerClosedInside, StoryProgressBridge.SuitOn, StoryProgressBridge.Flooded, StoryProgressBridge.OuterOpen, StoryProgressBridge.InOcean }) mm.ReportCondition(c);
            foreach (var it in FindObjectsByType<CollectibleItem>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (it.category == ItemCategory.ResearchSample) it.Collect(inv);
            mm.ReportCondition(StoryProgressBridge.InStation); mm.ReportCondition(StoryProgressBridge.SuitOff);
            yield return Frames(2);
            R("C1.2 fast-forward reached the deposit objective with 5 samples", Obj == "ret.deposit" && inv.CountOf(ItemCategory.ResearchSample) == 5, "obj=" + Obj);
            R("C1.3 deposit accepted", analyzer.Deposit() && mm.CurrentStageId == "analysis", "stage=" + mm.CurrentStageId);
            panel.closeButton.onClick.Invoke(); yield return Frames(2);
            R("C1.4 analysis startable now; analyzer prompt offers it", analysis.CanStart && analyzer.GetPrompt(p) == "Press E - start analysis", analyzer.GetPrompt(p));

            // ---- C1: start with E at the analyzer
            bool spotOk = StandSpot(analyzer, out var aSpot); Tp(aSpot); yield return Wait(0.5f);
            R("C1.5 player at the analyzer, analyzer is the current interactable", spotOk && interactor.Current == analyzer, "spot=" + aSpot.ToString("F2"));
            yield return PressE();
            R("C1.6 E starts the analysis; progress panel shown", analysis.State == AnalysisState.Running && panel.IsOpen && panel.titleText.text == "RESEARCH ANALYSIS" && analysis.StartCount == 1, "state=" + analysis.State);
            R("C1.7 cannot start a second analysis", !analysis.Begin() && analysis.StartCount == 1, "starts=" + analysis.StartCount);
            yield return Wait(1.5f);
            float mid = analysis.Progress;
            R("C1.8 progress advances smoothly and the panel shows the bar + percent", mid > 0.1f && mid < 0.65f && panel.IsOpen && panel.bodyText.text.Contains(" %") && panel.bodyText.text.Contains("■"), "progress=" + (mid * 100f).ToString("F0") + "%");
            int stages0 = stageEvents;
            yield return Wait(3.5f);
            R("C1.9 analysis stops at 65 % (interrupted)", analysis.State == AnalysisState.Interrupted && Mathf.Approximately(analysis.Progress, 0.65f), "progress=" + (analysis.Progress * 100f).ToString("F1"));
            R("C1.10 power failure triggered exactly once; mission -> 'Investigate the Power Failure' (one stage change)", power.TriggerCount == 1 && analysis.InterruptCount == 1 && mm.CurrentStageId == "power_failure" && stageEvents - stages0 == 1,
                "triggers=" + power.TriggerCount + " stage=" + mm.CurrentStageId + " stageEvents=" + (stageEvents - stages0));
            R("C1.11 panel: POWER FAILURE — ANALYSIS INTERRUPTED AT 65%", panel.IsOpen && panel.bodyText.text.Contains("POWER FAILURE — ANALYSIS INTERRUPTED AT 65%"), "panel open=" + panel.IsOpen);
            yield return Wait(3.0f);
            R("C1.12 analysis stays at 65 %", Mathf.Approximately(analysis.Progress, 0.65f) && analysis.State == AnalysisState.Interrupted, (analysis.Progress * 100f).ToString("F1"));
            panel.closeButton.onClick.Invoke(); yield return Frames(2);

            // ---- C1/C2: blackout + emergency
            int on = 0; foreach (var l in power.stationLights) if (l.enabled) on++;
            bool red = true; foreach (var l in power.emergencyLights) if (!l.enabled || l.color.g > 0.3f || l.shadows != LightShadows.None) red = false;
            var airLight = GameObject.Find("Light_Airlock").GetComponent<Light>();
            R("C2.1 blackout: only the 3 re-used emergency lights are on, red, no shadows; power state Emergency", power.EmergencyActive && gm.Power == PowerState.Emergency && on == 3 && red, "on=" + on + " power=" + gm.Power);
            R("C2.2 airlock light stays on (backup power); emergency fixtures switched to red emissive", airLight.enabled && power.emergencyFixtures.Length > 0 && power.emergencyFixtures[0].sharedMaterial == power.emergencyMaterial, "airlockLight=" + airLight.enabled);
            R("C2.3 power failure cannot trigger twice", !power.Trigger() && power.TriggerCount == 1, "triggers=" + power.TriggerCount);
            yield return PressE(); yield return Frames(2);   // still at the analyzer
            R("C2.4 analyzer reports the interruption", panel.IsOpen && panel.bodyText.text.Contains("ANALYSIS INTERRUPTED AT 65%"), "open=" + panel.IsOpen);
            panel.closeButton.onClick.Invoke(); yield return Frames(2);
            bool tOk = StandSpot(terminal, out var tSpot); Tp(tSpot); yield return Wait(0.5f); yield return PressE(); yield return Frames(2);
            R("C2.5 research terminal reports POWER FAILURE — ANALYSIS INTERRUPTED AT 65%", tOk && panel.IsOpen && panel.bodyText.text.Contains("POWER FAILURE — ANALYSIS INTERRUPTED AT 65%"), "open=" + panel.IsOpen);
            panel.closeButton.onClick.Invoke(); yield return Frames(2);

            // ---- C2: flashlight
            R("C2.6 HUD objective 'Find the emergency flashlight.'", Obj == "pf.flashlight" && hud.objectiveText.text == "Find the emergency flashlight.", "'" + hud.objectiveText.text + "'");
            reader.TestPressFlashlight(); yield return Frames(3);
            R("C2.7 F before pickup is refused (no light)", fl.RefusedCount == 1 && !fl.IsOn && !fl.spot.enabled && fl.hudText.text.Contains("--"), "refused=" + fl.RefusedCount);
            bool fOk = StandSpot(pickup, out var fSpot); Tp(fSpot); yield return Wait(0.5f);
            R("C2.8 flashlight pickup reachable in the lab (prompt)", fOk && interactor.Current == pickup, "current=" + (interactor.Current ? interactor.Current.name : "none"));
            yield return PressE(); yield return Frames(2);
            R("C2.9 E picks it up once: inventory, pickup hidden, light ON, HUD 'ON'", inv.HasFlashlight && !pickup.gameObject.activeSelf && fl.IsOn && fl.spot.enabled && fl.hudText.text.Contains("ON"), "hud=" + fl.hudText.text);
            R("C2.10 objective -> 'Investigate the power diagnostic terminal.'", Obj == "pf.diagnose", "obj=" + Obj);
            R("C2.11 spot light: no shadows, ForcePixel, aimed with the camera", fl.spot.shadows == LightShadows.None && fl.spot.renderMode == LightRenderMode.ForcePixel && fl.spot.transform.parent == Camera.main.transform, "parent=" + fl.spot.transform.parent.name);
            reader.TestPressFlashlight(); yield return Frames(3); bool off = !fl.IsOn && !fl.spot.enabled;
            reader.TestPressFlashlight(); yield return Frames(3);
            R("C2.12 F toggles OFF then ON", off && fl.IsOn && fl.spot.enabled, "on=" + fl.IsOn);
            reader.TestPressMap(); yield return Frames(3); int t0 = fl.ToggleCount; reader.TestPressFlashlight(); yield return Frames(3);
            R("C2.13 F ignored while the map modal is open; M map still works", map.IsOpen && fl.ToggleCount == t0 && fl.IsOn, "mapOpen=" + map.IsOpen);
            reader.TestPressPause(); yield return Frames(3);
            R("C2.14 Esc closes the map first (no pause)", !map.IsOpen && gm.State == GameState.Playing, "state=" + gm.State);

            // ---- C1: diagnostics
            bool dOk = StandSpot(diag, out var dSpot); Tp(dSpot); yield return Wait(0.5f);
            R("C3.1 diagnostic terminal reachable (prompt)", dOk && interactor.Current == diag, "current=" + (interactor.Current ? interactor.Current.name : "none"));
            yield return PressE(); yield return Frames(2);
            string b = panel.bodyText.text;
            R("C3.2 report: generator OFFLINE, analysis PAUSED AT 65%, emergency ACTIVE, repair required, missing 3", panel.IsOpen && b.Contains("OFFLINE") && b.Contains("PAUSED AT 65%") && b.Contains("ACTIVE") && b.Contains("Generator repair required") && b.Contains(">3<"), b.Replace("\n", " | "));
            int st = stageEvents; panel.closeButton.onClick.Invoke(); yield return Frames(3);
            R("C3.3 closing completes the investigation -> 'Prepare for Generator Repair' (once)", mm.CurrentStageId == "repair_prep" && hud.missionTitleText.text == "MISSION: PREPARE FOR GENERATOR REPAIR" && stageEvents - st == 1, "stage=" + mm.CurrentStageId);
            yield return PressE(); yield return Frames(2); panel.closeButton.onClick.Invoke(); yield return Frames(2);
            R("C3.4 re-reading the report causes no further transition; Stage D not started", mm.CurrentStageId == "repair_prep" && stageEvents - st == 1, "stage=" + mm.CurrentStageId);

            // ---- compatibility
            var rp = map.Find("loc.part.cave");
            R("C4.1 repair-part markers still locked (Stage D not active)", rp != null && !rp.button.interactable, "interactable=" + (rp != null && rp.button.interactable));
            bool ids = inv.HasFlashlight; foreach (var it in FindObjectsByType<CollectibleItem>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (it.category == ItemCategory.ResearchSample && !inv.HasCollected(it.itemId)) ids = false;
            R("C4.2 inventory intact (5 sample records + flashlight), airlock DryReady, oxygen full and not draining in the lab", ids && ac.State == AirlockState.DryReady && ox.IsFull && !ox.IsDraining, ac.Describe());
            p.TrySetAppearance(PlayerMode.Diver, out _); Tp(new Vector3(0f, 2.3f, -26f)); yield return Wait(0.5f);
            if (p.Movement == MovementMode.Walking) { reader.TestPressToggle(); yield return Wait(0.6f); }
            reader.TestPressFlashlight(); yield return Frames(3); bool uwOff = !fl.IsOn; reader.TestPressFlashlight(); yield return Frames(3);
            yield return Wait(1.0f);
            R("C4.3 flashlight works underwater with the suit; oxygen drains as before", uwOff && fl.IsOn && fl.spot.enabled && ox.IsDraining && p.Environment == PlayerEnvironment.OpenOcean, "drain=" + ox.IsDraining + " env=" + p.Environment);
            R("Z1 listeners unchanged (no leaks)", GameplayEvents.StageASubscriberCount == baseSubs, "now=" + GameplayEvents.StageASubscriberCount + " start=" + baseSubs);
            R("Z2 zero console errors", errors == 0, "errors=" + errors);
            Finish(run);
        }

        void Finish(int run)
        {
            log.AppendLine("SUMMARY passes=" + passes + " fails=" + fails + " consoleErrors=" + errors);
            Directory.CreateDirectory(Dir);
            File.WriteAllText(Dir + "/stageC_run" + run + ".txt", log.ToString());
            File.Delete(Flag);
            UnityEditor.EditorApplication.ExitPlaymode();
        }
    }
}
#endif
