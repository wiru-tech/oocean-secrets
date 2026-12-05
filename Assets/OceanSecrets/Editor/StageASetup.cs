#if UNITY_EDITOR
using System.Collections.Generic;
using System.IO;
using System.Text;
using OceanSecrets.Gameplay;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OceanSecrets.EditorTools
{
    /// <summary>
    /// Stage A scene integration (idempotent - safe to run again). Adds the game systems, EventSystem, mission asset,
    /// collectible ids, navigation data (from existing markers + world-bounds manifest) and the 1280x720 HUD layout.
    /// Does not touch environment objects, PlayerController, airlock or interaction components.
    /// Menu: OceanSecrets/Stage A/Integrate Foundation
    /// </summary>
    public static class StageASetup
    {
        const string ScenePath = "Assets/OceanSecrets/Scenes/OceanSecrets_Gameplay.unity";
        const string MissionPath = "Assets/OceanSecrets/Data/Missions/MainStory_Mission.asset";
        const string BoundsManifest = "Assets/OceanSecrets/Manifests/blender_world_bounds_unity_axes.json";

        static readonly Color Navy = new Color32(0x0B, 0x14, 0x26, 0xD9);
        static readonly Color NavySoft = new Color32(0x0B, 0x14, 0x26, 0x99);
        static readonly Color Deep = new Color32(0x12, 0x3A, 0x5A, 0xE6);
        static readonly Color Cyan = new Color32(0x3F, 0xE0, 0xFF, 0xFF);
        static readonly Color TextMain = new Color32(0xE6, 0xF4, 0xFF, 0xFF);
        static readonly Color TextDim = new Color32(0x8F, 0xB3, 0xCC, 0xFF);

        [MenuItem("OceanSecrets/Stage A/Integrate Foundation")]
        public static void RunMenu() { Debug.Log(Run()); }

        public static string Run()
        {
            var log = new StringBuilder();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) return "ABORT: active scene is " + scene.path;
            if (EditorApplication.isPlaying) return "ABORT: in Play Mode";

            var mission = EnsureMission(log);

            var systems = FindOrCreateRoot("OceanSecrets_GameSystems");
            var inventory = Ensure<InventoryManager>(systems, "InventoryManager");
            var missions = Ensure<MissionManager>(systems, "MissionManager");
            var nav = Ensure<NavigationRegistry>(systems, "NavigationRegistry");
            var gm = Ensure<GameManager>(systems, "GameManager");
            var player = Object.FindAnyObjectByType<PlayerController>();
            missions.definition = mission; missions.inventory = inventory;
            gm.player = player; gm.input = player != null ? player.GetComponent<PlayerInputReader>() : null; gm.inventory = inventory; gm.missions = missions;
            gm.initialState = GameState.Playing;
            nav.inventory = inventory;
            log.AppendLine("systems: GameManager, MissionManager, InventoryManager, NavigationRegistry under " + systems.name);

            EnsureEventSystem(log);
            var items = EnsureCollectibles(log);
            BuildNavigation(nav, items, log);
            BuildHud(missions, inventory, log);

            foreach (var c in new Component[] { inventory, missions, nav, gm }) EditorUtility.SetDirty(c);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("scene saved");
            return log.ToString();
        }

        // ------------------------------------------------------------------ helpers
        static GameObject FindOrCreateRoot(string name)
        {
            foreach (var r in SceneManager.GetActiveScene().GetRootGameObjects()) if (r.name == name) return r;
            return new GameObject(name);
        }

        static T Ensure<T>(GameObject parent, string name) where T : Component
        {
            var t = parent.transform.Find(name);
            var go = t != null ? t.gameObject : new GameObject(name);
            go.transform.SetParent(parent.transform, false);
            var c = go.GetComponent<T>();
            return c != null ? c : go.AddComponent<T>();
        }

        /// <summary>Finds a scene object by exact name, including inactive objects.</summary>
        static Transform FindAny(string name)
        {
            foreach (var r in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var t in r.GetComponentsInChildren<Transform>(true))
                    if (t.name == name) return t;
            return null;
        }

        // ------------------------------------------------------------------ mission data
        static ObjectiveDefinition Flag(string id, string desc, string flag, params string[] markers) =>
            new ObjectiveDefinition { id = id, description = desc, type = ObjectiveType.Flag, flagId = flag, markerIds = markers };
        static ObjectiveDefinition Collect(string id, string desc, ItemCategory c, int n, params string[] markers) =>
            new ObjectiveDefinition { id = id, description = desc, type = ObjectiveType.CollectCategory, itemCategory = c, requiredCount = n, markerIds = markers };
        static MissionStageDefinition Stage(string id, string title, params ObjectiveDefinition[] o) =>
            new MissionStageDefinition { id = id, title = title, objectives = new List<ObjectiveDefinition>(o) };
        static MissionStageDefinition Seq(string id, string title, params ObjectiveDefinition[] o) =>
            new MissionStageDefinition { id = id, title = title, sequential = true, objectives = new List<ObjectiveDefinition>(o) };
        static ObjectiveDefinition Cond(string id, string desc, string condition, params string[] markers) =>
            new ObjectiveDefinition { id = id, description = desc, type = ObjectiveType.Condition, conditionId = condition, markerIds = markers };

        public static MissionDefinition EnsureMission(StringBuilder log)
        {
            var m = AssetDatabase.LoadAssetAtPath<MissionDefinition>(MissionPath);
            bool created = m == null;
            if (created)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(MissionPath));
                m = ScriptableObject.CreateInstance<MissionDefinition>();
                AssetDatabase.CreateAsset(m, MissionPath);
            }
            string[] samples = { "loc.sample.reef", "loc.sample.cave", "loc.sample.shipwreck", "loc.sample.seabed", "loc.sample.openocean" };
            string[] parts = { "loc.part.industrial", "loc.part.shipwreck", "loc.part.cave" };
            m.missionId = "main_story";
            // Stage B1: verified-state (Condition) objectives; airlock procedure order follows the existing safety rules
            // (the suit can only be put on with the inner door closed - AirlockSuitStation requires DryReady).
            m.stages = new List<MissionStageDefinition>
            {
                Stage("lab_briefing", "Initial Research", Flag("brief.terminal", "Check the research terminal.", "terminal.research_checked", "loc.lab_terminal")),
                Seq("exp1_prepare", "Dive Preparation",
                    Cond("exp1.enter_airlock", "Put on your diving suit: go to the airlock.", "airlock.player_inside", "loc.airlock"),
                    Cond("exp1.close_inner", "Close the inner airlock door.", "airlock.inner_closed_inside", "loc.airlock"),
                    Cond("exp1.suit", "Put on your diving suit.", "player.suit_on", "loc.airlock"),
                    Cond("exp1.flood", "Flood the airlock chamber.", "airlock.flooded", "loc.airlock"),
                    Cond("exp1.open_outer", "Open the outer gate.", "airlock.outer_open", "loc.station_entrance"),
                    Cond("exp1.exit", "Swim out into the ocean.", "player.in_ocean", "loc.station_entrance")),
                Stage("exp1_collect", "Underwater Expedition", Collect("exp1.samples", "Collect 5 research samples.", ItemCategory.ResearchSample, 5, samples)),
                Seq("exp1_return", "Return to the Lab",
                    Cond("ret.station", "Return to the research station.", "player.in_station", "loc.station_entrance"),
                    Cond("ret.suit_off", "Remove your diving suit.", "player.suit_off", "loc.airlock"),
                    Flag("ret.deposit", "Return to the laboratory and deposit the samples.", "analyzer.samples_deposited", "loc.analyzer")),
                Stage("analysis", "Sample Analysis", Flag("analysis.run", "Start the sample analysis at the analyzer.", "analysis.interrupted", "loc.analyzer")),
                Seq("power_failure", "Investigate the Power Failure",
                    Collect("pf.flashlight", "Find the emergency flashlight.", ItemCategory.Tool, 1, "loc.flashlight"),
                    Flag("pf.diagnose", "Investigate the power diagnostic terminal.", "diagnosis.complete", "loc.power_console")),
                Seq("repair_prep", "Prepare for Generator Repair",
                    Cond("prep.suit", "Put on your diving suit at the airlock.", "player.suit_on", "loc.airlock"),
                    Cond("prep.exit", "Begin the repair expedition: exit through the airlock.", "player.in_ocean", "loc.station_entrance")),
                Stage("exp2_collect", "Repair Expedition", Collect("exp2.parts", "Collect 3 generator repair parts.", ItemCategory.RepairPart, 3, parts)),
                Seq("repair", "Generator Repair",
                    Cond("rep.station", "Return to the research station.", "player.in_station", "loc.station_entrance"),
                    Cond("rep.suit_off", "Remove your diving suit.", "player.suit_off", "loc.airlock"),
                    Flag("repair.generator", "Repair the generator.", "generator.repaired", "loc.generator")),
                Stage("final_research", "Complete Research Analysis", Flag("final.analysis", "Resume the research analysis at the analyzer.", "analysis.complete", "loc.analyzer")),
                Stage("ending", "Discovery", Flag("end.results", "Review the research results", "ending.viewed")),
            };
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();
            var problems = m.Validate();
            log.AppendLine("mission asset " + (created ? "created" : "updated") + ": " + m.stages.Count + " stages, problems=" + problems.Count);
            return m;
        }

        // ------------------------------------------------------------------ EventSystem
        static void EnsureEventSystem(StringBuilder log)
        {
            var es = Object.FindAnyObjectByType<EventSystem>(FindObjectsInactive.Include);
            if (es == null) es = new GameObject("EventSystem").AddComponent<EventSystem>();
            var module = es.GetComponent<InputSystemUIInputModule>();
            if (module == null) module = es.gameObject.AddComponent<InputSystemUIInputModule>();
            if (module.actionsAsset == null) module.AssignDefaultActions();
            var legacy = es.GetComponent<StandaloneInputModule>();
            if (legacy != null) Object.DestroyImmediate(legacy);
            log.AppendLine("EventSystem + InputSystemUIInputModule ready");
        }

        // ------------------------------------------------------------------ collectibles
        struct ItemSpec { public string obj, id, name, nav; public ItemCategory cat; }
        static readonly ItemSpec[] Items =
        {
            new ItemSpec { obj = "Sample_01", id = "sample.reef", name = "Reef coral sample", nav = "loc.sample.reef", cat = ItemCategory.ResearchSample },
            new ItemSpec { obj = "Sample_02", id = "sample.cave", name = "Cave mineral sample", nav = "loc.sample.cave", cat = ItemCategory.ResearchSample },
            new ItemSpec { obj = "Sample_03", id = "sample.shipwreck", name = "Shipwreck growth sample", nav = "loc.sample.shipwreck", cat = ItemCategory.ResearchSample },
            new ItemSpec { obj = "Sample_04", id = "sample.seabed", name = "Seabed sediment sample", nav = "loc.sample.seabed", cat = ItemCategory.ResearchSample },
            new ItemSpec { obj = "Sample_05", id = "sample.openocean", name = "Open-water plankton sample", nav = "loc.sample.openocean", cat = ItemCategory.ResearchSample },
            new ItemSpec { obj = "RepairPart_01", id = "part.industrial", name = "Generator coil (industrial zone)", nav = "loc.part.industrial", cat = ItemCategory.RepairPart },
            new ItemSpec { obj = "RepairPart_02", id = "part.shipwreck", name = "Power regulator (shipwreck)", nav = "loc.part.shipwreck", cat = ItemCategory.RepairPart },
            new ItemSpec { obj = "RepairPart_03", id = "part.cave", name = "Fuel cell (cave)", nav = "loc.part.cave", cat = ItemCategory.RepairPart },
        };

        static Dictionary<string, CollectibleItem> EnsureCollectibles(StringBuilder log)
        {
            var map = new Dictionary<string, CollectibleItem>();
            foreach (var s in Items)
            {
                var t = FindAny(s.obj);
                if (t == null) { log.AppendLine("WARNING collectible object missing: " + s.obj); continue; }
                var c = GetOrAdd<CollectibleItem>(t.gameObject);
                c.itemId = s.id; c.category = s.cat; c.displayName = s.name; c.navigationId = s.nav;
                EditorUtility.SetDirty(c);
                map[s.nav] = c;
            }
            log.AppendLine("collectibles tagged: " + map.Count);
            return map;
        }

        // ------------------------------------------------------------------ navigation
        [System.Serializable] class BoundsEntry { public string n; public string f; public float[] b; }
        [System.Serializable] class BoundsFile { public BoundsEntry[] objects; }

        static void BuildNavigation(NavigationRegistry nav, Dictionary<string, CollectibleItem> items, StringBuilder log)
        {
            var json = File.ReadAllText(BoundsManifest);
            var file = JsonUtility.FromJson<BoundsFile>(json);
            BoundsEntry terrain = null;
            foreach (var e in file.objects) if (e.n == "Ocean_Terrain") { terrain = e; break; }
            if (terrain != null && terrain.b != null && terrain.b.Length == 6)
            {
                nav.bounds = new MapBounds { min = new Vector2(terrain.b[0], terrain.b[2]), max = new Vector2(terrain.b[3], terrain.b[5]) };
                nav.boundsSource = BoundsManifest + " : Ocean_Terrain";
            }
            else log.AppendLine("WARNING Ocean_Terrain bounds not found in manifest");

            var list = new List<NavLocation>();
            void Add(string id, string name, NavCategory cat, string anchorObj, string linkedItem = null, params string[] waypoints)
            {
                var a = FindAny(anchorObj);
                if (a == null) { log.AppendLine("WARNING nav anchor missing: " + anchorObj + " (" + id + ")"); return; }
                var wps = new List<Transform>();
                foreach (var w in waypoints) { var wt = FindAny(w); if (wt != null) wps.Add(wt); else log.AppendLine("WARNING nav waypoint missing: " + w); }
                list.Add(new NavLocation { id = id, displayName = name, category = cat, anchor = a, approachWaypoints = wps.ToArray(), linkedItemId = linkedItem, showOnMap = true });
            }

            // station & landmarks
            Add("loc.station", "Research Station", NavCategory.Station, "Zone_Station_Dry_Main", null, "StationEntrance_Marker");
            Add("loc.station_entrance", "Station Airlock Gate", NavCategory.Entrance, "StationEntrance_Marker");
            Add("loc.airlock", "Airlock", NavCategory.Station, "Zone_Airlock");
            Add("loc.lab_terminal", "Research Terminal", NavCategory.Mission, "Terminal_Lab_Wall");
            Add("loc.analyzer", "Sample Analyzer", NavCategory.Mission, "Specimen_Tank_01");
            Add("loc.power_console", "Power Diagnostics Console", NavCategory.Mission, "PowerActivationConsole");
            Add("loc.generator", "Generator", NavCategory.Mission, "Generator_Broken");
            Add("loc.oxygen_station", "Station Oxygen Refill", NavCategory.OxygenTank, "OxygenRefill_ControlPanel");
            Add("loc.reef", "Coral Reef", NavCategory.Landmark, "Anchor_CoralReef_North");
            Add("loc.cave", "Underwater Cave", NavCategory.Landmark, "Anchor_Cave_West", null, "Cave_Entrance_Marker");
            Add("loc.shipwreck", "Shipwreck", NavCategory.Landmark, "Anchor_Shipwreck_East", null, "Shipwreck_Entrance_Marker");
            Add("loc.industrial", "Industrial Zone", NavCategory.Landmark, "Anchor_Industrial_South", null, "Industrial_Entrance_Marker");
            Add("loc.cave_entrance", "Cave Entrance", NavCategory.Entrance, "Cave_Entrance_Marker");
            Add("loc.shipwreck_entrance", "Shipwreck Entrance", NavCategory.Entrance, "Shipwreck_Entrance_Marker");
            Add("loc.industrial_entrance", "Industrial Entrance", NavCategory.Entrance, "Industrial_Entrance_Marker");
            // samples (item objects are the anchors; cave/shipwreck items route through their entrances)
            Add("loc.sample.reef", "Reef Sample", NavCategory.ResearchSample, "Sample_01", "sample.reef");
            Add("loc.sample.cave", "Cave Sample", NavCategory.ResearchSample, "Sample_02", "sample.cave", "Cave_Entrance_Marker", "Cave_CentralChamber_Marker");
            Add("loc.sample.shipwreck", "Shipwreck Sample", NavCategory.ResearchSample, "Sample_03", "sample.shipwreck", "Shipwreck_Entrance_Marker");
            Add("loc.sample.seabed", "Seabed Sample", NavCategory.ResearchSample, "Sample_04", "sample.seabed");
            Add("loc.sample.openocean", "Open-Water Sample", NavCategory.ResearchSample, "Sample_05", "sample.openocean");
            // repair parts
            Add("loc.part.industrial", "Generator Coil", NavCategory.RepairPart, "RepairPart_01", "part.industrial", "Industrial_Entrance_Marker");
            Add("loc.part.shipwreck", "Power Regulator", NavCategory.RepairPart, "RepairPart_02", "part.shipwreck", "Shipwreck_Entrance_Marker");
            Add("loc.part.cave", "Fuel Cell", NavCategory.RepairPart, "RepairPart_03", "part.cave", "Cave_Entrance_Marker", "Cave_CentralChamber_Marker");
            // portable oxygen tanks
            for (int i = 1; i <= 5; i++) Add("loc.oxygen." + i, "Oxygen Tank " + i, NavCategory.OxygenTank, "OxygenTank_Portable_0" + i, "oxygen.tank" + i);
            // hazards
            Add("loc.hazard.industrial", "Pressure Hazard", NavCategory.Hazard, "Industrial_HazardMarker");

            nav.locations = list;
            var problems = nav.Validate();
            log.AppendLine("navigation: " + list.Count + " locations, bounds " + nav.bounds.min + ".." + nav.bounds.max + ", problems=" + problems.Count + (problems.Count > 0 ? " -> " + string.Join("; ", problems.ToArray()) : ""));
        }

        // ------------------------------------------------------------------ HUD
        static T GetOrAdd<T>(GameObject g) where T : Component { var c = g.GetComponent<T>(); return c != null ? c : g.AddComponent<T>(); }

        static RectTransform Rect(GameObject go) { var r = go.GetComponent<RectTransform>(); return r != null ? r : go.AddComponent<RectTransform>(); }

        static RectTransform Place(Transform t, Transform parent, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            t.SetParent(parent, false);
            var r = Rect(t.gameObject);
            r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size;
            r.localScale = Vector3.one; r.localRotation = Quaternion.identity;
            return r;
        }

        static RectTransform Stretch(Transform t, Transform parent)
        {
            t.SetParent(parent, false);
            var r = Rect(t.gameObject);
            r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 0.5f); r.offsetMin = r.offsetMax = Vector2.zero;
            r.localScale = Vector3.one;
            return r;
        }

        static GameObject Child(Transform parent, string name)
        {
            var t = parent.Find(name);
            return t != null ? t.gameObject : new GameObject(name, typeof(RectTransform));
        }

        static Image Panel(Transform parent, string name, Color c)
        {
            var go = Child(parent, name);
            go.transform.SetParent(parent, false);
            var img = GetOrAdd<Image>(go);
            img.color = c; img.raycastTarget = false;
            return img;
        }

        static TMP_Text Text(GameObject go, float size, Color c, TextAlignmentOptions align, FontStyles style = FontStyles.Normal, bool wrap = false)
        {
            TMP_Text t = go.GetComponent<TMP_Text>(); if (t == null) t = go.AddComponent<TextMeshProUGUI>();
            t.fontSize = size; t.color = c; t.alignment = align; t.fontStyle = style; t.raycastTarget = false;
            t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            t.enableAutoSizing = false;
            return t;
        }

        static void BuildHud(MissionManager missions, InventoryManager inventory, StringBuilder log)
        {
            var hud = Object.FindAnyObjectByType<GameplayHUD>(FindObjectsInactive.Include);
            if (hud == null) { log.AppendLine("WARNING GameplayHUD not found - HUD skipped"); return; }
            var canvas = hud.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = GetOrAdd<CanvasScaler>(hud.gameObject);
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280, 720);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            var gr = hud.GetComponent<GraphicRaycaster>();
            if (gr == null) hud.gameObject.AddComponent<GraphicRaycaster>();   // for future pause/menu buttons
            var root = hud.transform;

            // --- mission panel (top-left)
            var mp = Panel(root, "MissionPanel", Navy);
            Place(mp.transform, root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -16), new Vector2(470, 92));
            var bar = Panel(mp.transform, "AccentBar", Cyan);
            var br = Rect(bar.gameObject); br.anchorMin = new Vector2(0, 0); br.anchorMax = new Vector2(0, 1); br.pivot = new Vector2(0, 0.5f); br.offsetMin = Vector2.zero; br.offsetMax = new Vector2(4, 0);
            hud.missionTitleText = Text(Child(mp.transform, "MissionTitle"), 14, Cyan, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            Place(hud.missionTitleText.transform, mp.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -10), new Vector2(350, 22));
            hud.progressText = Text(Child(mp.transform, "ObjectiveProgress"), 18, Cyan, TextAlignmentOptions.TopRight, FontStyles.Bold);
            Place(hud.progressText.transform, mp.transform, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-14, -8), new Vector2(80, 24));
            hud.objectiveText = Text(Child(mp.transform, "ObjectiveText"), 18, TextMain, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
            Place(hud.objectiveText.transform, mp.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -36), new Vector2(440, 48));

            // --- status panel (existing mode/env/airlock texts, one row each -> fixes overlap)
            var sp = Panel(root, "StatusPanel", NavySoft);
            Place(sp.transform, root, new Vector2(0, 1), new Vector2(0, 1), new Vector2(16, -114), new Vector2(470, 66));
            if (hud.modeText != null) { Text(hud.modeText.gameObject, 14, TextMain, TextAlignmentOptions.Left, FontStyles.Bold); Place(hud.modeText.transform, sp.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -4), new Vector2(446, 20)); }
            if (hud.envText != null) { Text(hud.envText.gameObject, 14, TextDim, TextAlignmentOptions.Left); Place(hud.envText.transform, sp.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -24), new Vector2(446, 20)); }
            if (hud.airlockText != null) { Text(hud.airlockText.gameObject, 13, TextDim, TextAlignmentOptions.Left); Place(hud.airlockText.transform, sp.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -44), new Vector2(446, 20)); }

            // --- notifications (top-right)
            var np = Panel(root, "NotificationPanel", Deep);
            Place(np.transform, root, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -16), new Vector2(380, 44));
            hud.notificationPanel = np.gameObject;
            hud.notificationText = Text(Child(np.transform, "NotificationText"), 17, TextMain, TextAlignmentOptions.Left);
            Stretch(hud.notificationText.transform, np.transform).offsetMin = new Vector2(14, 0);

            // --- interaction feedback + prompt (bottom-centre)
            if (hud.messageText != null) { Text(hud.messageText.gameObject, 18, Cyan, TextAlignmentOptions.Center); Place(hud.messageText.transform, root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 150), new Vector2(720, 28)); }
            if (hud.promptText != null) { Text(hud.promptText.gameObject, 21, TextMain, TextAlignmentOptions.Center, FontStyles.Bold); Place(hud.promptText.transform, root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 108), new Vector2(720, 34)); }
            if (hud.hintsText != null) { Text(hud.hintsText.gameObject, 13, TextDim, TextAlignmentOptions.Center); Place(hud.hintsText.transform, root, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 14), new Vector2(760, 22)); }

            // --- vitals slot (bottom-left): oxygen + flashlight (reserved)
            var vp = Panel(root, "VitalsPanel", Navy);
            Place(vp.transform, root, new Vector2(0, 0), new Vector2(0, 0), new Vector2(16, 16), new Vector2(230, 64));
            hud.oxygenText = Text(Child(vp.transform, "OxygenText"), 18, TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
            Place(hud.oxygenText.transform, vp.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -6), new Vector2(206, 26));
            hud.flashlightText = Text(Child(vp.transform, "FlashlightText"), 14, TextDim, TextAlignmentOptions.Left);
            Place(hud.flashlightText.transform, vp.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -36), new Vector2(206, 22));

            // --- minimap slot (bottom-right, reserved for Stage B static map)
            var mm = Panel(root, "MinimapSlot", NavySoft);
            hud.minimapSlot = Place(mm.transform, root, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-16, 16), new Vector2(200, 200));
            var mmLabel = Text(Child(mm.transform, "MinimapLabel"), 13, TextDim, TextAlignmentOptions.Center);
            mmLabel.text = "MAP";
            Place(mmLabel.transform, mm.transform, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(180, 20));

            // --- pause panel (full screen, hidden)
            var pp = Panel(root, "PausePanel", new Color(0.04f, 0.08f, 0.15f, 0.78f));
            Stretch(pp.transform, root);
            var pt = Text(Child(pp.transform, "PauseTitle"), 44, Cyan, TextAlignmentOptions.Center, FontStyles.Bold);
            pt.text = "PAUSED";
            Place(pt.transform, pp.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 30), new Vector2(600, 60));
            var ps = Text(Child(pp.transform, "PauseHint"), 18, TextMain, TextAlignmentOptions.Center);
            ps.text = "Esc  Resume";
            Place(ps.transform, pp.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -24), new Vector2(600, 30));
            pp.transform.SetAsLastSibling();
            pp.gameObject.SetActive(false);
            hud.pausePanel = pp.gameObject;

            hud.missions = missions; hud.inventory = inventory;
            EditorUtility.SetDirty(hud);
            log.AppendLine("HUD rebuilt: reference 1280x720, match 0.5, " + hud.transform.childCount + " top-level elements");
        }
    }
}


