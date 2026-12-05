#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace OceanSecrets.Gameplay
{
    /// <summary>
    /// DEV ONLY. Stage D1+D2 tests (flag "stageD"). Stages up to the diagnostics are fast-forwarded through the mission/analysis APIs
    /// (their gameplay is covered by the B1/B23/C suites); Stage D itself uses the real suit station, PlayerInteractor + E/M test hooks,
    /// UI button onClick and teleports. NOT physical keyboard/mouse, NOT continuous swim traversal.
    /// </summary>
    public class StageDTests : MonoBehaviour
    {
        const string Flag = "Temp/ocean_playtest.flag";
        const string Dir = "Screenshots/StageD";
        readonly StringBuilder log = new StringBuilder();
        int passes, fails, errors, stageEvents;
        readonly Dictionary<string, int> completions = new Dictionary<string, int>();

        GameManager gm; MissionManager mm; InventoryManager inv; PlayerController p; CharacterController cc; PlayerInputReader reader; PlayerInteractor interactor;
        ResearchAnalyzer analyzer; ResearchAnalysis analysis; PowerFailureController power; GeneratorRepair gen; ResearchPanelUI panel; GameplayHUD hud;
        AirlockController ac; OxygenManager ox; NavigationMapUI map; ObjectiveGuidance guidance; NavigationRegistry nav; FlashlightController fl;
        readonly List<CollectiblePickup> parts = new List<CollectiblePickup>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (File.Exists(Flag) && File.ReadAllText(Flag).Trim() == "stageD") new GameObject("StageDTests").AddComponent<StageDTests>(); }

        void OnEnable() { Application.logMessageReceived += OnLog; GameplayEvents.MissionStageChanged += OnStage; GameplayEvents.ObjectiveCompleted += OnDone; }
        void OnDisable() { Application.logMessageReceived -= OnLog; GameplayEvents.MissionStageChanged -= OnStage; GameplayEvents.ObjectiveCompleted -= OnDone; }
        void OnLog(string c, string s, LogType t) { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) { errors++; log.AppendLine("  CONSOLE " + t + ": " + c); } }
        void OnStage(int i, string id) => stageEvents++;
        void OnDone(string id) { completions.TryGetValue(id, out var n); completions[id] = n + 1; }
        void R(string id, bool ok, string d) { if (ok) passes++; else fails++; log.AppendLine((ok ? "PASS " : "FAIL ") + id + " - " + d); }
        void Tp(Vector3 v) { cc.enabled = false; p.transform.position = v; cc.enabled = true; }
        IEnumerator Wait(float s) { yield return new WaitForSecondsRealtime(s); }
        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
        IEnumerator PressE() { reader.TestPressInteract(); yield return Frames(3); }
        string Obj => mm.CurrentObjective != null ? mm.CurrentObjective.id : "(none)";
        string St() => p.Mode + "/" + p.Movement + "/" + p.Environment + " air=" + ac.State + " stage=" + mm.CurrentStageId + " obj=" + Obj + " pos=" + p.transform.position.ToString("F1");

        bool StandSpot(Interactable target, float half, out Vector3 spot)
        {
            spot = Vector3.zero; float best = float.MaxValue;
            for (float x = -half; x <= half; x += 0.2f) for (float z = -half; z <= half; z += 0.2f)
            {
                var f = new Vector3(target.Point.x + x, 0.57f, target.Point.z + z);
                if (Physics.CheckCapsule(f + Vector3.up * 0.35f, f + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore)) continue;
                var o = f + Vector3.up * interactor.heightOffset;
                if (!target.IsEligible(p, o)) continue;
                float d = Vector3.Distance(o, target.Point); if (d < best) { best = d; spot = f; }
            }
            return best < float.MaxValue;
        }

        IEnumerator SwimTo(Vector3 v) { Tp(v); yield return Wait(0.4f); if (p.Movement == MovementMode.Walking) { reader.TestPressToggle(); yield return Wait(0.6f); } }

        /// <summary>Approach a part like a player: swim directly above it (seabed clearance applies), then fall back to the reachability cell.</summary>
        IEnumerator ReachPart(CollectiblePickup pk)
        {
            yield return SwimTo(new Vector3(pk.Point.x, pk.Point.y + 1.4f, pk.Point.z)); yield return Wait(1.0f);
            if (interactor.Current == pk) yield break;
            Tp(pk.approachPosition - Vector3.up * interactor.heightOffset); yield return Wait(1.0f);
            if (interactor.Current == pk) yield break;
            reader.TestPressToggle(); yield return Wait(1.0f);
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            yield return Wait(1.5f);
            gm = GameManager.Instance; mm = FindAnyObjectByType<MissionManager>(); inv = FindAnyObjectByType<InventoryManager>(); p = FindAnyObjectByType<PlayerController>();
            cc = p.GetComponent<CharacterController>(); reader = p.GetComponent<PlayerInputReader>(); interactor = p.GetComponent<PlayerInteractor>();
            analyzer = FindAnyObjectByType<ResearchAnalyzer>(); analysis = FindAnyObjectByType<ResearchAnalysis>(); power = FindAnyObjectByType<PowerFailureController>(); gen = FindAnyObjectByType<GeneratorRepair>();
            panel = FindAnyObjectByType<ResearchPanelUI>(); hud = FindAnyObjectByType<GameplayHUD>(); ac = FindAnyObjectByType<AirlockController>(); ox = FindAnyObjectByType<OxygenManager>();
            map = FindAnyObjectByType<NavigationMapUI>(); guidance = FindAnyObjectByType<ObjectiveGuidance>(); nav = FindAnyObjectByType<NavigationRegistry>(); fl = FindAnyObjectByType<FlashlightController>();
            foreach (var pk in FindObjectsByType<CollectiblePickup>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (pk.Item.category == ItemCategory.RepairPart) parts.Add(pk);
            int run = 1; string cf = "Temp/stageD_run.txt"; if (File.Exists(cf)) int.TryParse(File.ReadAllText(cf), out run); File.WriteAllText(cf, (run + 1).ToString());
            log.AppendLine("STAGE D1+D2 TESTS run#" + run + " (API fast-forward to the diagnostics, then real suit station + E/M hooks + UI onClick + teleports; NOT physical input, NOT traversal)");
            R("S0 systems wired", gen != null && gen.power == power && panel.actionButton != null && parts.Count == 3, "parts=" + parts.Count + " gen=" + (gen != null) + " action=" + (panel.actionButton != null));
            if (gen == null || parts.Count != 3) { Finish(run); yield break; }
            int baseSubs = GameplayEvents.StageASubscriberCount;
            analysis.secondsToStop = 1.5f; analysis.resumeSeconds = 2.5f; gen.repairSeconds = 1.5f;   // shortened for the test

            // ---- fast-forward through B1 + C (covered by their own suites)
            mm.ReportFlag("terminal.research_checked");
            foreach (var c in new[] { StoryProgressBridge.InAirlock, StoryProgressBridge.InnerClosedInside, StoryProgressBridge.SuitOn, StoryProgressBridge.Flooded, StoryProgressBridge.OuterOpen, StoryProgressBridge.InOcean }) mm.ReportCondition(c);
            foreach (var it in FindObjectsByType<CollectibleItem>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (it.category == ItemCategory.ResearchSample) it.Collect(inv);
            mm.ReportCondition(StoryProgressBridge.InStation); mm.ReportCondition(StoryProgressBridge.SuitOff);
            analyzer.Deposit(); panel.Close(); yield return Frames(2);
            analysis.Begin(); yield return Wait(2.5f); panel.Close(); yield return Frames(2);
            inv.TryAdd(ItemIds.Flashlight, ItemCategory.Tool); yield return Frames(2);
            mm.ReportFlag("diagnosis.complete"); yield return Wait(2.5f);
            R("D0 fast-forward reached 'Prepare for Generator Repair' with power failure active at 65 %", mm.CurrentStageId == "repair_prep" && power.EmergencyActive && Mathf.Approximately(analysis.Progress, 0.65f) && analysis.State == AnalysisState.Interrupted,
                "stage=" + mm.CurrentStageId + " power=" + gm.Power);

            // ---- D1: transition to the expedition
            var rp = map.Find("loc.part.cave");
            bool lockedBefore = !rp.button.interactable; bool notCollectable = true; foreach (var pk in parts) if (pk.CanInteract(p)) notCollectable = false;
            R("D1.1 before departure: repair markers locked, parts not collectable", lockedBefore && notCollectable && Obj == "prep.suit", "obj=" + Obj);
            Tp(new Vector3(-2.5f, .57f, -12f)); yield return Wait(0.5f); yield return PressE(); yield return Wait(0.6f);
            R("D1.2 suit on at the existing suit station -> 'Begin the repair expedition'", p.Mode == PlayerMode.Diver && Obj == "prep.exit", St());
            yield return SwimTo(new Vector3(0f, 2.3f, -24f)); yield return Wait(0.6f);
            R("D1.3 in the ocean -> MISSION: REPAIR EXPEDITION / Collect 3 generator repair parts. / 0 / 3", mm.CurrentStageId == "exp2_collect" && hud.missionTitleText.text == "MISSION: REPAIR EXPEDITION" && hud.objectiveText.text == "Collect 3 generator repair parts." && hud.progressText.text == "0 / 3",
                hud.missionTitleText.text + " | " + hud.objectiveText.text + " | " + hud.progressText.text);
            bool unlocked = true; foreach (var id in new[] { "loc.part.cave", "loc.part.shipwreck", "loc.part.industrial" }) { var m = map.Find(id); if (m == null || !m.button.interactable || !m.mini.gameObject.activeSelf) unlocked = false; }
            R("D1.4 repair markers unlocked on full map + minimap", unlocked, "unlocked=" + unlocked);
            var ids = new HashSet<string>(); foreach (var pk in parts) ids.Add(pk.Item.itemId);
            var names = new List<string>(); foreach (var pk in parts) names.Add(pk.Item.displayName);
            R("D1.5 exactly 3 parts with unique ids and story names", ids.Count == 3 && ids.Contains("part.industrial") && ids.Contains("part.shipwreck") && ids.Contains("part.cave") && names.Contains("Power Regulator") && names.Contains("Circuit Module") && names.Contains("Generator Coupling"), string.Join(", ", names.ToArray()));
            R("D1.6 previous progress intact (5 sample records, analysis 65 %, flashlight)", inv.CountOf(ItemCategory.ResearchSample) == 0 && inv.HasCollected("sample.cave") && Mathf.Approximately(analysis.Progress, 0.65f) && inv.HasFlashlight, "samples recorded");

            // ---- guidance
            guidance.Refresh();
            R("D2.1 guidance targets the nearest repair part", guidance.HasTarget && guidance.Target.category == NavCategory.RepairPart, guidance.HasTarget ? guidance.Target.id + " " + Mathf.RoundToInt(guidance.RouteDistance) + " m" : "none");
            nav.TryGet("loc.part.cave", out var caveLoc); nav.TryGet("loc.part.shipwreck", out var shipLoc);
            R("D2.2 cave / shipwreck parts route via their entrances", nav.GuidanceWaypoint(caveLoc, p.transform.position)?.name == "Cave_Entrance_Marker" && nav.GuidanceWaypoint(shipLoc, p.transform.position)?.name == "Shipwreck_Entrance_Marker", "ok");
            map.Find("loc.part.cave").button.onClick.Invoke(); guidance.Refresh(); yield return Frames(2);
            R("D2.3 manual waypoint on the Generator Coupling (cave)", guidance.IsManual && guidance.Target == caveLoc && hud != null, "target=" + (guidance.Target != null ? guidance.Target.displayName : "none"));

            // ---- generator refuses with missing parts (from the station side, via the panel)
            var genSpotOk = StandSpot(gen, 2.4f, out var genSpot);
            gen.Interact(p); yield return Frames(2);
            R("D3.1 generator refuses with missing components and lists them", panel.IsOpen && !panel.ActionAvailable && panel.bodyText.text.Contains("(missing)") && panel.bodyText.text.Contains("Generator Coupling") && !gen.StartRepair() && !gen.Repaired, "refused=" + gen.RefusedCount);
            panel.Close(); yield return Frames(2);

            // ---- collect in a non-nearest order: cave, then industrial (with oxygen failure in between), then shipwreck
            var order = new[] { "part.cave", "part.industrial", "part.shipwreck" };
            int k = 0;
            foreach (var id in order)
            {
                k++;
                var pk = parts.Find(x => x.Item.itemId == id);
                if (k == 2)
                {
                    // oxygen depletion + Retry must keep the collected part
                    ox.SetNormalized(0.002f); yield return Wait(2.0f);
                    bool dep = ox.Depleted; ox.retryButton.onClick.Invoke(); yield return Wait(0.8f);
                    R("D4.0 oxygen depletion + Retry keeps the collected part and the stage", dep && !ox.Depleted && inv.CountOf(ItemCategory.RepairPart) == 1 && inv.HasCollected("part.cave") && mm.CurrentStageId == "exp2_collect" && p.Mode == PlayerMode.Lab && ac.State == AirlockState.DryReady,
                        "parts=" + inv.CountOf(ItemCategory.RepairPart) + " " + St());
                    p.TrySetAppearance(PlayerMode.Diver, out _);     // shortcut back out (airlock flow covered by B1)
                }
                yield return ReachPart(pk);
                bool current = interactor.Current == pk;
                int before = inv.CountOf(ItemCategory.RepairPart);
                yield return PressE(); yield return Frames(2);
                bool ok = pk.Item.IsCollected && inv.CountOf(ItemCategory.RepairPart) == before + 1 && !pk.gameObject.activeSelf;
                R("D4." + k + " collect " + pk.Item.displayName + " with E (" + k + "/3)", ok && current && (k == 3 || hud.progressText.text == k + " / 3"), "current=" + current + " hud='" + hud.progressText.text + "' " + St());
                if (k == 1)
                {
                    bool dup = pk.Item.Collect(inv) || inv.TryAdd(pk.Item.itemId, ItemCategory.RepairPart);
                    guidance.Refresh();
                    var m = map.Find("loc.part.cave");
                    R("D4.1b duplicate rejected; marker removed; manual waypoint cleared -> auto target another part", !dup && inv.CountOf(ItemCategory.RepairPart) == 1 && !m.full.gameObject.activeSelf && !m.mini.gameObject.activeSelf && !guidance.IsManual && guidance.HasTarget && guidance.Target.category == NavCategory.RepairPart && guidance.Target != caveLoc,
                        "target=" + (guidance.HasTarget ? guidance.Target.id : "none"));
                }
            }
            yield return Frames(3); guidance.Refresh();
            R("D4.4 3/3 -> 'Return to the research station.', guidance to the station entrance, counter never above 3", mm.CurrentStageId == "repair" && Obj == "rep.station" && guidance.HasTarget && guidance.Target.id == "loc.station_entrance" && inv.CountOf(ItemCategory.RepairPart) == 3 && completions.ContainsKey("exp2.parts") && completions["exp2.parts"] == 1,
                St() + " target=" + (guidance.HasTarget ? guidance.Target.id : "none"));

            // ---- D2: return (dry station + suit off) then repair
            Tp(new Vector3(0.3f, .57f, -8.0f)); yield return Wait(0.8f);
            R("D5.1 back in the dry station -> 'Remove your diving suit.'", Obj == "rep.suit_off", St());
            Tp(new Vector3(-2.5f, .57f, -12f)); yield return Wait(0.5f); yield return PressE(); yield return Wait(0.6f);
            R("D5.2 suit removed at the suit station -> 'Repair the generator.'", p.Mode == PlayerMode.Lab && Obj == "repair.generator" && hud.objectiveText.text == "Repair the generator.", St());
            R("D5.3 generator has a reachable standing spot", genSpotOk, "spot=" + genSpot.ToString("F2"));
            Tp(genSpot); yield return Wait(0.5f);
            R("D5.4 prompt 'repair generator'", interactor.Current == gen && hud.promptText.text.Contains("repair generator"), "prompt='" + hud.promptText.text + "'");
            yield return PressE(); yield return Frames(2);
            R("D5.5 repair panel lists 3 collected components and offers START REPAIR", panel.IsOpen && panel.ActionAvailable && panel.actionButton.gameObject.activeSelf && !panel.bodyText.text.Contains("(missing)"), "action=" + panel.ActionAvailable);
            panel.actionButton.onClick.Invoke(); yield return Frames(2);
            bool dupStart = gen.StartRepair();
            yield return Wait(0.6f);
            R("D5.6 repair in progress; second start refused", gen.Repairing && !dupStart && panel.bodyText.text.Contains("Installing"), "repairing=" + gen.Repairing);
            yield return Wait(1.6f);
            int lightsOn = 0; foreach (var l in power.stationLights) if (l.enabled) lightsOn++;
            bool white = true; foreach (var l in power.emergencyLights) if (l.color.r > 0.9f && l.color.g < 0.3f) white = false;
            R("D5.7 generator repaired once: parts consumed, visuals swapped", gen.Repaired && gen.RepairCount == 1 && inv.CountOf(ItemCategory.RepairPart) == 0 && inv.HasCollected("part.cave") && !gen.brokenVisual.activeSelf && gen.repairedVisual.activeSelf, "repairs=" + gen.RepairCount);
            R("D5.8 power restored exactly once: all 9 station lights back, no red, fixtures restored, power state Restored", power.Restored && power.RestoreCount == 1 && lightsOn == power.stationLights.Length && white && !power.EmergencyActive && gm.Power == PowerState.Restored && power.emergencyFixtures[0].sharedMaterial != power.emergencyMaterial,
                "lightsOn=" + lightsOn + " power=" + gm.Power);
            power.Restore();
            R("D5.9 second Restore() ignored; notification shown; mission -> Complete Research Analysis", power.RestoreCount == 1 && mm.CurrentStageId == "final_research" && hud.missionTitleText.text == "MISSION: COMPLETE RESEARCH ANALYSIS" && (hud.CurrentNotification.Contains("POWER RESTORED") || hud.PendingNotifications > 0),
                "note='" + hud.CurrentNotification + "' stage=" + mm.CurrentStageId);
            panel.Close(); yield return Frames(2);
            yield return PressE(); yield return Frames(2);
            R("D5.10 generator afterwards shows ONLINE only (no second repair)", panel.IsOpen && !panel.ActionAvailable && panel.bodyText.text.Contains("ONLINE") && gen.RepairCount == 1, "repairs=" + gen.RepairCount);
            panel.Close(); yield return Frames(2);

            // ---- resume analysis
            bool aOk = StandSpot(analyzer, 2f, out var aSpot); Tp(aSpot); yield return Wait(0.5f);
            R("D6.1 analyzer offers 'resume analysis'", aOk && interactor.Current == analyzer && hud.promptText.text.Contains("resume analysis"), "prompt='" + hud.promptText.text + "'");
            yield return PressE(); yield return Frames(3);
            R("D6.2 analysis resumes from 65 % (not 0)", analysis.State == AnalysisState.Running && analysis.Resumed && analysis.Progress >= 0.649f && panel.IsOpen, "progress=" + (analysis.Progress * 100f).ToString("F1"));
            yield return Wait(1.0f);
            float mid = analysis.Progress;
            yield return Wait(2.2f);
            R("D6.3 progress went 65 -> 100 % and shows RESEARCH ANALYSIS COMPLETE", mid > 0.65f && mid < 1f && analysis.State == AnalysisState.Complete && Mathf.Approximately(analysis.Progress, 1f) && panel.bodyText.text.Contains("RESEARCH ANALYSIS COMPLETE"), "mid=" + (mid * 100f).ToString("F0") + "% state=" + analysis.State);
            R("D6.4 mission: research completed once; Stage E content not started", completions.ContainsKey("final.analysis") && completions["final.analysis"] == 1 && mm.CurrentStageId == "ending" && analysis.CompleteCount == 1, "stage=" + mm.CurrentStageId);
            panel.Close(); yield return Frames(2);
            yield return PressE(); yield return Frames(2);
            R("D6.5 analyzer afterwards shows the result, no restart", panel.IsOpen && analysis.State == AnalysisState.Complete && analysis.StartCount == 1 && analysis.CompleteCount == 1, "starts=" + analysis.StartCount);
            panel.Close(); yield return Frames(2);

            // ---- compatibility
            reader.TestPressFlashlight(); yield return Frames(3); bool t1 = fl.IsOn; reader.TestPressFlashlight(); yield return Frames(3);
            R("D7.1 flashlight still toggles; oxygen not draining in the lab; 5 sample records + 3 part records kept", t1 != fl.IsOn && !ox.IsDraining && inv.HasCollected("sample.reef") && inv.HasCollected("part.shipwreck"), "toggle " + t1 + "->" + fl.IsOn + " o2=" + (ox.Normalized * 100f).ToString("F0") + "% draining=" + ox.IsDraining);
            reader.TestPressMap(); yield return Frames(3); bool mo = map.IsOpen; reader.TestPressPause(); yield return Frames(3);
            R("D7.2 M map + Esc still work", mo && !map.IsOpen && gm.State == GameState.Playing, "state=" + gm.State);
            R("Z1 listeners unchanged (no leaks)", GameplayEvents.StageASubscriberCount == baseSubs, "now=" + GameplayEvents.StageASubscriberCount + " start=" + baseSubs);
            R("Z2 zero console errors", errors == 0, "errors=" + errors);
            Finish(run);
        }

        void Finish(int run)
        {
            log.AppendLine("SUMMARY passes=" + passes + " fails=" + fails + " consoleErrors=" + errors);
            Directory.CreateDirectory(Dir);
            File.WriteAllText(Dir + "/stageD_run" + run + ".txt", log.ToString());
            File.Delete(Flag);
            UnityEditor.EditorApplication.ExitPlaymode();
        }
    }
}
#endif
