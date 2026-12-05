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
    /// DEV ONLY. Stage B1 first-expedition tests. Started by Temp/ocean_playtest.flag containing "stageB1".
    /// Plays the whole expedition through the REAL interaction pipeline (PlayerInteractor + E via the PlayerInputReader test hook),
    /// the real airlock state machine and suit station. Moves between stations by teleport (NOT physical traversal).
    /// Results: Screenshots/StageB1/stageB1_runN.txt
    /// </summary>
    public class StageB1Tests : MonoBehaviour
    {
        const string Flag = "Temp/ocean_playtest.flag";
        const string Dir = "Screenshots/StageB1";
        readonly StringBuilder log = new StringBuilder();
        int passes, fails, errors;

        GameManager gm; MissionManager mm; InventoryManager inv; NavigationRegistry nav; GameplayHUD hud; PlayerController p; CharacterController cc;
        PlayerInputReader reader; PlayerInteractor interactor; AirlockController ac; ResearchTerminal terminal; ResearchAnalyzer analyzer; ResearchPanelUI panel;
        ObjectiveGuidance guidance; GuidanceIndicatorUI guideUi; ThirdPersonCamera cam;
        readonly List<CollectiblePickup> pickups = new List<CollectiblePickup>();
        readonly Dictionary<string, int> completions = new Dictionary<string, int>();
        int stageEvents;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!File.Exists(Flag) || File.ReadAllText(Flag).Trim() != "stageB1") return;
            new GameObject("StageB1Tests").AddComponent<StageB1Tests>();
        }

        void OnEnable() { Application.logMessageReceived += OnLog; GameplayEvents.ObjectiveCompleted += OnDone; GameplayEvents.MissionStageChanged += OnStage; }
        void OnDisable() { Application.logMessageReceived -= OnLog; GameplayEvents.ObjectiveCompleted -= OnDone; GameplayEvents.MissionStageChanged -= OnStage; }
        void OnLog(string c, string s, LogType t) { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) { errors++; log.AppendLine("  CONSOLE " + t + ": " + c); } }
        void OnDone(string id) { completions.TryGetValue(id, out var n); completions[id] = n + 1; }
        void OnStage(int i, string id) => stageEvents++;

        void R(string id, bool ok, string d) { if (ok) passes++; else fails++; log.AppendLine((ok ? "PASS " : "FAIL ") + id + " - " + d); }
        void Info(string s) => log.AppendLine("  " + s);

        // ------------------------------------------------------------------ helpers
        void Tp(Vector3 v) { cc.enabled = false; p.transform.position = v; cc.enabled = true; }
        IEnumerator Wait(float s) { yield return new WaitForSecondsRealtime(s); }
        IEnumerator PressE() { reader.TestPressInteract(); yield return null; yield return null; yield return new WaitForSecondsRealtime(0.15f); }
        IEnumerator PressG() { reader.TestPressToggle(); yield return null; yield return null; yield return new WaitForSecondsRealtime(0.4f); }
        IEnumerator Until(Func<bool> c, float timeout) { float t = 0; while (!c() && t < timeout) { t += Time.unscaledDeltaTime; yield return null; } }
        Vector3 Origin(Vector3 feet) => feet + Vector3.up * interactor.heightOffset;
        string Obj => mm.CurrentObjective != null ? mm.CurrentObjective.id : "(none)";
        string St() => p.Mode + "/" + p.Movement + "/" + p.Environment + " air=" + ac.State + " stage=" + mm.CurrentStageId + " obj=" + Obj + " pos=" + p.transform.position.ToString("F1");
        bool FreeCapsule(Vector3 feet) => !Physics.CheckCapsule(feet + Vector3.up * 0.35f, feet + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore);

        /// <summary>Searches a small floor grid for a standing spot from which 'target' is eligible (range + LOS).</summary>
        bool FindStandSpot(Interactable target, Vector3 center, float half, out Vector3 spot)
        {
            spot = Vector3.zero; float best = float.MaxValue;
            for (float x = -half; x <= half; x += 0.2f)
                for (float z = -half; z <= half; z += 0.2f)
                {
                    var f = new Vector3(center.x + x, 0.57f, center.z + z);
                    if (!FreeCapsule(f) || !target.IsEligible(p, Origin(f))) continue;
                    float d = Vector3.Distance(Origin(f), target.Point);
                    if (d < best) { best = d; spot = f; }
                }
            return best < float.MaxValue;
        }

        IEnumerator Start()
        {
            Application.runInBackground = true;
            yield return Wait(1.5f);
            gm = GameManager.Instance; mm = FindAnyObjectByType<MissionManager>(); inv = FindAnyObjectByType<InventoryManager>(); nav = FindAnyObjectByType<NavigationRegistry>();
            hud = FindAnyObjectByType<GameplayHUD>(); p = FindAnyObjectByType<PlayerController>(); cc = p.GetComponent<CharacterController>(); reader = p.GetComponent<PlayerInputReader>();
            interactor = p.GetComponent<PlayerInteractor>(); ac = FindAnyObjectByType<AirlockController>(); terminal = FindAnyObjectByType<ResearchTerminal>(); analyzer = FindAnyObjectByType<ResearchAnalyzer>();
            panel = FindAnyObjectByType<ResearchPanelUI>(); guidance = FindAnyObjectByType<ObjectiveGuidance>(); guideUi = FindAnyObjectByType<GuidanceIndicatorUI>(); cam = FindAnyObjectByType<ThirdPersonCamera>();
            pickups.AddRange(FindObjectsByType<CollectiblePickup>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            int run = 1; string cf = "Temp/stageB1_run.txt"; if (File.Exists(cf)) int.TryParse(File.ReadAllText(cf), out run); File.WriteAllText(cf, (run + 1).ToString());
            log.AppendLine("STAGE B1 TESTS run#" + run + " (real interaction pipeline via E test hook + real airlock; teleport between stations - NOT physical traversal, NOT physical keyboard)");
            R("B0 systems wired", gm && mm && inv && nav && hud && terminal && analyzer && panel && guidance && guideUi && pickups.Count == 5 && FindAnyObjectByType<StoryProgressBridge>() != null,
                "pickups=" + pickups.Count + " terminal=" + (terminal != null) + " analyzer=" + (analyzer != null) + " panel=" + (panel != null));
            if (!(gm && mm && inv && terminal && analyzer && panel && pickups.Count == 5)) { Finish(run); yield break; }
            int baseSubs = GameplayEvents.StageASubscriberCount;

            yield return LabStart();
            Layout();
            yield return Terminal();
            yield return Departure();
            yield return Collection();
            yield return ReturnTrip();
            yield return Analyzer();

            log.AppendLine("== B9 LIFECYCLE");
            R("B9.1 event listeners unchanged during the run (no leaks)", GameplayEvents.StageASubscriberCount == baseSubs, "now=" + GameplayEvents.StageASubscriberCount + " start=" + baseSubs);
            R("B9.2 HUD message listener count 1", GameplayEvents.MessageSubscriberCount == 1, "subs=" + GameplayEvents.MessageSubscriberCount);
            R("B9.3 single GameManager, Playing, no modal left open, timeScale 1", FindObjectsByType<GameManager>(FindObjectsSortMode.None).Length == 1 && gm.State == GameState.Playing && !gm.IsModalOpen && Time.timeScale == 1f, "state=" + gm.State + " modals=" + gm.ModalCount);
            R("B9.4 zero console errors", errors == 0, "errors=" + errors);
            Finish(run);
        }

        // ------------------------------------------------------------------ B1 lab start
        IEnumerator LabStart()
        {
            log.AppendLine("== B1 LAB START");
            var spawn = gm.playerSpawn;
            R("B1.1 Scientist spawns at the laboratory marker (dry station, walking)", spawn != null && spawn.name == "PlayerSpawn_Lab" && Vector3.Distance(Flat(p.transform.position), Flat(spawn.position)) < 0.6f &&
                p.Mode == PlayerMode.Lab && p.Movement == MovementMode.Walking && p.Environment == PlayerEnvironment.DryStation && p.transform.position.x < -8.2f, St());
            R("B1.2 HUD: MISSION: INITIAL RESEARCH / Check the research terminal.", hud.missionTitleText.text == "MISSION: INITIAL RESEARCH" && hud.objectiveText.text == "Check the research terminal.", "'" + hud.missionTitleText.text + "' / '" + hud.objectiveText.text + "'");
            // bypass prevention: airlock entry before the briefing does not progress, samples cannot be collected
            var saved = p.transform.position;
            Tp(new Vector3(0.8f, .57f, -12.5f)); yield return Wait(0.6f);
            bool samplesLocked = true; foreach (var pk in pickups) if (pk.CanInteract(p)) samplesLocked = false;
            R("B1.3 briefing cannot be bypassed: standing in the airlock keeps stage 0; samples not collectable", mm.StageIndex == 0 && samplesLocked && !mm.IsObjectiveComplete("exp1.enter_airlock"), St());
            Tp(saved); yield return Wait(0.4f);
        }
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        static Rect LocalRect(RectTransform r, Rect parent) => Rect.MinMaxRect(parent.xMin + r.anchorMin.x * parent.width + r.offsetMin.x, parent.yMin + r.anchorMin.y * parent.height + r.offsetMin.y, parent.xMin + r.anchorMax.x * parent.width + r.offsetMax.x, parent.yMin + r.anchorMax.y * parent.height + r.offsetMax.y);

        void Layout()
        {
            log.AppendLine("== B7 HUD LAYOUT");
            string[] names = { "MissionPanel", "StatusPanel", "NotificationPanel", "VitalsPanel", "MinimapSlot", "GuidancePanel" };
            var extra = new[] { hud.promptText.rectTransform, hud.messageText.rectTransform, hud.hintsText.rectTransform };
            foreach (var res in new[] { new Vector2(1280, 720), new Vector2(1366, 768), new Vector2(1920, 1080) })
            {
                float s = Mathf.Pow(2f, Mathf.Lerp(Mathf.Log(res.x / 1280f, 2f), Mathf.Log(res.y / 720f, 2f), 0.5f));
                var cr = new Rect(0, 0, res.x / s, res.y / s);
                var rects = new List<KeyValuePair<string, Rect>>();
                foreach (var n in names) { var t = hud.transform.Find(n) as RectTransform; if (t != null) rects.Add(new KeyValuePair<string, Rect>(n, LocalRect(t, cr))); }
                foreach (var r in extra) rects.Add(new KeyValuePair<string, Rect>(r.name, LocalRect(r, cr)));
                string bad = "";
                for (int i = 0; i < rects.Count; i++) { var a = rects[i].Value; if (a.xMin < 0 || a.yMin < 0 || a.xMax > cr.width || a.yMax > cr.height) bad += rects[i].Key + " outside; "; for (int j = i + 1; j < rects.Count; j++) if (a.Overlaps(rects[j].Value)) bad += rects[i].Key + " x " + rects[j].Key + "; "; }
                R("B7.1 layout " + res.x + "x" + res.y + ": " + rects.Count + " HUD regions (incl. guidance) inside screen, no overlaps", rects.Count == 9 && bad.Length == 0, bad.Length == 0 ? "ok" : bad);
            }
            float titleW = hud.missionTitleText.rectTransform.rect.width; string longest = ""; float lw = 0f;
            foreach (var st in mm.definition.stages) { var t = "MISSION: " + st.title.ToUpperInvariant(); float w = hud.missionTitleText.GetPreferredValues(t).x; if (w > lw) { lw = w; longest = t; } }
            R("B7.2 every story stage title fits the mission title box (no truncation)", lw <= titleW, "longest='" + longest + "' " + lw.ToString("F0") + "/" + titleW.ToString("F0") + " px");
        }

        // ------------------------------------------------------------------ B2 terminal
        IEnumerator Terminal()
        {
            log.AppendLine("== B2 RESEARCH TERMINAL");
            bool found = FindStandSpot(terminal, terminal.Point + new Vector3(-1.2f, 0f, 0f), 1.4f, out var spot);
            R("B2.1 a free standing spot in the lab can use the terminal (range + LOS)", found, "spot=" + spot.ToString("F2") + " point=" + terminal.Point.ToString("F2"));
            var controlSide = Origin(new Vector3(-7.2f, 0.57f, -3.8f));
            R("B2.2 terminal NOT usable through the control-room wall", Vector3.Distance(controlSide, terminal.Point) <= terminal.radius && !terminal.IsEligible(p, controlSide), "dist=" + Vector3.Distance(controlSide, terminal.Point).ToString("F2"));
            Tp(spot); yield return Wait(0.5f);
            R("B2.3 prompt shown for the terminal", interactor.Current == terminal && hud.promptText.text.Contains("research terminal"), "current=" + (interactor.Current ? interactor.Current.name : "none") + " prompt='" + hud.promptText.text + "'");
            yield return PressE(); yield return null;
            R("B2.4 E opens the Marine Research System (modal, cursor free, gameplay input off)", panel.IsOpen && gm.IsModalOpenFor(ResearchTerminal.ModalKey) && Cursor.lockState == CursorLockMode.None && !reader.MapEnabled,
                "open=" + panel.IsOpen + " cursor=" + Cursor.lockState + " map=" + reader.MapEnabled);
            string body = panel.bodyText.text;
            R("B2.5 content: header/title, Awaiting Samples, Required 5, Collected 0/5, primary objective", panel.headerText.text == "OCEAN SECRETS" && panel.titleText.text == "MARINE RESEARCH SYSTEM" && body.Contains("Awaiting Samples") && body.Contains("Required Specimens:</color>  5") && body.Contains("0 / 5") && body.Contains("Collect five research samples"),
                body.Replace("\n", " | "));
            R("B2.6 briefing not complete while the panel is still open", mm.StageIndex == 0, "stage=" + mm.StageIndex);
            yield return ShotHud("terminal_panel");
            panel.closeButton.onClick.Invoke(); yield return null; yield return null;
            R("B2.7 Close button closes panel, frees modal, briefing complete -> 'Put on your diving suit'", !panel.IsOpen && !gm.IsModalOpen && reader.MapEnabled && mm.CurrentStageId == "exp1_prepare" && hud.objectiveText.text.StartsWith("Put on your diving suit"),
                "stage=" + mm.CurrentStageId + " obj='" + hud.objectiveText.text + "'");
            yield return Wait(0.2f);
            yield return PressE(); yield return null;
            bool reopened = panel.IsOpen;
            reader.TestPressPause(); yield return null; yield return null; yield return null;
            R("B2.8 terminal re-opens; Esc closes it (no pause), no second briefing completion", reopened && !panel.IsOpen && gm.State == GameState.Playing && completions.ContainsKey("brief.terminal") && completions["brief.terminal"] == 1 && mm.CurrentStageId == "exp1_prepare",
                "reopened=" + reopened + " state=" + gm.State + " briefCompletions=" + (completions.ContainsKey("brief.terminal") ? completions["brief.terminal"] : 0));
            yield return Wait(0.3f);
            R("B2.9 cursor re-locked after closing", Cursor.lockState == CursorLockMode.Locked, "cursor=" + Cursor.lockState);
        }

        // ------------------------------------------------------------------ B3 suit + airlock
        IEnumerator Departure()
        {
            log.AppendLine("== B3 SUIT + AIRLOCK OBJECTIVES");
            Tp(new Vector3(1.6f, .57f, -8.5f)); yield return Wait(0.4f); yield return PressE();
            yield return Until(() => ac.inner.State == AirlockDoor.DoorState.Open, 5f);
            R("B3.1 still 'go to the airlock' while in the hub (inner door open)", Obj == "exp1.enter_airlock", St());
            Tp(new Vector3(0.8f, .57f, -11.0f)); yield return Wait(0.6f);
            R("B3.2 entering the chamber completes exp1.enter_airlock -> 'Close the inner airlock door.'", mm.IsObjectiveComplete("exp1.enter_airlock") && Obj == "exp1.close_inner" && hud.objectiveText.text == "Close the inner airlock door.", St());
            Tp(new Vector3(-2.5f, .57f, -12f)); yield return Wait(0.4f); yield return PressE(); yield return Wait(0.3f);
            R("B3.3 suit refused while the inner door is open (existing safety rule) and objective order kept", p.Mode == PlayerMode.Lab && Obj == "exp1.close_inner", St());
            Tp(new Vector3(2.4f, .57f, -10.8f)); yield return Wait(0.4f); yield return PressE(); yield return Until(() => ac.State == AirlockState.DryReady, 5f); yield return Wait(0.4f);
            R("B3.4 inner door closed from inside -> 'Put on your diving suit.'", mm.IsObjectiveComplete("exp1.close_inner") && Obj == "exp1.suit" && hud.objectiveText.text == "Put on your diving suit.", St());
            Tp(new Vector3(-2.5f, .57f, -12f)); yield return Wait(0.4f); yield return PressE(); yield return Wait(0.4f);
            R("B3.5 suit on -> 'Flood the airlock chamber.'", p.Mode == PlayerMode.Diver && mm.IsObjectiveComplete("exp1.suit") && Obj == "exp1.flood", St());
            Tp(new Vector3(3.0f, .57f, -13f)); yield return Wait(0.4f); yield return PressE();
            yield return Wait(2.0f);
            R("B3.6 objective not complete while flooding (only when fully flooded)", (ac.State == AirlockState.Flooding || ac.State == AirlockState.Sealed) && Obj == "exp1.flood", St());
            yield return Until(() => ac.State == AirlockState.WetReady, 12f); yield return Wait(0.4f);
            R("B3.7 fully flooded -> 'Open the outer gate.'", mm.IsObjectiveComplete("exp1.flood") && Obj == "exp1.open_outer", St());
            Tp(new Vector3(2.4f, p.transform.position.y, -16.3f)); yield return Wait(0.5f); yield return PressE();
            yield return Until(() => ac.State == AirlockState.OuterDoorOpen, 5f); yield return Wait(0.4f);
            R("B3.8 outer gate opening -> 'Swim out into the ocean.'", mm.IsObjectiveComplete("exp1.open_outer") && Obj == "exp1.exit", St());
            yield return Until(() => ac.outer.State == AirlockDoor.DoorState.Open, 5f);
            Tp(new Vector3(0f, 2.3f, -22.5f)); yield return Wait(0.5f);
            if (p.Movement == MovementMode.Walking) yield return PressG();
            yield return Wait(0.6f);
            R("B3.9 in the open ocean -> MISSION: UNDERWATER EXPEDITION / Collect 5 research samples. / 0 / 5", mm.CurrentStageId == "exp1_collect" && hud.missionTitleText.text == "MISSION: UNDERWATER EXPEDITION" && hud.objectiveText.text == "Collect 5 research samples." && hud.progressText.text == "0 / 5",
                St() + " | '" + hud.missionTitleText.text + "' '" + hud.progressText.text + "'");
            int order = 0; foreach (var id in new[] { "exp1.enter_airlock", "exp1.close_inner", "exp1.suit", "exp1.flood", "exp1.open_outer", "exp1.exit" }) if (completions.ContainsKey(id) && completions[id] == 1) order++;
            R("B3.10 all six preparation objectives completed exactly once", order == 6, "completed once=" + order + "/6");
        }

        // ------------------------------------------------------------------ B4 collection + guidance
        IEnumerator Collection()
        {
            log.AppendLine("== B4 SAMPLES + GUIDANCE");
            guidance.Refresh(); yield return null; yield return null;
            R("B4.1 guidance shows the nearest sample with distance", guidance.HasTarget && guidance.Target.category == NavCategory.ResearchSample && guideUi.root.activeSelf && guideUi.labelText.text.StartsWith("TARGET: ") && guideUi.targetText.text.StartsWith("DISTANCE: "),
                guidance.HasTarget ? guidance.Target.id + " " + guideUi.targetText.text : "no target");
            yield return ShotHud("expedition_hud");
            nav.TryGet("loc.sample.cave", out var caveLoc);
            var caveWp = nav.GuidanceWaypoint(caveLoc, p.transform.position);
            R("B4.2 cave sample from outside routes via the cave entrance", caveWp != null && caveWp.name == "Cave_Entrance_Marker", caveWp != null ? caveWp.name : "none");

            // invalid attempts on the shipwreck sample (inside the hull)
            var ship = pickups.Find(x => x.Item.itemId == "sample.shipwreck");
            var far = ship.approachPosition + (ship.approachPosition - ship.Point).normalized * 6f;
            R("B4.3 out-of-range pickup refused", !ship.IsEligible(p, far), "dist=" + Vector3.Distance(far, ship.Point).ToString("F1"));
            bool wallSpotFound = false; Vector3 wallSpot = Vector3.zero;
            for (int a = 0; a < 36 && !wallSpotFound; a++)
                for (float r = 1.4f; r <= ship.radius - 0.2f && !wallSpotFound; r += 0.4f)
                    for (float h = -0.6f; h <= 1.8f && !wallSpotFound; h += 0.6f)
                    {
                        var c = ship.Point + Quaternion.Euler(0f, a * 10f, 0f) * Vector3.forward * r + Vector3.up * h;
                        if (Physics.CheckSphere(c, 0.42f, ~0, QueryTriggerInteraction.Ignore)) continue;
                        if (!Interactable.HasLineOfSight(c, ship.Point, null)) { wallSpotFound = true; wallSpot = c; }
                    }
            if (wallSpotFound)
            {
                Tp(wallSpot - Vector3.up * interactor.heightOffset); yield return Wait(0.3f);
                bool eligible = ship.IsEligible(p, Origin(p.transform.position));
                yield return PressE();
                R("B4.4 pickup through a wall refused (in range, no line of sight)", !eligible && !ship.Item.IsCollected, "spot=" + wallSpot.ToString("F1") + " dist=" + Vector3.Distance(wallSpot, ship.Point).ToString("F1"));
            }
            else Info("NOT TESTED B4.4 through-wall: no free in-range spot without line of sight found around the shipwreck sample");

            int collected = 0; var visited = new List<string>();
            for (int k = 0; k < 5; k++)
            {
                guidance.Refresh();
                if (!guidance.HasTarget) break;
                // nearest uncollected by route distance, computed independently
                string expect = null; float best = float.MaxValue;
                foreach (var pk in pickups)
                {
                    if (pk.Item.IsCollected) continue;
                    nav.TryGet(pk.Item.navigationId, out var l); float d = nav.RouteDistance(l, p.transform.position);
                    if (d < best) { best = d; expect = l.id; }
                }
                bool nearestOk = guidance.Target.id == expect;
                var target = pickups.Find(x => x.Item.navigationId == guidance.Target.id);
                reachMode = "none";
                yield return Reach(target);
                string mode = reachMode;
                bool current = interactor.Current == target;
                int before = inv.CountOf(ItemCategory.ResearchSample);
                yield return PressE(); yield return null;
                bool ok = target.Item.IsCollected && inv.CountOf(ItemCategory.ResearchSample) == before + 1 && !target.gameObject.activeSelf;
                if (ok) { collected++; visited.Add(target.Item.itemId); }
                R("B4.5." + (k + 1) + " collect " + target.Item.itemId + " with E (nearest-target guidance " + (nearestOk ? "ok" : "MISMATCH") + ")", ok && current && nearestOk,
                    "mode=" + mode + " current=" + (interactor.Current ? interactor.Current.name : "none") + " held=" + inv.CountOf(ItemCategory.ResearchSample) + " hud='" + hud.progressText.text + "' " + St());
                if (k == 0 && ok)      // duplicate checks only after a genuine E pickup (Interact() bypasses range/LOS)
                {
                    target.Interact(p);
                    bool dupItem = target.Item.Collect(inv);
                    bool dupInv = inv.TryAdd(target.Item.itemId, ItemCategory.ResearchSample);
                    R("B4.6 duplicate pickup rejected (interactable, item, inventory)", !dupItem && !dupInv && inv.CountOf(ItemCategory.ResearchSample) == 1 && !target.CanInteract(p), "held=" + inv.CountOf(ItemCategory.ResearchSample));
                    yield return null;
                    R("B4.7 HUD counter 1 / 5 and pickup notification", hud.progressText.text == "1 / 5" && (hud.CurrentNotification.Contains("Collected") || hud.PendingNotifications > 0), "'" + hud.progressText.text + "' note='" + hud.CurrentNotification + "'");
                    guidance.Refresh();
                    R("B4.8 guidance switches to another uncollected sample", guidance.HasTarget && guidance.Target.linkedItemId != target.Item.itemId && !nav.IsCollected(guidance.Target), guidance.HasTarget ? guidance.Target.id : "none");
                }
            }
            R("B4.9 all five samples collected once each", collected == 5 && inv.CountOf(ItemCategory.ResearchSample) == 5 && new HashSet<string>(visited).Count == 5, "collected=" + collected + " " + string.Join(",", visited.ToArray()));
            var sampleObj = mm.definition.stages.Find(s => s.id == "exp1_collect").objectives[0];
            R("B4.10 progress capped at 5/5, objective completed once, stage -> exp1_return", mm.GetProgress(sampleObj) == 5 && completions.ContainsKey("exp1.samples") && completions["exp1.samples"] == 1 && mm.CurrentStageId == "exp1_return" && hud.objectiveText.text == "Return to the research station.",
                "progress=" + mm.GetProgress(sampleObj) + " obj='" + hud.objectiveText.text + "'");
            guidance.Refresh();
            R("B4.11 guidance now points back to the station entrance", guidance.HasTarget && guidance.Target.id == "loc.station_entrance", guidance.HasTarget ? guidance.Target.id : "none");
        }

        string reachMode;
        /// <summary>
        /// Approaches like a player would and stops at the first strategy where the pickup becomes the interactor's current target:
        /// 1) swim directly above the item (seabed clearance applies), 2) walk on the item's floor next to it (G to walk),
        /// 3) the reachability tool's free-space approach cell (swim, then walk).
        /// </summary>
        IEnumerator Reach(CollectiblePickup target)
        {
            var P = target.Point; var rend = target.GetComponent<Renderer>();
            float floorY = rend != null ? rend.bounds.min.y : P.y - 0.3f;
            // 1) swim above
            Tp(new Vector3(P.x, P.y + 1.4f, P.z)); yield return Wait(0.3f);
            if (p.Movement == MovementMode.Walking) yield return PressG();
            yield return Wait(1.2f);
            if (interactor.Current == target) { reachMode = "swim-above y=" + p.transform.position.y.ToString("F1"); yield break; }
            // 2) walk next to it on its floor
            bool walkTried = false;
            for (float r = 0.7f; r <= 1.9f && !walkTried; r += 0.3f)
                for (int a = 0; a < 16 && !walkTried; a++)
                {
                    var f = new Vector3(P.x, floorY + 0.02f, P.z) + Quaternion.Euler(0f, a * 22.5f, 0f) * Vector3.forward * r;
                    if (Physics.CheckCapsule(f + Vector3.up * 0.6f, f + Vector3.up * 1.4f, 0.37f, ~0, QueryTriggerInteraction.Ignore)) continue;
                    if (!Physics.Raycast(f + Vector3.up * 0.3f, Vector3.down, 0.6f, ~0, QueryTriggerInteraction.Ignore)) continue;   // needs a floor
                    if (!target.IsEligible(p, Origin(f))) continue;
                    walkTried = true;
                    Tp(f + Vector3.up * 0.05f); yield return Wait(0.3f);
                    if (p.Movement == MovementMode.Swimming) yield return PressG();
                    yield return Wait(1.0f);
                    if (interactor.Current == target) { reachMode = "walk-beside r=" + r.ToString("F1") + " (" + p.Movement + ")"; yield break; }

                }

            // 3) reachability approach cell
            Tp(target.approachPosition - Vector3.up * interactor.heightOffset); yield return Wait(1.0f);
            if (interactor.Current == target) { reachMode = "approach-cell (" + p.Movement + ")"; yield break; }
            yield return PressG(); yield return Wait(1.0f);
            if (interactor.Current == target) { reachMode = "approach-cell (" + p.Movement + ")"; yield break; }
            reachMode = "FAILED all strategies, last pos " + p.transform.position.ToString("F1") + " " + p.Movement;
        }

        // ------------------------------------------------------------------ B5 return
        IEnumerator ReturnTrip()
        {
            log.AppendLine("== B5 RETURN THROUGH THE AIRLOCK");
            R("B5.1 analyzer refuses deposit before returning (objective not open)", !analyzer.Deposit() && !analyzer.Deposited, St());
            if (p.Movement == MovementMode.Walking) { Tp(new Vector3(0f, 2.3f, -22.5f)); yield return Wait(0.4f); yield return PressG(); }
            Tp(new Vector3(0.8f, 2.0f, -14.0f)); yield return Wait(0.6f);
            R("B5.2 back in the flooded chamber: objective still 'Return to the research station.'", p.Environment == PlayerEnvironment.FloodedAirlock && Obj == "ret.station", St());
            Tp(new Vector3(2.4f, p.transform.position.y, -16.3f)); yield return Wait(0.5f); yield return PressE();
            yield return Until(() => ac.State == AirlockState.WetReady, 6f);
            Tp(new Vector3(3.0f, p.transform.position.y, -13.2f)); yield return Wait(0.5f); yield return PressE();
            yield return Until(() => ac.State == AirlockState.DryReady, 14f); yield return Wait(1.0f);
            R("B5.3 outer gate closed + chamber drained through the normal airlock sequence", ac.State == AirlockState.DryReady && ac.Fill < 0.001f, St());
            Tp(new Vector3(-2.5f, .57f, -12f)); yield return Wait(0.5f); yield return PressE(); yield return Wait(0.3f);
            R("B5.4 suit removed in the dry chamber; objective still 'return to station' (sequential)", p.Mode == PlayerMode.Lab && Obj == "ret.station", St());
            Tp(new Vector3(2.4f, .57f, -10.8f)); yield return Wait(0.4f); yield return PressE();
            yield return Until(() => ac.inner.State == AirlockDoor.DoorState.Open, 5f);
            Tp(new Vector3(0.3f, .57f, -8.0f)); yield return Wait(0.8f);
            R("B5.5 dry station + suit off -> 'Return to the laboratory and deposit the samples.'", p.Environment == PlayerEnvironment.DryStation && mm.IsObjectiveComplete("ret.station") && mm.IsObjectiveComplete("ret.suit_off") && Obj == "ret.deposit" && hud.objectiveText.text == "Return to the laboratory and deposit the samples.", St());
            Tp(new Vector3(1.6f, .57f, -8.5f)); yield return Wait(0.4f); yield return PressE(); yield return Until(() => ac.State == AirlockState.DryReady, 5f);
        }

        // ------------------------------------------------------------------ B6 analyzer
        IEnumerator Analyzer()
        {
            log.AppendLine("== B6 RESEARCH ANALYZER");
            bool found = FindStandSpot(analyzer, analyzer.Point + new Vector3(-0.9f, 0f, 0f), 1.0f, out var spot);
            R("B6.1 a free standing spot in the lab can use the analyzer", found, "spot=" + spot.ToString("F2"));
            Tp(spot); yield return Wait(0.5f);
            R("B6.2 analyzer prompt offers the deposit", interactor.Current == analyzer && hud.promptText.text.Contains("deposit 5 samples"), "prompt='" + hud.promptText.text + "'");
            yield return PressE(); yield return null;
            R("B6.3 deposit: panel SPECIMENS RECEIVED: 5/5 + ANALYSIS READY", panel.IsOpen && panel.titleText.text == "SPECIMENS RECEIVED: 5/5" && panel.bodyText.text.Contains("ANALYSIS READY"), "title='" + panel.titleText.text + "'");
            bool records = true; foreach (var pk in pickups) if (!inv.HasCollected(pk.Item.itemId)) records = false;
            R("B6.4 samples consumed by the analyzer but collection records kept", inv.CountOf(ItemCategory.ResearchSample) == 0 && records && analyzer.DepositCount == 1, "held=" + inv.CountOf(ItemCategory.ResearchSample) + " records=" + records);
            yield return ShotHud("analyzer_panel");
            R("B6.5 mission advanced to 'analysis' (ready for Stage C); deposit objective completed once", mm.CurrentStageId == "analysis" && completions.ContainsKey("ret.deposit") && completions["ret.deposit"] == 1, "stage=" + mm.CurrentStageId);
            R("B6.6 no premature power failure", gm.Power == PowerState.Normal && !mm.HasFlag("analysis.interrupted"), "power=" + gm.Power);
            panel.closeButton.onClick.Invoke(); yield return null; yield return Wait(0.3f);
            yield return PressE(); yield return null;
            R("B6.7 second use never deposits again (Stage C: it starts the analysis)", panel.IsOpen && analyzer.DepositCount == 1 && panel.titleText.text == "RESEARCH ANALYSIS", "deposits=" + analyzer.DepositCount + " title=" + panel.titleText.text);
            panel.closeButton.onClick.Invoke(); yield return null; yield return Wait(0.2f);
            yield return ShotHud("analysis_ready");
        }

        IEnumerator ShotHud(string name)
        {
            yield return new WaitForEndOfFrame();
            var canvas = hud.GetComponent<Canvas>(); var camC = Camera.main; Directory.CreateDirectory(Dir);
            foreach (var res in new[] { new Vector2Int(1280, 720), new Vector2Int(1366, 768), new Vector2Int(1920, 1080) })
            {
                var rt = new RenderTexture(res.x, res.y, 24); var oldMode = canvas.renderMode;
                try
                {
                    camC.targetTexture = rt; canvas.renderMode = RenderMode.ScreenSpaceCamera; canvas.worldCamera = camC; canvas.planeDistance = 0.5f;
                    Canvas.ForceUpdateCanvases(); camC.Render(); Canvas.ForceUpdateCanvases(); camC.Render();
                    RenderTexture.active = rt; var tex = new Texture2D(res.x, res.y, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, res.x, res.y), 0, 0); tex.Apply(); RenderTexture.active = null;
                    File.WriteAllBytes(Dir + "/" + name + "_" + res.x + "x" + res.y + ".png", tex.EncodeToPNG()); Destroy(tex);
                }
                finally { canvas.renderMode = oldMode; canvas.worldCamera = null; camC.targetTexture = null; rt.Release(); Destroy(rt); }
            }
        }

        void Finish(int run)
        {
            log.AppendLine("SUMMARY passes=" + passes + " fails=" + fails + " consoleErrors=" + errors);
            Directory.CreateDirectory(Dir);
            File.WriteAllText(Dir + "/stageB1_run" + run + ".txt", log.ToString());
            File.Delete(Flag);
            UnityEditor.EditorApplication.ExitPlaymode();
        }
    }
}
#endif