namespace OceanSecrets.EditorTools
{
    /// <summary>
    /// Stage B1 scene integration (idempotent): lab spawn, research terminal, analyzer, sample pickups, story bridge,
    /// objective guidance, research panel + guidance HUD. Also the collectible reachability analysis.
    /// Menu: OceanSecrets/Stage B1/Integrate First Expedition, OceanSecrets/Stage B1/Reachability Report
    /// </summary>
    public static class StageB1Setup
    {
        const string ScenePath = "Assets/OceanSecrets/Scenes/OceanSecrets_Gameplay.unity";
        public const string ReportPath = "Docs/Stage_B1_First_Expedition/reachability_raw.txt";
        static readonly Color Navy = new Color32(0x0B, 0x14, 0x26, 0xF0);
        static readonly Color NavySoft = new Color32(0x0B, 0x14, 0x26, 0xB3);
        static readonly Color Deep = new Color32(0x12, 0x3A, 0x5A, 0xFF);
        static readonly Color Cyan = new Color32(0x3F, 0xE0, 0xFF, 0xFF);
        static readonly Color TextMain = new Color32(0xE6, 0xF4, 0xFF, 0xFF);
        static readonly Color TextDim = new Color32(0x8F, 0xB3, 0xCC, 0xFF);

        [MenuItem("OceanSecrets/Stage B1/Integrate First Expedition")]
        public static void RunMenu() { Debug.Log(Run()); }
        [MenuItem("OceanSecrets/Stage B1/Reachability Report")]
        public static void ReachMenu() { Debug.Log(RunReachability()); }

