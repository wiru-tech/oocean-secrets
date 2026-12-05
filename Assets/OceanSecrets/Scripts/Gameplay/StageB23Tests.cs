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
    /// DEV ONLY. Stage B2 (oxygen) + B3 (navigation map) tests. Flag "stageB23". Drives systems via APIs, UI button onClick and
    /// PlayerInputReader test hooks (NOT physical keyboard/mouse). Teleports between places (NOT traversal).
    /// Results: Screenshots/StageB23/stageB23_runN.txt
    /// </summary>
    public class StageB23Tests : MonoBehaviour
    {
        const string Flag = "Temp/ocean_playtest.flag";
        const string Dir = "Screenshots/StageB23";
        readonly StringBuilder log = new StringBuilder();
        int passes, fails, errors;

        GameManager gm; MissionManager mm; InventoryManager inv; NavigationRegistry nav; GameplayHUD hud; PlayerController p; CharacterController cc;
        PlayerInputReader reader; PlayerInteractor interactor; AirlockController ac; OxygenManager ox; OxygenHUD oxHud; NavigationMapUI map; ObjectiveGuidance guidance; GuidanceIndicatorUI guideUi;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!File.Exists(Flag) || File.ReadAllText(Flag).Trim() != "stageB23") return;
            new GameObject("StageB23Tests").AddComponent<StageB23Tests>();
        }

        void OnEnable() { Application.logMessageReceived += OnLog; }
        void OnDisable() { Application.logMessageReceived -= OnLog; }
        void OnLog(string c, string s, LogType t) { if (t == LogType.Error || t == LogType.Exception || t == LogType.Assert) { errors++; log.AppendLine("  CONSOLE " + t + ": " + c); } }
        void R(string id, bool ok, string d) { if (ok) passes++; else fails++; log.AppendLine((ok ? "PASS " : "FAIL ") + id + " - " + d); }

        void Tp(Vector3 v) { cc.enabled = false; p.transform.position = v; cc.enabled = true; }
        IEnumerator Wait(float s) { yield return new WaitForSecondsRealtime(s); }
        IEnumerator Frames(int n) { for (int i = 0; i < n; i++) yield return null; }
        string St() => p.Mode + "/" + p.Movement + "/" + p.Environment + " air=" + ac.State + " O2=" + (ox.Normalized * 100f).ToString("F1") + "% stage=" + mm.CurrentStageId + " pos=" + p.transform.position.ToString("F1");

        IEnumerator Start()
        {
            Application.runInBackground = true;
            yield return Wait(1.5f);
            gm = GameManager.Instance; mm = FindAnyObjectByType<MissionManager>(); inv = FindAnyObjectByType<InventoryManager>(); nav = FindAnyObjectByType<NavigationRegistry>();
            hud = FindAnyObjectByType<GameplayHUD>(); p = FindAnyObjectByType<PlayerController>(); cc = p.GetComponent<CharacterController>(); reader = p.GetComponent<PlayerInputReader>();
            interactor = p.GetComponent<PlayerInteractor>(); ac = FindAnyObjectByType<AirlockController>(); ox = FindAnyObjectByType<OxygenManager>(); oxHud = FindAnyObjectByType<OxygenHUD>();
            map = FindAnyObjectByType<NavigationMapUI>(); guidance = FindAnyObjectByType<ObjectiveGuidance>(); guideUi = FindAnyObjectByType<GuidanceIndicatorUI>();
            int run = 1; string cf = "Temp/stageB23_run.txt"; if (File.Exists(cf)) int.TryParse(File.ReadAllText(cf), out run); File.WriteAllText(cf, (run + 1).ToString());
            log.AppendLine("STAGE B2+B3 TESTS run#" + run + " (API/UI-onClick/test hooks; teleports; NOT physical keyboard/mouse, NOT traversal)");
            R("S0 systems wired", gm && mm && inv && nav && ox && oxHud && map && guidance && guideUi && ox.retryButton && map.fullRoot && map.minimapMap && map.mapSprite != null,
                "ox=" + (ox != null) + " map=" + (map != null) + " sprite=" + (map != null && map.mapSprite != null));
            if (!(gm && mm && ox && map && guidance)) { Finish(run); yield break; }
            int baseSubs = GameplayEvents.StageASubscriberCount;

            // reach the expedition state quickly via mission flags/conditions already covered by Stage B1 (terminal + airlock tests)
            mm.ReportFlag("terminal.research_checked");
            yield return Oxygen();
            yield return Map();
            yield return Depletion();

            R("Z1 listeners unchanged (no leaks)", GameplayEvents.StageASubscriberCount == baseSubs, "now=" + GameplayEvents.StageASubscriberCount + " start=" + baseSubs);
            R("Z2 zero console errors", errors == 0, "errors=" + errors);
            Finish(run);
        }

        // ------------------------------------------------------------------ B2
        IEnumerator Oxygen()
        {
            log.AppendLine("== B2 OXYGEN");
            R("O1 starts full (12 min capacity)", Mathf.Approximately(ox.capacitySeconds, 720f) && ox.IsFull, St());
            yield return Wait(1.2f);
            R("O2 no drain for the Scientist in the dry lab; HUD shows SAFE", ox.IsFull && !ox.IsDraining && oxHud.Text.Contains("100 %") && oxHud.Text.Contains("SAFE"), oxHud.Text);
            p.TrySetAppearance(PlayerMode.Diver, out _);
            yield return Wait(0.6f);
            R("O3 diver in the dry station: still no drain", !ox.IsDraining && ox.IsFull, St());
            Tp(new Vector3(0f, 2.3f, -24f)); yield return Wait(0.4f);
            if (p.Movement == MovementMode.Walking) { reader.TestPressToggle(); yield return Wait(0.6f); }
            float s0 = ox.Seconds; yield return Wait(2.0f); float used = s0 - ox.Seconds;
            R("O4 drains in the open ocean (~1 s per s)", ox.IsDraining && used > 1.5f && used < 2.6f, "used=" + used.ToString("F2") + " " + St());
            gm.Pause(); float sp = ox.Seconds; yield return Wait(1.0f);
            R("O5 pause stops consumption", Mathf.Approximately(sp, ox.Seconds) && !ox.IsDraining, "delta=" + (sp - ox.Seconds).ToString("F3"));
            gm.Resume(); yield return Frames(2);
            int low0 = ox.LowWarnings, crit0 = ox.CriticalWarnings;
            ox.SetNormalized(0.29f); yield return Wait(0.5f); ox.SetNormalized(0.28f); yield return Frames(2);
            R("O6 low warning once at 30 % (no spam), bar amber", ox.LowWarnings - low0 == 1 && oxHud.fillImage.color == oxHud.low, "low=" + (ox.LowWarnings - low0));
            ox.SetNormalized(0.14f); yield return Wait(0.3f); ox.SetNormalized(0.13f); yield return Frames(2);
            R("O7 critical warning once at 15 %, bar red", ox.CriticalWarnings - crit0 == 1 && oxHud.fillImage.color == oxHud.critical, "crit=" + (ox.CriticalWarnings - crit0));
            R("O8 HUD bar width follows oxygen", Mathf.Abs(oxHud.fill.anchorMax.x - ox.Normalized) < 0.02f, "bar=" + oxHud.fill.anchorMax.x.ToString("F2") + " o2=" + ox.Normalized.ToString("F2"));

            // refills: portable tank near the open-ocean sample
            var tank = Array.Find(FindObjectsByType<OxygenRefill>(FindObjectsSortMode.None), r => r.tankId == "oxygen.tank1");
            var station = Array.Find(FindObjectsByType<OxygenRefill>(FindObjectsSortMode.None), r => r.tankId == "oxygen.station");
            R("O9 6 refill points (5 portable single-use + reusable station)", FindObjectsByType<OxygenRefill>(FindObjectsSortMode.None).Length == 6 && tank != null && station != null && station.Unlimited, "count=" + FindObjectsByType<OxygenRefill>(FindObjectsSortMode.None).Length);
            var farOrigin = tank.Point + Vector3.up * 6f;
            R("O10 refill refused out of range", !tank.IsEligible(p, farOrigin), "dist=6m");
            Tp(new Vector3(tank.Point.x, tank.Point.y + 1.4f, tank.Point.z)); yield return Wait(1.2f);
            R("O11 tank is the current interactable (range + LOS from swim position)", interactor.Current == tank, "current=" + (interactor.Current ? interactor.Current.name : "none") + " " + St());
            float before = ox.Normalized; reader.TestPressInteract(); yield return Frames(3);
            float gained = ox.Normalized - before;
            R("O12 E refills by the configured amount (300 s = 41.7 %)", Mathf.Abs(gained * ox.capacitySeconds - 300f) < 2f && tank.UsesLeft == 0, "gained=" + (gained * 100f).ToString("F1") + "% usesLeft=" + tank.UsesLeft);
            float b2 = ox.Seconds; tank.Interact(p);
            R("O13 used tank cannot be reused (no exploit)", Mathf.Approximately(b2, ox.Seconds) && !tank.CanInteract(p), "o2 unchanged");
            ox.SetNormalized(0.95f); float b3 = ox.Seconds; var t2 = Array.Find(FindObjectsByType<OxygenRefill>(FindObjectsSortMode.None), r => r.tankId == "oxygen.tank2");
            t2.Interact(p);
            R("O14 refill clamps at capacity", ox.IsFull && t2.UsesLeft == 0 && ox.Seconds <= ox.capacitySeconds, "gained=" + (ox.Seconds - b3).ToString("F0") + "s");
            int u3 = Array.Find(FindObjectsByType<OxygenRefill>(FindObjectsSortMode.None), r => r.tankId == "oxygen.tank3").UsesLeft;
            var t3 = Array.Find(FindObjectsByType<OxygenRefill>(FindObjectsSortMode.None), r => r.tankId == "oxygen.tank3"); t3.Interact(p);
            R("O15 full oxygen: refill refused without spending the tank", t3.UsesLeft == u3, "usesLeft=" + t3.UsesLeft);
            ox.SetNormalized(0.5f); station.Interact(p); bool f1 = ox.IsFull; ox.SetNormalized(0.5f); station.Interact(p);
            R("O16 station refill reusable, fills to max", f1 && ox.IsFull, St());
            var snap = ox.Capture(); ox.SetUsesLeft("oxygen.tank4", 0); ox.SetNormalized(0.2f); ox.Restore(snap);
            R("O17 oxygen + tank state capture/restore", ox.IsFull && ox.UsesLeft("oxygen.tank4", 1) == 1 && ox.UsesLeft("oxygen.tank1", 1) == 0, "tank1=" + ox.UsesLeft("oxygen.tank1", 1) + " tank4=" + ox.UsesLeft("oxygen.tank4", 1));
        }

        // ------------------------------------------------------------------ B3
        IEnumerator Map()
        {
            log.AppendLine("== B3 NAVIGATION");
            // projection
            nav.TryGet("loc.sample.cave", out var cave); nav.TryGet("loc.sample.shipwreck", out var ship); nav.TryGet("loc.station", out var stationLoc);
            var cm = map.Find("loc.sample.cave");
            var expect = NavigationMapUI.Local(nav.ToMap01(cave.anchor.position), map.fullMap);
            R("N1 full-map marker at the projected anchor position (X/Z)", cm != null && Vector2.Distance(cm.full.anchoredPosition, expect) < 0.5f && cm.full.anchoredPosition.x < 0f && cm.full.anchoredPosition.y > 0f,
                "cave uv=" + nav.ToMap01(cave.anchor.position).ToString("F3") + " pos=" + (cm != null ? cm.full.anchoredPosition.ToString("F1") : "none"));
            var stM = map.Find("loc.station");
            R("N2 station marker near map centre; west/north signs correct", stM != null && Mathf.Abs(stM.full.anchoredPosition.x) < 30f && Mathf.Abs(stM.full.anchoredPosition.y) < 30f, stM != null ? stM.full.anchoredPosition.ToString("F1") : "none");
            // minimap tracking
            Tp(new Vector3(0f, 2.3f, -30f)); yield return Frames(3);
            var o1 = map.MinimapPlayerOffset;
            Tp(new Vector3(10f, 2.3f, -30f)); yield return Frames(3);
            var o2 = map.MinimapPlayerOffset;
            float expectDx = -10f * map.minimapMap.rect.width / (nav.bounds.max.x - nav.bounds.min.x);
            R("N3 minimap map shifts opposite to player movement by the right scale (north-up)", Mathf.Abs((o2.x - o1.x) - expectDx) < 0.5f && Mathf.Abs(o2.y - o1.y) < 0.5f, "dx=" + (o2.x - o1.x).ToString("F2") + " expected=" + expectDx.ToString("F2"));
            var view = map.viewer != null ? map.viewer : p.transform;
            float h = NavigationRegistry.HeadingDegrees(view);
            R("N4 minimap arrow rotation = -heading", Mathf.Abs(Mathf.DeltaAngle(map.minimapArrow.localEulerAngles.z, -h)) < 1f, "z=" + map.minimapArrow.localEulerAngles.z.ToString("F1") + " heading=" + h.ToString("F1"));
            // repair parts locked
            var rp = map.Find("loc.part.cave");
            R("N5 repair-part markers shown locked (not selectable) before their stage; hidden on minimap", rp != null && rp.full.gameObject.activeSelf && !rp.button.interactable && !rp.mini.gameObject.activeSelf, "interactable=" + (rp != null && rp.button.interactable));
            // open with M
            reader.TestPressMap(); yield return Frames(3);
            R("N6 M opens the full map: modal, cursor free, gameplay input off", map.IsOpen && gm.IsModalOpenFor(GameManager.MapModalKey) && Cursor.lockState == CursorLockMode.None && !reader.MapEnabled && gm.State == GameState.Playing,
                "open=" + map.IsOpen + " cursor=" + Cursor.lockState + " gameplayMap=" + reader.MapEnabled);
            R("N7 E / movement blocked while the map is open (gameplay action map disabled)", !reader.MapEnabled && !gm.GameplayInputAllowed, "allowed=" + gm.GameplayInputAllowed);
            cm.button.onClick.Invoke(); yield return Frames(2);
            guidance.Refresh(); yield return Frames(2);
            R("N8 clicking the cave sample sets the waypoint", guidance.IsManual && guidance.Target == cave && map.infoText.text.Contains("CAVE SAMPLE") && map.infoText.text.Contains("DISTANCE"), map.infoText.text.Replace("\n", " | "));
            rp.button.onClick.Invoke();
            R("N9b waypoint unchanged after clicking a locked marker", guidance.Target == cave, guidance.Target != null ? guidance.Target.id : "none");
            reader.TestPressMap(); yield return Frames(3); yield return Wait(0.2f);
            R("N10 M closes the map, input + cursor restored", !map.IsOpen && !gm.IsModalOpen && reader.MapEnabled && Cursor.lockState == CursorLockMode.Locked, "cursor=" + Cursor.lockState);
            reader.TestPressMap(); yield return Frames(3); reader.TestPressPause(); yield return Frames(3);
            R("N11 Esc closes the map before pausing", !map.IsOpen && gm.State == GameState.Playing, "state=" + gm.State);
            reader.TestPressMap(); yield return Frames(3); map.closeButton.onClick.Invoke(); yield return Frames(2);
            R("N12 Close button closes the map", !map.IsOpen && !gm.IsModalOpen, "open=" + map.IsOpen);
            // HUD waypoint distance + direction + update while moving
            yield return Wait(0.4f);
            int d1 = Mathf.RoundToInt(guidance.RouteDistance); string lab1 = guideUi.labelText.text, txt1 = guideUi.targetText.text;
            R("N13 HUD shows WAYPOINT: CAVE SAMPLE / DISTANCE: n m via Cave Entrance", lab1 == "WAYPOINT: CAVE SAMPLE" && txt1.StartsWith("DISTANCE: " + d1 + " m") && txt1.Contains("Cave Entrance"), lab1 + " / " + txt1);
            Tp(new Vector3(-20f, 6f, -10f)); yield return Wait(0.6f);
            int d2 = Mathf.RoundToInt(guidance.RouteDistance);
            R("N14 distance updates as the player moves", d2 < d1 && guideUi.targetText.text.StartsWith("DISTANCE: " + d2), d1 + " -> " + d2);
            R("N15 minimap waypoint icon visible and clamped to the minimap", map.minimapWaypoint.gameObject.activeSelf && map.minimapWaypoint.anchoredPosition.magnitude <= map.minimapViewport.rect.width * 0.5f, map.minimapWaypoint.anchoredPosition.ToString("F1"));
            // entrance-aware guidance
            R("N16 cave: outside -> guide to the cave entrance (not through rock)", guidance.Waypoint != null && guidance.Waypoint.name == "Cave_Entrance_Marker", guidance.WaypointName);
            Tp(new Vector3(-96f, 18f, 24.5f)); yield return Wait(0.6f);
            R("N17 cave: inside the central chamber -> guide to the sample itself", guidance.Waypoint == null && guidance.Target == cave, "waypoint=" + (guidance.Waypoint ? guidance.Waypoint.name : "none"));
            guidance.SetManualTarget(ship); Tp(new Vector3(40f, 4f, -20f)); yield return Wait(0.6f);
            R("N18 shipwreck: outside -> guide to the shipwreck entrance", guidance.Waypoint != null && guidance.Waypoint.name == "Shipwreck_Entrance_Marker", guidance.WaypointName);
            // collect the shipwreck sample -> marker removed, waypoint cleared, auto target picks another sample
            mm.ReportFlag("player.left_station");    // no effect on sequential stage; fast path below uses conditions only through StageB1 tests
            ForceCollectStage();
            yield return Frames(2);
            var shipItem = Array.Find(FindObjectsByType<CollectibleItem>(FindObjectsInactive.Include, FindObjectsSortMode.None), i => i.itemId == "sample.shipwreck");
            shipItem.Collect(inv); yield return Frames(3); guidance.Refresh(); yield return Frames(2);
            var sm = map.Find("loc.sample.shipwreck");
            R("N19 collected sample marker removed from full map and minimap", !sm.full.gameObject.activeSelf && !sm.mini.gameObject.activeSelf, "full=" + sm.full.gameObject.activeSelf + " mini=" + sm.mini.gameObject.activeSelf);
            R("N20 waypoint on a collected sample is cleared; guidance auto-selects another uncollected sample", !guidance.IsManual && guidance.HasTarget && guidance.Target.category == NavCategory.ResearchSample && guidance.Target != ship,
                guidance.HasTarget ? guidance.Target.id : "none");
            R("N21 mission progress updated (1 / 5)", hud.progressText.text == "1 / 5", "'" + hud.progressText.text + "'");
            // all collected -> back to station
            foreach (var it in FindObjectsByType<CollectibleItem>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (it.category == ItemCategory.ResearchSample) it.Collect(inv);
            yield return Frames(3); guidance.Refresh(); yield return Frames(2);
            R("N22 all five collected -> guidance to the research station entrance", guidance.HasTarget && guidance.Target.id == "loc.station_entrance" && mm.CurrentStageId == "exp1_return", guidance.HasTarget ? guidance.Target.id : "none");
        }

        /// <summary>Moves the mission to the sample stage via its real objectives (conditions are reported through the public API; airlock flow itself is covered by Stage B1).</summary>
        void ForceCollectStage()
        {
            foreach (var c in new[] { StoryProgressBridge.InAirlock, StoryProgressBridge.InnerClosedInside, StoryProgressBridge.SuitOn, StoryProgressBridge.Flooded, StoryProgressBridge.OuterOpen, StoryProgressBridge.InOcean })
                mm.ReportCondition(c);
        }

        // ------------------------------------------------------------------ B2 depletion
        IEnumerator Depletion()
        {
            log.AppendLine("== B2 DEPLETION + RECOVERY");
            // put the airlock in a wet/open state as it would be after leaving the station
            Tp(new Vector3(0f, 2.3f, -30f)); yield return Wait(0.3f);
            if (p.Mode != PlayerMode.Diver) p.TrySetAppearance(PlayerMode.Diver, out _);
            if (p.Movement == MovementMode.Walking) { reader.TestPressToggle(); yield return Wait(0.6f); }
            ac.RequestFloodOrDrain(out _); float tw = 0f; while (ac.State != AirlockState.WetReady && tw < 14f) { tw += 0.25f; yield return Wait(0.25f); }
            ac.RequestOuter(out _); yield return Wait(2.0f);
            R("O17b airlock left flooded with the outer gate open (as after an expedition)", ac.State == AirlockState.OuterDoorOpen && ac.Fill > 0.99f, ac.Describe());
            int heldBefore = inv.TotalCollected; string stageBefore = mm.CurrentStageId; var missionBefore = mm.Capture();
            ox.SetNormalized(0.002f); yield return Wait(2.0f);
            R("O18 at 0 %: depleted screen, locked modal, gameplay input off", ox.Depleted && ox.depletedRoot.activeSelf && gm.IsModalOpenFor(OxygenManager.DepletedModal) && !reader.MapEnabled, St());
            var posDead = p.transform.position;
            reader.TestPressPause(); yield return Frames(3);
            R("O19 Esc cannot dismiss the depleted screen; no automatic teleport", ox.Depleted && gm.IsModalOpenFor(OxygenManager.DepletedModal) && Vector3.Distance(p.transform.position, posDead) < 0.5f, St());
            reader.TestPressMap(); yield return Frames(3);
            R("O20 map cannot open while depleted", !map.IsOpen, "open=" + map.IsOpen);
            ox.retryButton.onClick.Invoke(); yield return Wait(0.8f);
            var spawn = gm.playerSpawn;
            R("O21 Retry: respawn at the lab checkpoint as Scientist, walking, dry, full oxygen", !ox.Depleted && !ox.depletedRoot.activeSelf && !gm.IsModalOpen && ox.IsFull &&
                Vector3.Distance(new Vector3(p.transform.position.x, 0, p.transform.position.z), new Vector3(spawn.position.x, 0, spawn.position.z)) < 0.8f &&
                p.Mode == PlayerMode.Lab && p.Movement == MovementMode.Walking && p.Environment == PlayerEnvironment.DryStation, St());
            R("O22 airlock restored to a safe dry state (doors closed, no water)", ac.State == AirlockState.DryReady && ac.Fill < 0.001f && ac.inner.IsClosed && ac.outer.IsClosed, ac.Describe());
            var missionAfter = mm.Capture();
            bool kept = true; foreach (var id in missionBefore.completedObjectives) if (!missionAfter.completedObjectives.Contains(id)) kept = false;
            R("O23 inventory and all completed objectives preserved (none lost), no duplicate items", inv.TotalCollected == heldBefore && kept && mm.StageIndex >= missionBefore.stageIndex, "items=" + inv.TotalCollected + " objectives " + missionBefore.completedObjectives.Count + " -> " + missionAfter.completedObjectives.Count + " (respawn inside the dry station completes ret.station/ret.suit_off) stage=" + mm.CurrentStageId);
            yield return Wait(1.0f);
            R("O24 oxygen does not drain after recovery in the lab", ox.IsFull && !ox.IsDraining, St());
        }

        void Finish(int run)
        {
            log.AppendLine("SUMMARY passes=" + passes + " fails=" + fails + " consoleErrors=" + errors);
            Directory.CreateDirectory(Dir);
            File.WriteAllText(Dir + "/stageB23_run" + run + ".txt", log.ToString());
            File.Delete(Flag);
            UnityEditor.EditorApplication.ExitPlaymode();
        }
    }
}
#endif
