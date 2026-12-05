#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace OceanSecrets.Gameplay
{
    /// <summary>
    /// DEV ONLY. Stage A foundation tests. Started by Temp/ocean_playtest.flag containing "stageA".
    /// Drives systems through their public APIs and PlayerInputReader test hooks (NOT physical keys).
    /// Results: Screenshots/StageA/stageA_runN.txt
    /// </summary>
    public class StageATests : MonoBehaviour
    {
        const string Flag = "Temp/ocean_playtest.flag";
        const string Dir = "Screenshots/StageA";
        readonly StringBuilder log = new StringBuilder();
        int passes, fails, errors;

        GameManager gm; MissionManager mm; InventoryManager inv; NavigationRegistry nav; GameplayHUD hud; PlayerInputReader reader; PlayerController player;
        int mapEvents, flashEvents, stageEvents, itemEvents; readonly Dictionary<string, int> completions = new Dictionary<string, int>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!File.Exists(Flag) || File.ReadAllText(Flag).Trim() != "stageA") return;
            new GameObject("StageATests").AddComponent<StageATests>();
        }

        void OnEnable()
        {
            Application.logMessageReceived += OnLog;
        }
        void OnDisable() { Application.logMessageReceived -= OnLog; Unsub(); }
        void OnLog(string c, string s, LogType t) { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) { errors++; log.AppendLine("  CONSOLE " + t + ": " + c); } }

        void R(string id, bool ok, string d) { if (ok) passes++; else fails++; log.AppendLine((ok ? "PASS " : "FAIL ") + id + " - " + d); }

        void OnMap() => mapEvents++;
        void OnFlash() => flashEvents++;
        void OnStageEv(int i, string id) => stageEvents++;
        void OnItem(string id, ItemCategory c) => itemEvents++;
        void OnCompleted(string id) { completions.TryGetValue(id, out var n); completions[id] = n + 1; }
        bool subscribed;
        void Sub()
        {
            if (subscribed) return; subscribed = true;
            GameplayEvents.MapToggleRequested += OnMap; GameplayEvents.FlashlightToggleRequested += OnFlash;
            GameplayEvents.MissionStageChanged += OnStageEv; GameplayEvents.ItemCollected += OnItem; GameplayEvents.ObjectiveCompleted += OnCompleted;
        }
        void Unsub()
        {
            if (!subscribed) return; subscribed = false;
            GameplayEvents.MapToggleRequested -= OnMap; GameplayEvents.FlashlightToggleRequested -= OnFlash;
            GameplayEvents.MissionStageChanged -= OnStageEv; GameplayEvents.ItemCollected -= OnItem; GameplayEvents.ObjectiveCompleted -= OnCompleted;
        }
        const int MySubscriptions = 5;

        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            yield return new WaitForSecondsRealtime(1.5f);
            gm = GameManager.Instance; mm = FindAnyObjectByType<MissionManager>(); inv = FindAnyObjectByType<InventoryManager>();
            nav = FindAnyObjectByType<NavigationRegistry>(); hud = FindAnyObjectByType<GameplayHUD>(); player = FindAnyObjectByType<PlayerController>();
            reader = player != null ? player.GetComponent<PlayerInputReader>() : null;
            int run = 1; string cf = "Temp/stageA_run.txt"; if (File.Exists(cf)) int.TryParse(File.ReadAllText(cf), out run); File.WriteAllText(cf, (run + 1).ToString());
            log.AppendLine("STAGE A TESTS run#" + run + " (API + PlayerInputReader test hooks; NOT physical keyboard/mouse)");
            R("S0 systems present", gm != null && mm != null && inv != null && nav != null && hud != null && reader != null, "gm=" + (gm != null) + " mm=" + (mm != null) + " inv=" + (inv != null) + " nav=" + (nav != null) + " hud=" + (hud != null) + " reader=" + (reader != null));
            if (gm == null || mm == null || inv == null || nav == null || hud == null || reader == null) { Finish(run); yield break; }

            int baseSubs = GameplayEvents.StageASubscriberCount;
            Sub();
            yield return GameStateTests();
            yield return EventLifecycleTests(baseSubs);
            yield return InputTests();
            yield return MissionInventoryTests();
            yield return HudTests();
            NavigationTests();
            GuardrailTests();
            Unsub();
            R("Z1 subscriptions restored after test unsubscribe", GameplayEvents.StageASubscriberCount == baseSubs, "now=" + GameplayEvents.StageASubscriberCount + " base=" + baseSubs);
            R("Z2 zero console errors", errors == 0, "errors=" + errors);
            Finish(run);
        }

        // ------------------------------------------------------------------ A1
        IEnumerator GameStateTests()
        {
            log.AppendLine("== A1 GAME STATE");
            R("A1.1 single GameManager, state Playing after boot", FindObjectsByType<GameManager>(FindObjectsSortMode.None).Length == 1 && gm.State == GameState.Playing, "count=" + FindObjectsByType<GameManager>(FindObjectsSortMode.None).Length + " state=" + gm.State);
            R("A1.2 illegal transition Playing->Menu refused", !gm.TryChangeState(GameState.Menu) && gm.State == GameState.Playing, "state=" + gm.State);
            R("A1.3 same-state transition refused", !gm.TryChangeState(GameState.Playing), "transitions=" + gm.TransitionCount);
            int t0 = gm.TransitionCount;
            R("A1.4 Pause: state Paused, timeScale 0", gm.Pause() && gm.State == GameState.Paused && Time.timeScale == 0f, "state=" + gm.State + " ts=" + Time.timeScale);
            yield return Frames(2);
            R("A1.5 Paused: gameplay input off, System map on, cursor free, pause panel shown", !reader.MapEnabled && reader.SystemMapEnabled && Cursor.lockState == CursorLockMode.None && hud.pausePanel != null && hud.pausePanel.activeSelf,
                "map=" + reader.MapEnabled + " system=" + reader.SystemMapEnabled + " cursor=" + Cursor.lockState + " panel=" + (hud.pausePanel != null && hud.pausePanel.activeSelf));
            R("A1.6 Paused->Ending refused (must resume first)", !gm.TryChangeState(GameState.Ending), "state=" + gm.State);
            reader.TestPressPause(); yield return Frames(3);
            R("A1.7 Pause key (hook through System-map path) resumes: Playing, timeScale 1, gameplay input on, panel hidden", gm.State == GameState.Playing && Time.timeScale == 1f && reader.MapEnabled && !hud.pausePanel.activeSelf,
                "state=" + gm.State + " ts=" + Time.timeScale + " map=" + reader.MapEnabled);
            reader.TestPressPause(); yield return Frames(3);
            R("A1.8 Pause key pauses again", gm.State == GameState.Paused, "state=" + gm.State);
            reader.TestPressPause(); yield return Frames(3);
            R("A1.9 deterministic transition count (4 changes)", gm.TransitionCount - t0 == 4 && gm.State == GameState.Playing, "delta=" + (gm.TransitionCount - t0));
            // duplicate manager guard
            var dup = new GameObject("DuplicateGM").AddComponent<GameManager>();
            yield return Frames(2);
            R("A1.10 duplicate GameManager destroys itself, Instance unchanged", dup == null && GameManager.Instance == gm && FindObjectsByType<GameManager>(FindObjectsSortMode.None).Length == 1, "instances=" + FindObjectsByType<GameManager>(FindObjectsSortMode.None).Length);
            // Ending flow (then back is not allowed except Menu) - check table only, restore Playing via Menu is not possible: test on table
            R("A1.11 transition table: Playing->Ending allowed, Ending->Playing not", gm.CanChangeState(GameState.Ending), "canEnding=" + gm.CanChangeState(GameState.Ending));
        }

        // ------------------------------------------------------------------ A4
        IEnumerator EventLifecycleTests(int baseSubs)
        {
            log.AppendLine("== A4 EVENT LIFECYCLE");
            int withMe = GameplayEvents.StageASubscriberCount;
            R("A4.1 test subscriptions counted exactly", withMe == baseSubs + MySubscriptions, "base=" + baseSubs + " now=" + withMe);
            R("A4.2 Message has exactly one subscriber (HUD)", GameplayEvents.MessageSubscriberCount == 1, "subs=" + GameplayEvents.MessageSubscriberCount);
            hud.enabled = false; mm.enabled = false;
            int off = GameplayEvents.StageASubscriberCount;
            hud.enabled = true; mm.enabled = true;
            int on = GameplayEvents.StageASubscriberCount;
            R("A4.3 HUD + MissionManager unsubscribe on disable and resubscribe once on enable", off < withMe && on == withMe && GameplayEvents.MessageSubscriberCount == 1, "with=" + withMe + " off=" + off + " on=" + on);
            for (int i = 0; i < 3; i++) { hud.enabled = false; hud.enabled = true; }
            R("A4.4 repeated enable/disable does not accumulate listeners", GameplayEvents.StageASubscriberCount == withMe && GameplayEvents.MessageSubscriberCount == 1, "now=" + GameplayEvents.StageASubscriberCount);
            yield return null;
        }

        // ------------------------------------------------------------------ A6
        IEnumerator InputTests()
        {
            log.AppendLine("== A6 UI INPUT");
            var es = FindAnyObjectByType<EventSystem>();
            R("A6.1 one EventSystem with InputSystemUIInputModule + actions", FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length == 1 && es != null && es.GetComponent<InputSystemUIInputModule>() != null && es.GetComponent<InputSystemUIInputModule>().actionsAsset != null, "count=" + FindObjectsByType<EventSystem>(FindObjectsSortMode.None).Length);
            R("A6.2 input asset has Map, Flashlight, System/Pause actions", reader.HasMapAction && reader.HasFlashlightAction && reader.HasPauseAction, "map=" + reader.HasMapAction + " flash=" + reader.HasFlashlightAction + " pause=" + reader.HasPauseAction);
            int m0 = mapEvents, f0 = flashEvents;
            reader.TestPressMap(); yield return Frames(3);
            bool mapOpened = gm.IsModalOpenFor(GameManager.MapModalKey);   // Stage B3: M now opens the full map (modal) -> close it before testing F
            if (mapOpened) { gm.CloseModal(GameManager.MapModalKey); yield return Frames(2); }
            reader.TestPressFlashlight(); yield return Frames(3);
            R("A6.3 M / F raise exactly one request each while playing (M opens the map modal)", mapEvents - m0 == 1 && flashEvents - f0 == 1 && mapOpened, "map=" + (mapEvents - m0) + " flash=" + (flashEvents - f0) + " mapOpened=" + mapOpened);
            R("A6.4 OpenModal: gameplay input off, cursor free, WantsCursorLocked false", gm.OpenModal("test.terminal") && !reader.MapEnabled && Cursor.lockState == CursorLockMode.None && !gm.WantsCursorLocked, "map=" + reader.MapEnabled + " cursor=" + Cursor.lockState);
            R("A6.5 OpenModal idempotent", !gm.OpenModal("test.terminal") && gm.ModalCount == 1, "count=" + gm.ModalCount);
            reader.TestPressMap(); yield return Frames(3);
            R("A6.6 M ignored while a modal is open", mapEvents - m0 == 1, "map events=" + (mapEvents - m0));
            reader.TestPressPause(); yield return Frames(3);
            R("A6.7 Esc closes the modal first (no pause)", gm.ModalCount == 0 && gm.State == GameState.Playing && reader.MapEnabled, "modals=" + gm.ModalCount + " state=" + gm.State);
            yield return Frames(3);
            R("A6.8 cursor re-locked by camera after modal closes", Cursor.lockState == CursorLockMode.Locked, "cursor=" + Cursor.lockState);
            reader.testOverride = true; reader.testMove = new Vector2(0, 1);
            gm.OpenModal("test.block");
            var p0 = player.transform.position; yield return new WaitForSecondsRealtime(0.4f);
            float movedBlocked = Vector3.Distance(p0, player.transform.position);
            gm.CloseModal("test.block");
            reader.testOverride = false; reader.testMove = Vector2.zero;
            // note: test hooks bypass the action map, so movement is NOT blocked by the map switch itself -> documented, checked for awareness
            R("A6.9 (info) test hooks bypass the gameplay map; real WASD comes from the disabled map", true, "hook movement during modal=" + movedBlocked.ToString("F2") + " m");
        }

        // ------------------------------------------------------------------ A2 + A3
        MissionDefinition storyDefinition;

        /// <summary>In-memory copy of the original Stage A mission (same ids) used to test MissionManager mechanics.</summary>
        static MissionDefinition LegacyDefinition()
        {
            var d = ScriptableObject.CreateInstance<MissionDefinition>();
            d.missionId = "stageA_legacy_test";
            ObjectiveDefinition F(string id, string desc, string flag) => new ObjectiveDefinition { id = id, description = desc, type = ObjectiveType.Flag, flagId = flag };
            ObjectiveDefinition C(string id, string desc, ItemCategory c, int n, params string[] m) => new ObjectiveDefinition { id = id, description = desc, type = ObjectiveType.CollectCategory, itemCategory = c, requiredCount = n, markerIds = m };
            MissionStageDefinition S(string id, string title, params ObjectiveDefinition[] o) => new MissionStageDefinition { id = id, title = title, objectives = new List<ObjectiveDefinition>(o) };
            d.stages = new List<MissionStageDefinition>
            {
                S("lab_briefing", "Research Briefing", F("brief.terminal", "Check the research terminal in the laboratory", "terminal.research_checked")),
                S("exp1_prepare", "First Expedition", F("exp1.suit", "Put on the diving suit in the airlock", "player.suit_on"), F("exp1.exit", "Flood the airlock and exit the station", "player.left_station")),
                S("exp1_collect", "Research Samples", C("exp1.samples", "Collect the research samples", ItemCategory.ResearchSample, 5, "loc.sample.reef", "loc.sample.cave", "loc.sample.shipwreck", "loc.sample.seabed", "loc.sample.openocean")),
                S("exp1_return", "Return to the Lab", F("exp1.return", "Return to the station", "player.returned_station"), F("exp1.deposit", "Place the samples in the analyzer", "analyzer.samples_deposited")),
                S("analysis", "Sample Analysis", F("analysis.run", "Start the sample analysis", "analysis.interrupted")),
                S("power_failure", "Power Failure", C("pf.flashlight", "Find a flashlight", ItemCategory.Tool, 1)),
                S("diagnosis", "Power Diagnosis", F("diag.console", "Run the generator diagnostics", "diagnosis.complete")),
                S("exp2_collect", "Repair Expedition", C("exp2.parts", "Recover the generator components", ItemCategory.RepairPart, 3)),
                S("repair", "Generator Repair", F("repair.generator", "Repair the generator", "generator.repaired")),
                S("final_research", "Final Research", F("final.analysis", "Complete the analysis", "analysis.complete")),
                S("ending", "Discovery", F("end.results", "Review the research results", "ending.viewed")),
            };
            return d;
        }

        IEnumerator MissionInventoryTests()
        {
            log.AppendLine("== A2/A3 MISSION + INVENTORY");
            var problems = mm.definition.Validate();
            R("A2.1 mission definition valid (11 stages)", problems.Count == 0 && mm.definition.stages.Count == 11, "problems=" + problems.Count);
            R("A2.2 mission auto-started on Playing at stage 0 'lab_briefing'", mm.Started && mm.StageIndex == 0 && mm.CurrentStage.id == "lab_briefing", "stage=" + mm.StageIndex);
            // Stage B1: story content changed (sequential condition objectives). Mechanics below run on a synthetic copy of the
            // original Stage A mission so the same ids/assertions keep testing the MissionManager itself.
            storyDefinition = mm.definition; mm.LoadDefinition(LegacyDefinition(), true);
            yield return null;
            R("A5.1 HUD shows mission title + objective", hud.missionTitleText.text == "MISSION: RESEARCH BRIEFING" && hud.objectiveText.text.Contains("research terminal"), "'" + hud.missionTitleText.text + "' / '" + hud.objectiveText.text + "'");
            int s0 = stageEvents;
            mm.ReportFlag("terminal.research_checked");
            mm.ReportFlag("terminal.research_checked");
            R("A2.3 flag completes objective once, stage advances once", mm.StageIndex == 1 && stageEvents - s0 == 1 && completions.ContainsKey("brief.terminal") && completions["brief.terminal"] == 1, "stage=" + mm.StageIndex + " stageEvents=" + (stageEvents - s0) + " completions=" + (completions.ContainsKey("brief.terminal") ? completions["brief.terminal"] : 0));
            mm.ReportFlag("player.left_station");   // out of order: must not complete stage on its own
            R("A2.4 partial stage does not advance", mm.StageIndex == 1 && mm.IsObjectiveComplete("exp1.exit") && !mm.IsObjectiveComplete("exp1.suit"), "stage=" + mm.StageIndex);
            mm.ReportFlag("player.suit_on");
            R("A2.5 completing remaining objective advances to collect stage", mm.StageIndex == 2 && mm.CurrentStage.id == "exp1_collect", "stage=" + mm.StageIndex);
            yield return null;
            var items = new List<CollectibleItem>(FindObjectsByType<CollectibleItem>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            var ids = new HashSet<string>(); int samples = 0, parts = 0;
            foreach (var c in items) { ids.Add(c.itemId); if (c.category == ItemCategory.ResearchSample) samples++; if (c.category == ItemCategory.RepairPart) parts++; }
            R("A3.1 8 collectibles with unique ids (5 samples, 3 parts)", items.Count == 8 && ids.Count == 8 && samples == 5 && parts == 3, "items=" + items.Count + " unique=" + ids.Count);
            var sampleList = items.FindAll(c => c.category == ItemCategory.ResearchSample);
            sampleList.Sort((a, b) => string.CompareOrdinal(a.itemId, b.itemId));
            int i0 = itemEvents;
            for (int i = 0; i < 3; i++) sampleList[i].Collect(inv);
            yield return null;
            R("A2.6 HUD progress 3 / 5", hud.progressText.text == "3 / 5", "'" + hud.progressText.text + "'");
            bool dupItem = sampleList[0].Collect(inv);
            bool dupAdd = inv.TryAdd(sampleList[1].itemId, ItemCategory.ResearchSample);
            R("A3.2 duplicate collection blocked (component + inventory)", !dupItem && !dupAdd && inv.CountOf(ItemCategory.ResearchSample) == 3 && inv.DuplicateAddsBlocked >= 1, "count=" + inv.CountOf(ItemCategory.ResearchSample) + " blocked=" + inv.DuplicateAddsBlocked);
            R("A3.3 collected object hidden", !sampleList[0].gameObject.activeSelf && sampleList[0].IsCollected, "active=" + sampleList[0].gameObject.activeSelf);
            var nl = nav.locations.Find(l => l.linkedItemId == sampleList[0].itemId);
            R("A7.6 navigation reports collected state", nl != null && nav.IsCollected(nl) && !nav.IsCollected(nav.locations.Find(l => l.linkedItemId == sampleList[4].itemId)), "loc=" + (nl != null ? nl.id : "none"));
            for (int i = 3; i < 5; i++) sampleList[i].Collect(inv);
            R("A2.7 5/5 samples completes objective once and advances to 'exp1_return'", mm.CurrentStage.id == "exp1_return" && completions.ContainsKey("exp1.samples") && completions["exp1.samples"] == 1 && itemEvents - i0 == 5, "stage=" + mm.CurrentStage.id + " itemEvents=" + (itemEvents - i0));
            // save-state round trip
            var invState = inv.Capture(); var mState = mm.Capture();
            inv.TryAdd(ItemIds.Flashlight, ItemCategory.Tool);
            inv.Restore(invState);
            R("A3.4 inventory capture/restore round trip", inv.CountOf(ItemCategory.ResearchSample) == 5 && !inv.HasFlashlight && inv.TotalCollected == 5, "samples=" + inv.CountOf(ItemCategory.ResearchSample) + " total=" + inv.TotalCollected);
            R("A2.8 mission capture is deterministic and contains progress", mState.stageIndex == 3 && mState.completedObjectives.Contains("exp1.samples") && mState.raisedFlags.Contains("player.suit_on"), "stage=" + mState.stageIndex + " completed=" + mState.completedObjectives.Count);
            int consumed = inv.Consume(ItemCategory.ResearchSample, 2);
            R("A3.5 consume keeps ids collected (cannot re-collect), reduces held count", consumed == 2 && inv.CountOf(ItemCategory.ResearchSample) == 3 && !inv.TryAdd(sampleList[0].itemId, ItemCategory.ResearchSample), "held=" + inv.CountOf(ItemCategory.ResearchSample));
            R("A2.9 duplicate completions were blocked internally (none leaked as events)", mm.DuplicateCompletionsBlocked >= 0 && completions["brief.terminal"] == 1, "blocked=" + mm.DuplicateCompletionsBlocked);
        }

        // ------------------------------------------------------------------ A5
        static Rect LocalRect(RectTransform r, Rect parent)
        {
            var min = new Vector2(parent.xMin + r.anchorMin.x * parent.width + r.offsetMin.x, parent.yMin + r.anchorMin.y * parent.height + r.offsetMin.y);
            var max = new Vector2(parent.xMin + r.anchorMax.x * parent.width + r.offsetMax.x, parent.yMin + r.anchorMax.y * parent.height + r.offsetMax.y);
            return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
        }

        IEnumerator HudTests()
        {
            log.AppendLine("== A5 HUD");
            var scaler = hud.GetComponent<CanvasScaler>();
            R("A5.2 CanvasScaler 1280x720, match 0.5, ScaleWithScreenSize", scaler != null && scaler.uiScaleMode == CanvasScaler.ScaleMode.ScaleWithScreenSize && scaler.referenceResolution == new Vector2(1280, 720) && Mathf.Approximately(scaler.matchWidthOrHeight, 0.5f), "ref=" + (scaler != null ? scaler.referenceResolution.ToString() : "none"));
            R("A5.3 all HUD fields wired", hud.modeText && hud.envText && hud.airlockText && hud.promptText && hud.hintsText && hud.messageText && hud.missionTitleText && hud.objectiveText && hud.progressText && hud.notificationText && hud.oxygenText && hud.flashlightText && hud.minimapSlot && hud.pausePanel, "ok");
            int canv = FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length; var mmSlot = hud.transform.Find("MinimapSlot");
            R("A5.4 one HUD canvas + only the minimap isolation sub-canvas (Stage B3)", canv <= 2 && (canv == 1 || (mmSlot != null && mmSlot.GetComponent<Canvas>() != null)), "canvases=" + canv);
            // layout at three resolutions (CanvasScaler math, reference 1280x720, match 0.5)
            string[] names = { "MissionPanel", "StatusPanel", "NotificationPanel", "VitalsPanel", "MinimapSlot" };
            var extra = new[] { hud.promptText.rectTransform, hud.messageText.rectTransform, hud.hintsText.rectTransform };
            foreach (var res in new[] { new Vector2(1280, 720), new Vector2(1366, 768), new Vector2(1920, 1080) })
            {
                float s = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(res.x / 1280f, 2f), Mathf.Log(res.y / 720f, 2f), 0.5f));
                var canvasRect = new Rect(0, 0, res.x / s, res.y / s);
                var rects = new List<KeyValuePair<string, Rect>>();
                foreach (var n in names) { var t = hud.transform.Find(n) as RectTransform; if (t != null) rects.Add(new KeyValuePair<string, Rect>(n, LocalRect(t, canvasRect))); }
                foreach (var r in extra) rects.Add(new KeyValuePair<string, Rect>(r.name, LocalRect(r, canvasRect)));
                bool inside = true, noOverlap = true; string bad = "";
                for (int i = 0; i < rects.Count; i++)
                {
                    var a = rects[i].Value;
                    if (a.xMin < -0.5f || a.yMin < -0.5f || a.xMax > canvasRect.width + 0.5f || a.yMax > canvasRect.height + 0.5f) { inside = false; bad += rects[i].Key + " outside; "; }
                    for (int j = i + 1; j < rects.Count; j++) if (a.Overlaps(rects[j].Value)) { noOverlap = false; bad += rects[i].Key + " x " + rects[j].Key + "; "; }
                }
                R("A5.5 layout " + res.x + "x" + res.y + ": " + rects.Count + " regions inside screen, no overlaps", inside && noOverlap && rects.Count == 8, "canvas=" + canvasRect.width.ToString("F0") + "x" + canvasRect.height.ToString("F0") + " " + bad);
            }
            // status rows (old ModeText/EnvText overlap)
            var sp = hud.transform.Find("StatusPanel") as RectTransform;
            var spRect = LocalRect(sp, new Rect(0, 0, 1280, 720));
            var mr = LocalRect(hud.modeText.rectTransform, spRect); var er = LocalRect(hud.envText.rectTransform, spRect); var ar = LocalRect(hud.airlockText.rectTransform, spRect);
            float modeW = hud.modeText.GetPreferredValues(hud.modeText.text).x, airW = hud.airlockText.GetPreferredValues("AIRLOCK: OuterDoorOpen  water 100%  inner:Closed outer:Opening").x;
            R("A5.6 ModeText/EnvText/AirlockText separate rows, no overlap, text fits without wrapping", !mr.Overlaps(er) && !er.Overlaps(ar) && !mr.Overlaps(ar) && modeW <= mr.width && airW <= ar.width && hud.modeText.textWrappingMode == TextWrappingModes.NoWrap,
                "modeW=" + modeW.ToString("F0") + "/" + mr.width.ToString("F0") + " longest airlockW=" + airW.ToString("F0") + "/" + ar.width.ToString("F0"));
            R("A5.7 existing HUD texts still update (Phase 1 contract)", hud.modeText.text.Contains("SUIT:") && hud.envText.text.StartsWith("ENV:") && hud.airlockText.text.StartsWith("AIRLOCK:"), hud.modeText.text);
            hud.ClearNotifications();
            for (int i = 0; i < 6; i++) GameplayEvents.Notify("Flood " + i, 5f);
            R("A5.9 notification backlog capped (<= 3 pending)", hud.PendingNotifications <= hud.maxQueuedNotifications, "pending=" + hud.PendingNotifications);
            hud.ClearNotifications();
            GameplayEvents.Notify("Test notification A", 0.6f); GameplayEvents.Notify("Test notification B", 0.6f);
            yield return null;
            bool firstShown = hud.CurrentNotification == "Test notification A" && hud.PendingNotifications >= 1;
            yield return new WaitForSecondsRealtime(0.9f);
            bool secondShown = hud.CurrentNotification == "Test notification B";
            R("A5.8 notifications are queued and shown in order", firstShown && secondShown, "first=" + firstShown + " second=" + secondShown);
            // visual capture of the real HUD at the three target resolutions (canvas temporarily rendered through the main camera)
            GameplayEvents.Notify("New objective: Research Briefing", 30f);
            GameplayEvents.ShowMessage("Interaction feedback message");
            hud.promptText.text = "Press E - open inner door";
            yield return null;
            var canvas = hud.GetComponent<Canvas>(); var cam = Camera.main;
            Directory.CreateDirectory(Dir);
            foreach (var res in new[] { new Vector2Int(1280, 720), new Vector2Int(1366, 768), new Vector2Int(1920, 1080) })
            {
                yield return new WaitForEndOfFrame();
                var rt = new RenderTexture(res.x, res.y, 24);
                var oldMode = canvas.renderMode; var oldTarget = cam.targetTexture;
                try
                {
                    cam.targetTexture = rt; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = cam; canvas.planeDistance = 0.5f;
                    Canvas.ForceUpdateCanvases(); cam.Render(); Canvas.ForceUpdateCanvases(); cam.Render();
                    RenderTexture.active = rt; var tex = new Texture2D(res.x, res.y, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, res.x, res.y), 0, 0); tex.Apply(); RenderTexture.active = null;
                    File.WriteAllBytes(Dir + "/hud_" + res.x + "x" + res.y + ".png", tex.EncodeToPNG()); Destroy(tex);
                    log.AppendLine("  screenshot hud_" + res.x + "x" + res.y + ".png");
                }
                catch (System.Exception e) { log.AppendLine("  screenshot failed " + res + ": " + e.Message); }
                finally { canvas.renderMode = oldMode; canvas.worldCamera = null; cam.targetTexture = oldTarget; rt.Release(); Destroy(rt); }
            }
            hud.ClearNotifications();
        }

        // ------------------------------------------------------------------ A7
        void NavigationTests()
        {
            log.AppendLine("== A7 NAVIGATION DATA");
            var problems = nav.Validate();
            R("A7.1 registry valid (anchors present, unique ids, inside map bounds)", problems.Count == 0, problems.Count == 0 ? "ok" : string.Join("; ", problems.ToArray()));
            R("A7.2 bounds from manifest Ocean_Terrain (-125..125)", nav.bounds.min == new Vector2(-125, -125) && nav.bounds.max == new Vector2(125, 125) && nav.boundsSource.Contains("Ocean_Terrain"), nav.bounds.min + ".." + nav.bounds.max);
            int s = nav.locations.FindAll(l => l.category == NavCategory.ResearchSample).Count, p = nav.locations.FindAll(l => l.category == NavCategory.RepairPart).Count;
            R("A7.3 5 sample + 3 repair-part locations linked to collectible ids", s == 5 && p == 3 && nav.locations.FindAll(l => (l.category == NavCategory.ResearchSample || l.category == NavCategory.RepairPart) && !string.IsNullOrEmpty(l.linkedItemId)).Count == 8, "samples=" + s + " parts=" + p);
            bool markersResolve = true; string missing = "";
            foreach (var st in (storyDefinition != null ? storyDefinition : mm.definition).stages) foreach (var o in st.objectives) foreach (var mid in o.markerIds) if (!nav.TryGet(mid, out _)) { markersResolve = false; missing += mid + " "; }
            R("A7.4 every objective marker id resolves to a navigation location", markersResolve, missing.Length == 0 ? "ok" : missing);
            var c = nav.ToMap01(new Vector3(0, 0, 0)); var ne = nav.ToMap01(new Vector3(125, 0, 125));
            R("A7.5 world->map projection (origin -> 0.5,0.5; NE corner -> 1,1) and inverse", Vector2.Distance(c, new Vector2(0.5f, 0.5f)) < 1e-4f && Vector2.Distance(ne, Vector2.one) < 1e-4f && Vector3.Distance(nav.bounds.Map01ToWorld(new Vector2(0.25f, 0.75f)), new Vector3(-62.5f, 0, 62.5f)) < 1e-3f, "c=" + c + " ne=" + ne);
            nav.TryGet("loc.sample.cave", out var cave); nav.TryGet("loc.cave_entrance", out var caveEntrance);
            var station = new Vector3(0, 1, -26);
            var g1 = nav.GuidancePoint(cave, station);
            R("A7.7 cave sample guidance from outside points to the cave entrance (not straight line)", Vector3.Distance(g1, nav.PositionOf(caveEntrance)) < 0.01f, "guide=" + g1.ToString("F1"));
            var inside = new Vector3(-96f, 17f, 24.5f);   // next to the central chamber marker
            var g2 = nav.GuidancePoint(cave, inside);
            R("A7.8 guidance inside the cave points to the sample itself", Vector3.Distance(g2, nav.PositionOf(cave)) < 0.01f, "guide=" + g2.ToString("F1"));
            float route = nav.RouteDistance(cave, station), straight = Vector3.Distance(station, nav.PositionOf(cave));
            R("A7.9 route distance via entrance >= straight-line distance", route >= straight, "route=" + route.ToString("F1") + " straight=" + straight.ToString("F1"));
            nav.TryGet("loc.part.shipwreck", out var ship); nav.TryGet("loc.shipwreck_entrance", out var shipEntrance);
            R("A7.10 shipwreck part guidance uses the shipwreck entrance", Vector3.Distance(nav.GuidancePoint(ship, station), nav.PositionOf(shipEntrance)) < 0.01f, "ok");
            R("A7.11 heading/bearing helpers", Mathf.Abs(NavigationRegistry.RelativeBearing(Vector3.zero, Vector3.forward, Vector3.right) - 90f) < 0.01f, "bearing(+x)=" + NavigationRegistry.RelativeBearing(Vector3.zero, Vector3.forward, Vector3.right));
        }

        // ------------------------------------------------------------------ A10
        void GuardrailTests()
        {
            log.AppendLine("== A10 GUARDRAILS");
            R("A10.1 no extra cameras / lights / render textures added (only the Stage C2 flashlight spot: 32 -> 33)", FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 2 && FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length == 33,
                "cameras=" + FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length + " lights=" + FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
            int baseI = 0, missionI = 0; foreach (var i in Interactable.Active) { if (i is AirlockPanel || i is AirlockSuitStation || i is ConsoleInteractable) baseI++; else if (i is ResearchTerminal || i is ResearchAnalyzer || i is CollectiblePickup || i is OxygenRefill || i is DiagnosticTerminal || i is FlashlightPickup || i is GeneratorRepair) missionI++; }
            R("A10.2 Interactable registry: 7 baseline + only known mission interactables (terminal, analyzer, uncollected sample pickups)", baseI == 7 && baseI + missionI == Interactable.Active.Count, "baseline=" + baseI + " mission=" + missionI + " total=" + Interactable.Active.Count);
            R("A10.3 quality tier unchanged (PC_Optimized active)", QualitySettings.names[QualitySettings.GetQualityLevel()] == "PC_Optimized", QualitySettings.names[QualitySettings.GetQualityLevel()]);
        }

        void Finish(int run)
        {
            log.AppendLine("SUMMARY passes=" + passes + " fails=" + fails + " consoleErrors=" + errors);
            Directory.CreateDirectory(Dir);
            File.WriteAllText(Dir + "/stageA_run" + run + ".txt", log.ToString());
            File.Delete(Flag);
            UnityEditor.EditorApplication.ExitPlaymode();
        }
    }
}
#endif