        static Transform FindAny(string name)
        {
            foreach (var r in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
        static T GetOrAdd<T>(GameObject g) where T : Component { var c = g.GetComponent<T>(); return c != null ? c : g.AddComponent<T>(); }
        static Transform Child(Transform parent, string name, bool rect = false)
        {
            var t = parent.Find(name);
            if (t == null) { var go = rect ? new GameObject(name, typeof(RectTransform)) : new GameObject(name); t = go.transform; t.SetParent(parent, false); }
            return t;
        }

        public static string Run()
        {
            var log = new StringBuilder();
            var scene = SceneManager.GetActiveScene();
            if (scene.path != ScenePath) return "ABORT: active scene is " + scene.path;
            if (EditorApplication.isPlaying) return "ABORT: playing";

            var mission = StageASetup.EnsureMission(log);
            var gm = Object.FindAnyObjectByType<GameManager>();
            var mm = Object.FindAnyObjectByType<MissionManager>();
            var inv = Object.FindAnyObjectByType<InventoryManager>();
            var nav = Object.FindAnyObjectByType<NavigationRegistry>();
            var player = Object.FindAnyObjectByType<PlayerController>();
            var airlock = Object.FindAnyObjectByType<AirlockController>();
            var cam = Object.FindAnyObjectByType<ThirdPersonCamera>();
            var hud = Object.FindAnyObjectByType<GameplayHUD>(FindObjectsInactive.Include);
            if (gm == null || mm == null || inv == null || nav == null || player == null || airlock == null || hud == null) return "ABORT: Stage A systems missing";
            mm.definition = mission;

            // --- lab spawn marker (existing marker group), facing the research terminal
            var spawnGroup = FindAny("Markers_player_spawn");
            var spawn = Child(spawnGroup, "PlayerSpawn_Lab");
            var terminalObj = FindAny("Terminal_Lab_Wall");
            var termCenter = terminalObj.GetComponent<Renderer>().bounds.center;
            var spawnPos = new Vector3(-11.5f, 0.57f, -1.0f);
            var look = termCenter - spawnPos; look.y = 0f;
            spawn.SetPositionAndRotation(spawnPos, Quaternion.LookRotation(look.normalized, Vector3.up));
            gm.playerSpawn = spawn;
            Physics.SyncTransforms();
            bool spawnFree = !Physics.CheckCapsule(spawnPos + Vector3.up * 0.35f, spawnPos + Vector3.up * 1.6f, 0.3f, ~0, QueryTriggerInteraction.Ignore);
            log.AppendLine("lab spawn " + spawnPos + " yaw " + spawn.eulerAngles.y.ToString("F0") + " capsuleFree=" + spawnFree);

            // --- HUD: research panel + guidance
            var panel = BuildResearchPanel(hud, log);
            var guideUi = BuildGuidanceHud(hud, log);

            // --- systems
            var systems = gm.transform.parent;
            var bridge = GetOrAdd<StoryProgressBridge>(Child(systems, "StoryProgressBridge").gameObject);
            bridge.missions = mm; bridge.player = player; bridge.airlock = airlock;
            var guidance = GetOrAdd<ObjectiveGuidance>(Child(systems, "ObjectiveGuidance").gameObject);
            guidance.navigation = nav; guidance.missions = mm; guidance.player = player.transform; guidance.viewer = cam != null ? cam.transform : null;
            guideUi.guidance = guidance;
            EditorUtility.SetDirty(bridge); EditorUtility.SetDirty(guidance); EditorUtility.SetDirty(guideUi);

            // --- research terminal
            var term = GetOrAdd<ResearchTerminal>(terminalObj.gameObject);
            term.missions = mm; term.inventory = inv; term.panel = panel; term.radius = 2.2f; term.requireLineOfSight = true;
            var tp = Child(terminalObj, "InteractPoint");
            tp.position = termCenter + new Vector3(-0.1f, 0f, 0f);      // lab-side face of the wall terminal
            term.interactionPoint = tp;
            EditorUtility.SetDirty(term);

            // --- analyzer (Specimen_Tank_01) - interaction point on the lab-facing (west) surface
            var tank = FindAny("Specimen_Tank_01");
            var tb = tank.GetComponent<Renderer>().bounds;
            var an = GetOrAdd<ResearchAnalyzer>(tank.gameObject);
            an.missions = mm; an.inventory = inv; an.panel = panel; an.radius = 2.2f; an.requireLineOfSight = true;
            var ap = Child(tank, "InteractPoint");
            ap.position = new Vector3(tb.min.x - 0.1f, 1.3f, tb.center.z);
            an.interactionPoint = ap;
            EditorUtility.SetDirty(an);
            log.AppendLine("terminal + analyzer wired");

            // --- sample pickups (repair parts stay data-only until Stage B2/C)
            int n = 0;
            foreach (var item in Object.FindObjectsByType<CollectibleItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (item.category != ItemCategory.ResearchSample) continue;
                var pk = GetOrAdd<CollectiblePickup>(item.gameObject);
                pk.inventory = inv; pk.missions = mm; pk.radius = 3.2f; pk.requireLineOfSight = true;
                var r = item.GetComponent<Renderer>();
                var p = Child(item.transform, "InteractPoint");
                p.position = r != null ? r.bounds.center : item.transform.position;
                pk.interactionPoint = p;
                EditorUtility.SetDirty(pk); n++;
            }
            log.AppendLine("sample pickups: " + n);

            EditorUtility.SetDirty(gm); EditorUtility.SetDirty(mm);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            log.AppendLine("scene saved");
            return log.ToString();
        }

        // ------------------------------------------------------------------ UI
        static RectTransform Place(Transform t, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var r = t as RectTransform ?? t.gameObject.AddComponent<RectTransform>();
            r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size; r.localScale = Vector3.one; r.localRotation = Quaternion.identity;
            return r;
        }
        static Image Img(Transform t, Color c, bool raycast = false) { var i = GetOrAdd<Image>(t.gameObject); i.color = c; i.raycastTarget = raycast; return i; }
        static TMP_Text Txt(Transform t, float size, Color c, TextAlignmentOptions a, FontStyles s = FontStyles.Normal, bool wrap = false)
        {
            TMP_Text x = t.GetComponent<TMP_Text>(); if (x == null) x = t.gameObject.AddComponent<TextMeshProUGUI>();
            x.fontSize = size; x.color = c; x.alignment = a; x.fontStyle = s; x.raycastTarget = false;
            x.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap; x.overflowMode = TextOverflowModes.Ellipsis; x.richText = true;
            return x;
        }

        static ResearchPanelUI BuildResearchPanel(GameplayHUD hud, StringBuilder log)
        {
            var root = hud.transform;
            var ctrl = Child(root, "ResearchPanelController", true);
            Place(ctrl, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var ui = GetOrAdd<ResearchPanelUI>(ctrl.gameObject);
            var win = Child(ctrl, "ResearchPanel", true);
            Place(win, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 20), new Vector2(600, 340));
            Img(win, Navy);
            var top = Child(win, "TopBar", true); Place(top, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, new Vector2(600, 4)); Img(top, Cyan);
            ui.headerText = Txt(Child(win, "Header", true), 14, Cyan, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            Place(ui.headerText.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -18), new Vector2(540, 20));
            ui.titleText = Txt(Child(win, "Title", true), 24, TextMain, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            Place(ui.titleText.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -40), new Vector2(544, 34));
            var line = Child(win, "Divider", true); Place(line, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -80), new Vector2(544, 1)); Img(line, TextDim);
            ui.bodyText = Txt(Child(win, "Body", true), 18, TextMain, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
            ui.bodyText.overflowMode = TextOverflowModes.Overflow;
            Place(ui.bodyText.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(28, -94), new Vector2(544, 180));
            var btn = Child(win, "CloseButton", true);
            Place(btn, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-24, 20), new Vector2(170, 40));
            var bimg = Img(btn, Deep, true);
            var b = GetOrAdd<Button>(btn.gameObject);
            b.targetGraphic = bimg;
            var colors = b.colors; colors.normalColor = Color.white; colors.highlightedColor = new Color(0.75f, 0.95f, 1f); colors.selectedColor = new Color(0.75f, 0.95f, 1f); colors.pressedColor = new Color(0.5f, 0.85f, 1f); b.colors = colors;
            var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav;
            var bl = Txt(Child(btn, "Label", true), 16, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
            bl.text = "CLOSE  <color=#8FB3CC>[Enter]</color>";
            var blr = bl.rectTransform; blr.anchorMin = Vector2.zero; blr.anchorMax = Vector2.one; blr.offsetMin = blr.offsetMax = Vector2.zero;
            var hint = Txt(Child(win, "KeyHint", true), 13, TextDim, TextAlignmentOptions.BottomLeft);
            hint.text = "Enter / Space / Esc  close";
            Place(hint.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(28, 30), new Vector2(300, 20));
            ui.root = win.gameObject; ui.closeButton = b;
            win.gameObject.SetActive(false);
            ctrl.SetAsLastSibling();
            var pause = root.Find("PausePanel"); if (pause != null) pause.SetAsLastSibling();   // pause overlay stays on top
            EditorUtility.SetDirty(ui);
            log.AppendLine("research panel built");
            return ui;
        }

        static GuidanceIndicatorUI BuildGuidanceHud(GameplayHUD hud, StringBuilder log)
        {
            var root = hud.transform;
            var ctrl = Child(root, "GuidanceController", true);
            Place(ctrl, new Vector2(0.5f, 1), new Vector2(0.5f, 1), Vector2.zero, Vector2.zero);
            var ui = GetOrAdd<GuidanceIndicatorUI>(ctrl.gameObject);
            var panel = Child(root, "GuidancePanel", true);
            Place(panel, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(45, -16), new Vector2(350, 54));   // between mission panel (x<=486) and notifications (x>=884)
            Img(panel, NavySoft);
            var arrow = Child(panel, "Arrow", true);
            Place(arrow, new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(28, 0), new Vector2(30, 30));
            var at = Txt(arrow, 26, Cyan, TextAlignmentOptions.Center, FontStyles.Bold); at.text = "▲";
            ui.labelText = Txt(Child(panel, "Label", true), 12, Cyan, TextAlignmentOptions.TopLeft, FontStyles.Bold);
            Place(ui.labelText.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(54, -6), new Vector2(286, 18));
            ui.targetText = Txt(Child(panel, "Target", true), 16, TextMain, TextAlignmentOptions.TopLeft);
            Place(ui.targetText.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(54, -24), new Vector2(286, 24));
            ui.root = panel.gameObject; ui.arrow = arrow as RectTransform;
            EditorUtility.SetDirty(ui);
            log.AppendLine("guidance HUD built (top, 350x54 at x+45)");
            return ui;
        }

        // ------------------------------------------------------------------ reachability (diver capsule free-space search)
        const float DiverRadius = 0.36f, Margin = 0.06f, WaterTop = 29.3f;

        static bool Free(Vector3 c) => c.y < WaterTop && !Physics.CheckSphere(c, DiverRadius + Margin, ~0, QueryTriggerInteraction.Ignore);
        static bool Edge(Vector3 a, Vector3 b) => !Physics.CheckCapsule(a, b, DiverRadius + Margin * 0.5f, ~0, QueryTriggerInteraction.Ignore);

        struct Result { public bool reached; public Vector3 goal; public int expanded; public float pathLen; public string note; }

        /// <summary>BFS on a grid of 'cell' metres inside 'box', from 'start' to any free cell within 'reach' of 'target' with line of sight.</summary>
        static Result Search(Vector3 start, Vector3 target, float reach, Bounds box, float cell, int maxNodes)
        {
            var res = new Result();
            Vector3 o = box.min;
            int nx = Mathf.CeilToInt(box.size.x / cell), ny = Mathf.CeilToInt(box.size.y / cell), nz = Mathf.CeilToInt(box.size.z / cell);
            System.Func<int, int, int, Vector3> P = (x, y, z) => o + new Vector3((x + 0.5f) * cell, (y + 0.5f) * cell, (z + 0.5f) * cell);
            var startIdx = new Vector3Int(Mathf.Clamp((int)((start.x - o.x) / cell), 0, nx - 1), Mathf.Clamp((int)((start.y - o.y) / cell), 0, ny - 1), Mathf.Clamp((int)((start.z - o.z) / cell), 0, nz - 1));
            if (!Free(P(startIdx.x, startIdx.y, startIdx.z))) { res.note = "start cell blocked"; return res; }
            var prev = new Dictionary<Vector3Int, Vector3Int>(); var q = new Queue<Vector3Int>(); var closed = new HashSet<Vector3Int>();
            prev[startIdx] = startIdx; q.Enqueue(startIdx);
            var dirs = new[] { new Vector3Int(1, 0, 0), new Vector3Int(-1, 0, 0), new Vector3Int(0, 1, 0), new Vector3Int(0, -1, 0), new Vector3Int(0, 0, 1), new Vector3Int(0, 0, -1) };
            while (q.Count > 0 && res.expanded < maxNodes)
            {
                var c = q.Dequeue(); res.expanded++;
                var cp = P(c.x, c.y, c.z);
                if (Vector3.Distance(cp, target) <= reach && Interactable.HasLineOfSight(cp, target, null))
                {
                    res.reached = true; res.goal = cp;
                    float len = 0f; var k = c; while (!k.Equals(prev[k])) { len += cell; k = prev[k]; }
                    res.pathLen = len; return res;
                }
                foreach (var d in dirs)
                {
                    var nb = c + d;
                    if (nb.x < 0 || nb.y < 0 || nb.z < 0 || nb.x >= nx || nb.y >= ny || nb.z >= nz || prev.ContainsKey(nb) || closed.Contains(nb)) continue;
                    var np = P(nb.x, nb.y, nb.z);
                    if (!Free(np)) { closed.Add(nb); continue; }      // solid cell: never revisit
                    if (!Edge(cp, np)) continue;                      // thin wall between the two cells: may be reachable from elsewhere
                    prev[nb] = c; q.Enqueue(nb);
                }
            }
            res.note = res.expanded >= maxNodes ? "node budget exhausted" : "no free path in search box";
            return res;
        }

        static Bounds Box(Vector3 a, Vector3 b, float pad)
        {
            var bb = new Bounds(a, Vector3.zero); bb.Encapsulate(b); bb.Expand(pad * 2f);
            if (bb.max.y > WaterTop) { var mx = bb.max; mx.y = WaterTop; bb.SetMinMax(bb.min, mx); }
            return bb;
        }

        public static string RunReachability()
        {
            Physics.SyncTransforms();
            var sb = new StringBuilder();
            sb.AppendLine("STAGE B1 REACHABILITY (diver capsule r=0.36 m + 0.06 margin, free-space BFS with 6-neighbour capsule sweeps; edit-mode physics)");
            sb.AppendLine("Pickup reach = CollectiblePickup.radius - 0.2 m measured from the interactor origin (~capsule centre), line of sight required.");
            var gate = new Vector3(0f, 2.5f, -24f);        // open water just outside the station gate (StationEntrance_Marker is at z -20.5)
            sb.AppendLine("gate start " + gate + " free=" + Free(gate));
            var nav = Object.FindAnyObjectByType<NavigationRegistry>();
            foreach (var pk in Object.FindObjectsByType<CollectiblePickup>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                var item = pk.Item; var target = pk.Point; float reach = pk.radius - 0.2f;
                bool buried = Physics.CheckSphere(target, 0.08f, ~0, QueryTriggerInteraction.Ignore);
                RaycastHit gh; float ground = Physics.Raycast(target + Vector3.up * 3f, Vector3.down, out gh, 10f, ~0, QueryTriggerInteraction.Ignore) ? gh.point.y : float.NaN;
                // segment 1: station gate -> entrance (or straight to target for open-water samples)
                Transform entrance = null;
                if (nav != null && nav.TryGet(item.navigationId, out var loc) && loc.approachWaypoints != null && loc.approachWaypoints.Length > 0) entrance = loc.approachWaypoints[0];
                string line = item.itemId + " (" + pk.name + ") target=" + target.ToString("F2") + " groundBelow=" + ground.ToString("F2") + " insideGeometry=" + buried;
                Result r1, r2 = new Result();
                if (entrance != null)
                {
                    var outside = entrance.position + Vector3.up * 1.0f;
                    if (!Free(outside)) outside += Vector3.up * 1.5f;
                    r1 = Search(gate, outside, 2.5f, Box(gate, outside, 10f), 1.5f, 400000);
                    line += "\n   seg1 gate->" + entrance.name + ": " + (r1.reached ? "PATH " + r1.pathLen.ToString("F0") + " m" : "NO PATH (" + r1.note + ")") + " nodes=" + r1.expanded;
                    r2 = Search(outside, target, reach, Box(outside, target, 8f), 0.5f, 900000);
                    line += "\n   seg2 " + entrance.name + "->item (0.5 m grid): " + (r2.reached ? "PATH " + r2.pathLen.ToString("F0") + " m, approach " + r2.goal.ToString("F2") : "NO PATH (" + r2.note + ")") + " nodes=" + r2.expanded;
                }
                else
                {
                    r1 = new Result { reached = true };
                    r2 = Search(gate, target, reach, Box(gate, target, 10f), 1.0f, 900000);
                    line += "\n   gate->item (1.0 m grid): " + (r2.reached ? "PATH " + r2.pathLen.ToString("F0") + " m, approach " + r2.goal.ToString("F2") : "NO PATH (" + r2.note + ")") + " nodes=" + r2.expanded;
                }
                pk.approachValidated = r1.reached && r2.reached;
                pk.approachPosition = r2.reached ? r2.goal : Vector3.zero;
                EditorUtility.SetDirty(pk);
                line += "\n   RESULT: " + (pk.approachValidated ? "GEOMETRIC PATH FOUND" : "NOT REACHABLE BY SEARCH");
                sb.AppendLine(line);
            }
            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, sb.ToString());
            return sb.ToString();
        }
    }
}


namespace OceanSecrets.EditorTools
{
    /// <summary>Stage B2 (oxygen) + B3 (navigation map) scene integration. Idempotent. Menu: OceanSecrets/Stage B2-B3/Integrate</summary>
    public static class StageB23Setup
    {
        public const string MapPng = "Assets/OceanSecrets/UI/Map/OceanSecrets_Map.png";
        static readonly Color Navy = new Color32(0x0B, 0x14, 0x26, 0xEB);
        static readonly Color NavySoft = new Color32(0x0B, 0x14, 0x26, 0xB3);
        static readonly Color Deep = new Color32(0x12, 0x3A, 0x5A, 0xFF);
        static readonly Color Cyan = new Color32(0x3F, 0xE0, 0xFF, 0xFF);
        static readonly Color TextMain = new Color32(0xE6, 0xF4, 0xFF, 0xFF);
        static readonly Color TextDim = new Color32(0x8F, 0xB3, 0xCC, 0xFF);

        [MenuItem("OceanSecrets/Stage B2-B3/Integrate")]
        public static void RunMenu() { Debug.Log(Run(true)); }

        static Transform FindAny(string name)
        {
            foreach (var r in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
        static T GetOrAdd<T>(GameObject g) where T : Component { var c = g.GetComponent<T>(); return c != null ? c : g.AddComponent<T>(); }
        static Transform Child(Transform parent, string name)
        {
            var t = parent.Find(name);
            if (t == null) { var go = new GameObject(name, typeof(RectTransform)); t = go.transform; t.SetParent(parent, false); }
            return t;
        }
        static RectTransform Place(Transform t, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            var r = (RectTransform)t; r.anchorMin = r.anchorMax = anchor; r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = size; r.localScale = Vector3.one; r.localRotation = Quaternion.identity; return r;
        }
        static RectTransform Stretch(Transform t, float inset = 0f)
        {
            var r = (RectTransform)t; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.pivot = new Vector2(0.5f, 0.5f); r.offsetMin = new Vector2(inset, inset); r.offsetMax = new Vector2(-inset, -inset); r.localScale = Vector3.one; r.localRotation = Quaternion.identity; return r;
        }
        static Image Img(Transform t, Color c, Sprite s = null, bool ray = false) { var i = GetOrAdd<Image>(t.gameObject); i.color = c; i.sprite = s; i.raycastTarget = ray; return i; }
        static TMP_Text Txt(Transform t, float size, Color c, TextAlignmentOptions a, FontStyles st = FontStyles.Normal, bool wrap = false)
        {
            TMP_Text x = t.GetComponent<TMP_Text>(); if (x == null) x = t.gameObject.AddComponent<TextMeshProUGUI>();
            x.fontSize = size; x.color = c; x.alignment = a; x.fontStyle = st; x.raycastTarget = false; x.richText = true;
            x.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap; x.overflowMode = TextOverflowModes.Overflow;
            return x;
        }
        static Button Btn(Transform t, string label, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            Place(t, anchor, pivot, pos, size);
            var img = Img(t, Deep, null, true);
            var b = GetOrAdd<Button>(t.gameObject); b.targetGraphic = img;
            var c = b.colors; c.highlightedColor = new Color(0.75f, 0.95f, 1f); c.selectedColor = new Color(0.75f, 0.95f, 1f); c.pressedColor = new Color(0.5f, 0.85f, 1f); b.colors = c;
            var n = b.navigation; n.mode = Navigation.Mode.None; b.navigation = n;
            var l = Txt(Child(t, "Label"), 16, TextMain, TextAlignmentOptions.Center, FontStyles.Bold); l.text = label; Stretch(l.transform);
            return b;
        }

        // ------------------------------------------------------------------ static map capture (edit mode, one time)
        public static Sprite CaptureMap(NavigationRegistry nav, StringBuilder log, bool force)
        {
            if (!force && File.Exists(MapPng)) { log.AppendLine("map png exists (kept)"); return LoadSprite(); }
            var b = nav.bounds; var center = new Vector3((b.min.x + b.max.x) * 0.5f, 90f, (b.min.y + b.max.y) * 0.5f);
            var go = new GameObject("TempMapCaptureCam"); var cam = go.AddComponent<Camera>();
            cam.orthographic = true; cam.orthographicSize = (b.max.y - b.min.y) * 0.5f; cam.aspect = 1f;
            cam.transform.SetPositionAndRotation(center, Quaternion.Euler(90f, 0f, 0f));
            cam.nearClipPlane = 1f; cam.farClipPlane = 140f; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.03f, 0.08f, 0.15f);
            var ucd = GetOrAdd<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>(go); ucd.renderPostProcessing = false;
            var water = FindAny("Ocean_WaterSurface"); var wr = water != null ? water.GetComponent<Renderer>() : null; bool wrWas = wr != null && wr.enabled;
            bool fog = RenderSettings.fog; var amb = RenderSettings.ambientLight;
            var rt = new RenderTexture(1024, 1024, 24);
            try
            {
                if (wr != null) wr.enabled = false;
                RenderSettings.fog = false; RenderSettings.ambientLight = new Color(0.55f, 0.6f, 0.65f);
                cam.targetTexture = rt; cam.Render();
                RenderTexture.active = rt; var tex = new Texture2D(1024, 1024, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1024, 1024), 0, 0); tex.Apply(); RenderTexture.active = null;
                Directory.CreateDirectory(Path.GetDirectoryName(MapPng));
                File.WriteAllBytes(MapPng, tex.EncodeToPNG()); Object.DestroyImmediate(tex);
            }
            finally
            {
                if (wr != null) wr.enabled = wrWas; RenderSettings.fog = fog; RenderSettings.ambientLight = amb;
                cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(go);
            }
            AssetDatabase.ImportAsset(MapPng, ImportAssetOptions.ForceUpdate);
            var ti = (TextureImporter)AssetImporter.GetAtPath(MapPng);
            ti.textureType = TextureImporterType.Sprite; ti.spriteImportMode = SpriteImportMode.Single; ti.mipmapEnabled = false; ti.maxTextureSize = 1024; ti.textureCompression = TextureImporterCompression.Compressed; ti.wrapMode = TextureWrapMode.Clamp;
            ti.SaveAndReimport();
            log.AppendLine("map captured -> " + MapPng + " (ortho top-down, bounds " + b.min + ".." + b.max + ", +Z up)");
            return LoadSprite();
        }
        static Sprite LoadSprite() => AssetDatabase.LoadAssetAtPath<Sprite>(MapPng);

        public static string Run(bool recaptureMap)
        {
            var log = new StringBuilder();
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying) return "ABORT: playing";
            var gm = Object.FindAnyObjectByType<GameManager>(); var mm = Object.FindAnyObjectByType<MissionManager>(); var nav = Object.FindAnyObjectByType<NavigationRegistry>();
            var guidance = Object.FindAnyObjectByType<ObjectiveGuidance>(); var player = Object.FindAnyObjectByType<PlayerController>(); var airlock = Object.FindAnyObjectByType<AirlockController>();
            var cam = Object.FindAnyObjectByType<ThirdPersonCamera>(); var hud = Object.FindAnyObjectByType<GameplayHUD>(FindObjectsInactive.Include);
            if (gm == null || mm == null || nav == null || guidance == null || player == null || hud == null) return "ABORT: earlier stage systems missing";
            var mapSprite = CaptureMap(nav, log, recaptureMap);
            var knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            var root = hud.transform;

            // ---------------- B2 oxygen manager + depletion screen
            var ox = GetOrAdd<OxygenManager>(Child(gm.transform.parent, "OxygenManager").gameObject);
            ox.player = player; ox.airlock = airlock; ox.capacitySeconds = 720f;
            var dep = Child(root, "OxygenDepletedPanel"); Stretch(dep); Img(dep, new Color(0.10f, 0.02f, 0.05f, 0.88f), null, true);
            var dt = Txt(Child(dep, "Title"), 40, new Color32(0xFF, 0x4D, 0x5E, 0xFF), TextAlignmentOptions.Center, FontStyles.Bold); dt.text = "OXYGEN DEPLETED";
            Place(dt.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 60), new Vector2(700, 56));
            var db = Txt(Child(dep, "Body"), 18, TextMain, TextAlignmentOptions.Center, FontStyles.Normal, true);
            db.text = "You lost consciousness. The station rescue system brought you back.\nCollected samples and mission progress are kept.";
            Place(db.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 0), new Vector2(700, 60));
            ox.retryButton = Btn(Child(dep, "RetryButton"), "RETRY  <color=#8FB3CC>[Enter]</color>", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -70), new Vector2(220, 44));
            ox.depletedRoot = dep.gameObject; dep.gameObject.SetActive(false);
            EditorUtility.SetDirty(ox);

            // ---------------- B2 oxygen bar in the vitals panel
            var vitals = root.Find("VitalsPanel");
            if (vitals != null)
            {
                Place(hud.oxygenText.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -5), new Vector2(206, 24));
                var bg = Child(vitals, "OxygenBarBG"); Place(bg, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -32), new Vector2(206, 8)); Img(bg, new Color32(0x12, 0x3A, 0x5A, 0xFF));
                var fill = Child(bg, "Fill"); var fr = Stretch(fill); fr.anchorMax = new Vector2(1f, 1f); var fi = Img(fill, Cyan);
                Place(hud.flashlightText.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(12, -42), new Vector2(206, 18));
                hud.flashlightText.fontSize = 13;
                var oh = GetOrAdd<OxygenHUD>(vitals.gameObject); oh.oxygen = ox; oh.label = hud.oxygenText; oh.fill = fr; oh.fillImage = fi;
                EditorUtility.SetDirty(oh);
            }

            // ---------------- B2 refills (5 portable tanks + station panel)
            int tanks = 0;
            for (int i = 1; i <= 5; i++)
            {
                var t = FindAny("OxygenTank_Portable_0" + i); if (t == null) { log.AppendLine("WARNING missing tank " + i); continue; }
                var rf = GetOrAdd<OxygenRefill>(t.gameObject); rf.oxygen = ox; rf.tankId = "oxygen.tank" + i; rf.uses = 1; rf.refillSeconds = 300f; rf.radius = 3.2f; rf.requireLineOfSight = true;
                var ip = t.Find("InteractPoint"); if (ip == null) { ip = new GameObject("InteractPoint").transform; ip.SetParent(t, false); }
                var r = t.GetComponent<Renderer>(); ip.position = r != null ? r.bounds.center : t.position; rf.interactionPoint = ip;
                EditorUtility.SetDirty(rf); tanks++;
            }
            var st = FindAny("OxygenRefill_ControlPanel");
            if (st != null)
            {
                var rf = GetOrAdd<OxygenRefill>(st.gameObject); rf.oxygen = ox; rf.tankId = "oxygen.station"; rf.uses = 0; rf.refillSeconds = 0f; rf.radius = 2.2f; rf.requireLineOfSight = true;
                var r = st.GetComponent<Renderer>(); var ip = st.Find("InteractPoint"); if (ip == null) { ip = new GameObject("InteractPoint").transform; ip.SetParent(st, false); }
                ip.position = r != null ? r.bounds.center + new Vector3(-0.15f, 0f, 0f) : st.position; rf.interactionPoint = ip;
                EditorUtility.SetDirty(rf); tanks++;
            }
            log.AppendLine("oxygen refills: " + tanks);

            // ---------------- B3 minimap
            var slot = root.Find("MinimapSlot");
            GetOrAdd<Canvas>(slot.gameObject);   // isolation sub-canvas: the moving minimap no longer rebatches the whole HUD
            var ctrl = Child(root, "NavigationMapController"); Place(ctrl, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            var ui = GetOrAdd<NavigationMapUI>(ctrl.gameObject);
            ui.navigation = nav; ui.guidance = guidance; ui.missions = mm; ui.player = player.transform; ui.viewer = cam != null ? cam.transform : null; ui.mapSprite = mapSprite; ui.circleSprite = knob;
            var vp = Child(slot, "MinimapViewport"); Stretch(vp, 4f); GetOrAdd<RectMask2D>(vp.gameObject); Img(vp, new Color(0.03f, 0.08f, 0.15f, 1f));
            var mmap = Child(vp, "MinimapMap"); Place(mmap, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(500, 500)); Img(mmap, new Color(0.8f, 0.9f, 1f, 0.95f), mapSprite);
            var wp = Child(vp, "MinimapWaypoint"); Place(wp, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(16, 16)); Img(wp, NavigationMapUI.WaypointYellow, knob);
            var arrow = Child(vp, "MinimapArrow"); Place(arrow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24, 24));
            var at = Txt(arrow, 22, Cyan, TextAlignmentOptions.Center, FontStyles.Bold); at.text = "▲";
            var north = Child(slot, "North"); Place(north, new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(30, 18)); Txt(north, 13, TextMain, TextAlignmentOptions.Center, FontStyles.Bold).text = "N";
            var lbl = slot.Find("MinimapLabel"); if (lbl != null) lbl.gameObject.SetActive(false);
            var mkey = Child(slot, "MapKey"); Place(mkey, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-6, 4), new Vector2(60, 16)); Txt(mkey, 11, TextDim, TextAlignmentOptions.BottomRight).text = "M  map";
            ui.minimapViewport = (RectTransform)vp; ui.minimapMap = (RectTransform)mmap; ui.minimapArrow = (RectTransform)arrow; ui.minimapWaypoint = (RectTransform)wp;
            north.SetAsLastSibling(); mkey.SetAsLastSibling();

            // ---------------- B3 full map (M)
            var mp = Child(root, "MapPanel"); Stretch(mp); Img(mp, new Color(0.02f, 0.05f, 0.10f, 0.94f), null, true);
            var frame = Child(mp, "MapFrame"); Place(frame, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-150, 0), new Vector2(580, 580)); Img(frame, Cyan);
            var fmap = Child(frame, "FullMap"); Stretch(fmap, 2f); Img(fmap, new Color(0.85f, 0.92f, 1f, 1f), mapSprite);
            var fwp = Child(fmap, "FullWaypoint"); Place(fwp, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26, 26)); Img(fwp, new Color(1f, 0.88f, 0.29f, 0.85f), knob);
            var farrow = Child(fmap, "FullArrow"); Place(farrow, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(26, 26));
            Txt(farrow, 24, Cyan, TextAlignmentOptions.Center, FontStyles.Bold).text = "▲";
            var side = Child(mp, "MapSide"); Place(side, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(305, 0), new Vector2(290, 580)); Img(side, Navy);
            var title = Txt(Child(side, "Title"), 24, Cyan, TextAlignmentOptions.TopLeft, FontStyles.Bold); title.text = "OCEAN MAP";
            Place(title.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -16), new Vector2(250, 32));
            var legend = Txt(Child(side, "Legend"), 15, TextMain, TextAlignmentOptions.TopLeft, FontStyles.Normal, true);
            legend.text = "<color=#3FE0FF>▲</color>  You\n<color=#FFFFFF>■</color>  Research station\n<color=#8FE8FF>◆</color>  Landmark\n<color=#4A9BFF>●</color>  Research sample\n<color=#FF9A3C>◆</color>  Repair part <color=#8FB3CC>(locked)</color>\n<color=#6BE39A>●</color>  Oxygen tank\n<color=#FFE04A>●</color>  Active waypoint";
            Place(legend.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -60), new Vector2(250, 190));
            var info = Txt(Child(side, "Info"), 16, TextMain, TextAlignmentOptions.TopLeft, FontStyles.Bold, true);
            Place(info.transform, new Vector2(0, 1), new Vector2(0, 1), new Vector2(20, -270), new Vector2(250, 150));
            var hint = Txt(Child(side, "Hint"), 13, TextDim, TextAlignmentOptions.BottomLeft, FontStyles.Normal, true);
            hint.text = "Click a marker to set a waypoint.\nM / Esc  close";
            Place(hint.transform, new Vector2(0, 0), new Vector2(0, 0), new Vector2(20, 74), new Vector2(250, 40));
            ui.closeButton = Btn(Child(side, "CloseButton"), "CLOSE  <color=#8FB3CC>[M]</color>", new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0, 20), new Vector2(240, 42));
            ui.fullRoot = mp.gameObject; ui.fullMap = (RectTransform)fmap; ui.fullArrow = (RectTransform)farrow; ui.fullWaypoint = (RectTransform)fwp; ui.infoText = info;
            mp.gameObject.SetActive(false);
            EditorUtility.SetDirty(ui);

            // sibling order: gameplay HUD < research panel < map < pause < depleted
            var rp = root.Find("ResearchPanelController"); if (rp != null) rp.SetAsLastSibling();
            ctrl.SetAsLastSibling(); mp.SetAsLastSibling();
            var pause = root.Find("PausePanel"); if (pause != null) pause.SetAsLastSibling();
            dep.SetAsLastSibling();
            log.AppendLine("minimap + full map built; depleted panel built");

            EditorUtility.SetDirty(hud);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            log.AppendLine("scene saved");
            return log.ToString();
        }
    }
}

namespace OceanSecrets.EditorTools
{
    /// <summary>Stage C1+C2 scene integration (idempotent). Menu: OceanSecrets/Stage C/Integrate</summary>
    public static class StageCSetup
    {
        [MenuItem("OceanSecrets/Stage C/Integrate")]
        public static void RunMenu() { Debug.Log(Run()); }

        static Transform FindAny(string name)
        {
            foreach (var r in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
        static T GetOrAdd<T>(GameObject g) where T : Component { var c = g.GetComponent<T>(); return c != null ? c : g.AddComponent<T>(); }
        static Transform Child(Transform parent, string name) { var t = parent.Find(name); if (t == null) { t = new GameObject(name).transform; t.SetParent(parent, false); } return t; }

        static Material Mat(string path, Color baseColor, Color emission)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", baseColor);
            if (emission.maxColorComponent > 0f) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            EditorUtility.SetDirty(m);
            return m;
        }

        public static string Run()
        {
            var log = new StringBuilder();
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying) return "ABORT: playing";
            var mission = StageASetup.EnsureMission(log);
            var gm = Object.FindAnyObjectByType<GameManager>(); var mm = Object.FindAnyObjectByType<MissionManager>(); var inv = Object.FindAnyObjectByType<InventoryManager>();
            var nav = Object.FindAnyObjectByType<NavigationRegistry>(); var panel = Object.FindAnyObjectByType<ResearchPanelUI>(); var hud = Object.FindAnyObjectByType<GameplayHUD>(FindObjectsInactive.Include);
            var analyzer = Object.FindAnyObjectByType<ResearchAnalyzer>(); var terminal = Object.FindAnyObjectByType<ResearchTerminal>(); var cam = Object.FindAnyObjectByType<ThirdPersonCamera>();
            if (gm == null || mm == null || inv == null || nav == null || panel == null || analyzer == null || terminal == null || cam == null) return "ABORT: earlier stage systems missing";
            mm.definition = mission;
            var systems = gm.transform.parent;

            // ---- power failure (existing lights only)
            var power = GetOrAdd<PowerFailureController>(Child(systems, "PowerFailureController").gameObject);
            var interior = FindAny("Interior_Lights");
            var station = new List<Light>(); var emergency = new List<Light>();
            foreach (Transform t in interior)
            {
                var l = t.GetComponent<Light>(); if (l == null) continue;
                if (t.name == "Light_Airlock" || t.name == "Light_Vestibule") continue;       // airlock stays on backup power
                station.Add(l);
                if (t.name == "Light_Laboratory" || t.name == "Light_ControlRoom" || t.name == "Light_Hub_West") emergency.Add(l);
            }
            power.stationLights = station.ToArray(); power.emergencyLights = emergency.ToArray();
            var fixtures = new List<Renderer>();
            foreach (Transform t in FindAny("Station_LightFixtures")) if (t.name.StartsWith("Fixture_Emergency") || t.name.StartsWith("Fixture_ExitSign")) { var r = t.GetComponent<Renderer>(); if (r != null) fixtures.Add(r); }
            power.emergencyFixtures = fixtures.ToArray();
            power.emergencyMaterial = Mat("Assets/OceanSecrets/Materials/Gameplay/M_EmergencyRed.mat", new Color(0.35f, 0.02f, 0.02f), new Color(4f, 0.25f, 0.15f));
            EditorUtility.SetDirty(power);
            log.AppendLine("power failure: " + station.Count + " station lights, " + emergency.Count + " re-used as emergency, " + fixtures.Count + " emissive fixtures");

            // ---- analysis
            var analysis = GetOrAdd<ResearchAnalysis>(Child(systems, "ResearchAnalysis").gameObject);
            analysis.missions = mm; analysis.power = power; analysis.panel = panel; analysis.stopAt = 0.65f; analysis.secondsToStop = 20f;
            analyzer.analysis = analysis; terminal.analysis = analysis;
            EditorUtility.SetDirty(analysis); EditorUtility.SetDirty(analyzer); EditorUtility.SetDirty(terminal);

            // ---- diagnostic terminal on the existing power console
            var console = FindAny("PowerActivationConsole");
            var diag = GetOrAdd<DiagnosticTerminal>(console.gameObject);
            diag.missions = mm; diag.panel = panel; diag.analysis = analysis; diag.radius = 2.2f; diag.requireLineOfSight = true;
            var ip = Child(console, "InteractPoint"); var cr = console.GetComponent<Renderer>(); ip.position = cr != null ? cr.bounds.center : console.position; diag.interactionPoint = ip;
            EditorUtility.SetDirty(diag);

            // ---- flashlight prop (simple primitive, no collider) on the lab island table + controller on the gameplay camera
            var parent = FindAny("07_StationInteractive");
            var fl = parent.Find("EmergencyFlashlight");
            if (fl == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder); go.name = "EmergencyFlashlight";
                Object.DestroyImmediate(go.GetComponent<Collider>());
                fl = go.transform; fl.SetParent(parent, false);
            }
            fl.SetPositionAndRotation(new Vector3(-10.0f, 2.04f, -3.2f), Quaternion.Euler(0f, 30f, 90f)); fl.localScale = new Vector3(0.07f, 0.11f, 0.07f);
            fl.GetComponent<Renderer>().sharedMaterial = Mat("Assets/OceanSecrets/Materials/Gameplay/M_FlashlightBody.mat", new Color(1f, 0.78f, 0.1f), new Color(0.35f, 0.25f, 0.02f));
            fl.gameObject.SetActive(true);
            var pick = GetOrAdd<FlashlightPickup>(fl.gameObject); pick.inventory = inv; pick.radius = 2.2f; pick.requireLineOfSight = true;
            var spotT = Child(cam.transform, "FlashlightSpot"); spotT.localPosition = new Vector3(0.25f, -0.2f, 0.4f); spotT.localRotation = Quaternion.identity;
            var spot = GetOrAdd<Light>(spotT.gameObject);
            spot.type = LightType.Spot; spot.range = 18f; spot.spotAngle = 55f; spot.innerSpotAngle = 30f; spot.intensity = 6f; spot.color = new Color(1f, 0.95f, 0.85f);
            spot.shadows = LightShadows.None; spot.renderMode = LightRenderMode.ForcePixel; spot.enabled = false;
            var ctrl = GetOrAdd<FlashlightController>(Child(systems, "FlashlightController").gameObject);
            ctrl.inventory = inv; ctrl.spot = spot; ctrl.hudText = hud != null ? hud.flashlightText : null;
            pick.flashlight = ctrl;
            EditorUtility.SetDirty(pick); EditorUtility.SetDirty(ctrl);

            // ---- navigation entry for the flashlight
            if (!nav.TryGet("loc.flashlight", out _)) { nav.locations.Add(new NavLocation { id = "loc.flashlight", displayName = "Emergency Flashlight", category = NavCategory.Mission, anchor = fl, approachWaypoints = new Transform[0], showOnMap = false }); EditorUtility.SetDirty(nav); }
            log.AppendLine("analysis, diagnostics, flashlight wired; nav problems=" + nav.Validate().Count);

            EditorUtility.SetDirty(mm);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            log.AppendLine("scene saved");
            return log.ToString();
        }
    }
}

namespace OceanSecrets.EditorTools
{
    /// <summary>Stage D1+D2 scene integration (idempotent). Menu: OceanSecrets/Stage D/Integrate</summary>
    public static class StageDSetup
    {
        [MenuItem("OceanSecrets/Stage D/Integrate")]
        public static void RunMenu() { Debug.Log(Run()); }

        static Transform FindAny(string name)
        {
            foreach (var r in SceneManager.GetActiveScene().GetRootGameObjects())
                foreach (var t in r.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }
        static T GetOrAdd<T>(GameObject g) where T : Component { var c = g.GetComponent<T>(); return c != null ? c : g.AddComponent<T>(); }

        public static string Run()
        {
            var log = new StringBuilder();
            var scene = SceneManager.GetActiveScene();
            if (EditorApplication.isPlaying) return "ABORT: playing";
            var mission = StageASetup.EnsureMission(log);
            var mm = Object.FindAnyObjectByType<MissionManager>(); var inv = Object.FindAnyObjectByType<InventoryManager>(); var nav = Object.FindAnyObjectByType<NavigationRegistry>();
            var panel = Object.FindAnyObjectByType<ResearchPanelUI>(); var power = Object.FindAnyObjectByType<PowerFailureController>();
            if (mm == null || inv == null || nav == null || panel == null || power == null) return "ABORT: earlier stage systems missing";
            mm.definition = mission;

            // ---- repair parts: names per story, E pickups (existing meshes/placements)
            var names = new System.Collections.Generic.Dictionary<string, string> { { "part.industrial", "Power Regulator" }, { "part.shipwreck", "Circuit Module" }, { "part.cave", "Generator Coupling" } };
            int n = 0;
            foreach (var item in Object.FindObjectsByType<CollectibleItem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (item.category != ItemCategory.RepairPart) continue;
                if (names.TryGetValue(item.itemId, out var nm)) { item.displayName = nm; if (nav.TryGet(item.navigationId, out var loc)) loc.displayName = nm; }
                var pk = GetOrAdd<CollectiblePickup>(item.gameObject);
                pk.inventory = inv; pk.missions = mm; pk.radius = 3.2f; pk.requireLineOfSight = true;
                var p = item.transform.Find("InteractPoint"); if (p == null) { p = new GameObject("InteractPoint").transform; p.SetParent(item.transform, false); }
                var r = item.GetComponent<Renderer>(); p.position = r != null ? r.bounds.center : item.transform.position; pk.interactionPoint = p;
                EditorUtility.SetDirty(item); EditorUtility.SetDirty(pk); n++;
            }
            EditorUtility.SetDirty(nav);
            log.AppendLine("repair part pickups: " + n);

            // ---- generator repair point (separate anchor so it survives the broken -> repaired visual swap)
            var broken = FindAny("Generator_Broken"); var repaired = FindAny("Generator_Repaired_Visual");
            var parent = FindAny("07_StationInteractive");
            var pt = parent.Find("GeneratorRepairPoint");
            if (pt == null) { pt = new GameObject("GeneratorRepairPoint").transform; pt.SetParent(parent, false); }
            var br = broken.GetComponent<Renderer>();
            pt.position = br != null ? br.bounds.center : broken.position;
            var gen = GetOrAdd<GeneratorRepair>(pt.gameObject);
            gen.missions = mm; gen.inventory = inv; gen.panel = panel; gen.power = power; gen.brokenVisual = broken.gameObject; gen.repairedVisual = repaired != null ? repaired.gameObject : null;
            gen.radius = 2.6f; gen.requireLineOfSight = true; gen.repairSeconds = 4f;
            EditorUtility.SetDirty(gen);

            // ---- research panel action button
            var win = panel.root.transform;
            var btnT = win.Find("ActionButton");
            if (btnT == null) { var go = new GameObject("ActionButton", typeof(RectTransform)); btnT = go.transform; btnT.SetParent(win, false); }
            var rt = (RectTransform)btnT; rt.anchorMin = rt.anchorMax = new Vector2(1, 0); rt.pivot = new Vector2(1, 0); rt.anchoredPosition = new Vector2(-206, 20); rt.sizeDelta = new Vector2(220, 40);
            var img = GetOrAdd<Image>(btnT.gameObject); img.color = new Color32(0x1E, 0x7A, 0x5A, 0xFF); img.raycastTarget = true;
            var b = GetOrAdd<Button>(btnT.gameObject); b.targetGraphic = img; var navi = b.navigation; navi.mode = Navigation.Mode.None; b.navigation = navi;
            var lt = btnT.Find("Label"); if (lt == null) { var lg = new GameObject("Label", typeof(RectTransform)); lt = lg.transform; lt.SetParent(btnT, false); }
            TMP_Text label = lt.GetComponent<TMP_Text>(); if (label == null) label = lt.gameObject.AddComponent<TextMeshProUGUI>();
            label.fontSize = 16; label.fontStyle = FontStyles.Bold; label.alignment = TextAlignmentOptions.Center; label.color = Color.white; label.raycastTarget = false; label.textWrappingMode = TextWrappingModes.NoWrap;
            var lr = (RectTransform)lt; lr.anchorMin = Vector2.zero; lr.anchorMax = Vector2.one; lr.offsetMin = lr.offsetMax = Vector2.zero;
            panel.actionButton = b; panel.actionLabel = label; btnT.gameObject.SetActive(false);
            EditorUtility.SetDirty(panel);

            EditorUtility.SetDirty(mm);
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets();
            log.AppendLine("generator repair + panel action wired; scene saved");
            log.AppendLine(StageB1Setup.RunReachability());
            return log.ToString();
        }
    }
}

#endif
