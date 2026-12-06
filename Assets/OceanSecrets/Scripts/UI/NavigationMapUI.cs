using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OceanSecrets.Gameplay
{
    /// <summary>
    /// Stage B3 navigation UI: north-up minimap (static map texture moved under a fixed player arrow, RectMask2D clipping) and the
    /// full-screen map (M) with clickable markers that set the guidance waypoint. No cameras / render textures at runtime.
    /// Icons are created once; per frame only the minimap offset, arrows and the clamped waypoint icon move.
    /// </summary>
    public class NavigationMapUI : MonoBehaviour
    {
        public NavigationRegistry navigation;
        public ObjectiveGuidance guidance;
        public MissionManager missions;
        public Transform player;
        public Transform viewer;
        public Sprite mapSprite;
        public Sprite circleSprite;
        [Tooltip("Stage id from which repair-part markers are unlocked.")]
        public string repairUnlockStage = "exp2_collect";

        [Header("Minimap")]
        public RectTransform minimapViewport;
        public RectTransform minimapMap;
        public RectTransform minimapArrow;
        public RectTransform minimapWaypoint;
        [Tooltip("World metres shown across the minimap.")]
        public float minimapSpan = 90f;

        [Header("Full map")]
        public GameObject fullRoot;
        public RectTransform fullMap;
        public RectTransform fullArrow;
        public RectTransform fullWaypoint;
        public TMP_Text infoText;
        public Button closeButton;

        public static readonly Color SampleBlue = new Color32(0x4A, 0x9B, 0xFF, 0xFF);
        public static readonly Color RepairOrange = new Color32(0xFF, 0x9A, 0x3C, 0xFF);
        public static readonly Color LockedGrey = new Color32(0x7A, 0x6A, 0x5A, 0x99);
        public static readonly Color StationWhite = Color.white;
        public static readonly Color LandmarkCyan = new Color32(0x8F, 0xE8, 0xFF, 0xFF);
        public static readonly Color OxygenGreen = new Color32(0x6B, 0xE3, 0x9A, 0xFF);
        public static readonly Color WaypointYellow = new Color32(0xFF, 0xE0, 0x4A, 0xFF);

        public class Marker { public NavLocation loc; public RectTransform full; public Button button; public Image fullImg; public RectTransform mini; }
        public readonly List<Marker> Markers = new List<Marker>();
        public bool IsOpen => fullRoot != null && fullRoot.activeSelf;
        float infoTimer;

        void Awake()
        {
            if (closeButton != null) closeButton.onClick.AddListener(Close);
            if (fullRoot != null) fullRoot.SetActive(false);
            Build();
        }

        void OnEnable()
        {
            GameplayEvents.MapToggleRequested += Toggle;
            GameplayEvents.ModalChanged += OnModal;
            GameplayEvents.ItemCollected += OnItem;
            GameplayEvents.MissionStageChanged += OnStage;
            if (guidance != null) guidance.WaypointChanged += RefreshMarkers;
            RefreshMarkers();
        }

        void OnDisable()
        {
            GameplayEvents.MapToggleRequested -= Toggle;
            GameplayEvents.ModalChanged -= OnModal;
            GameplayEvents.ItemCollected -= OnItem;
            GameplayEvents.MissionStageChanged -= OnStage;
            if (guidance != null) guidance.WaypointChanged -= RefreshMarkers;
        }

        void OnDestroy() { if (closeButton != null) closeButton.onClick.RemoveListener(Close); }
        void OnItem(string id, ItemCategory c) => RefreshMarkers();
        void OnStage(int i, string id) => RefreshMarkers();
        void OnModal(string key, bool open) { if (!open && key == GameManager.MapModalKey && fullRoot != null) { fullRoot.SetActive(false); if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null); } }

        // ------------------------------------------------------------------ projection
        public Vector2 ToMap01(Vector3 world) => navigation != null ? navigation.ToMap01(world) : new Vector2(0.5f, 0.5f);
        public static Vector2 Local(Vector2 uv, RectTransform map) => new Vector2((uv.x - 0.5f) * map.rect.width, (uv.y - 0.5f) * map.rect.height);
        public float MinimapPixelsPerMetre => minimapViewport != null ? minimapViewport.rect.width / minimapSpan : 1f;

        // ------------------------------------------------------------------ build
        static bool OnMap(NavCategory c) => c == NavCategory.Station || c == NavCategory.Landmark || c == NavCategory.ResearchSample || c == NavCategory.RepairPart || c == NavCategory.OxygenTank;

        Image Icon(RectTransform parent, string name, Color c, float size, bool circle, float rotate = 0f)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rt = (RectTransform)go.transform; rt.SetParent(parent, false);
            rt.sizeDelta = new Vector2(size, size); rt.localRotation = Quaternion.Euler(0, 0, rotate);
            var img = go.GetComponent<Image>(); img.color = c; img.sprite = circle ? circleSprite : null; img.raycastTarget = false;
            return img;
        }

        void Build()
        {
            if (navigation == null) return;
            if (minimapMap != null)
            {
                float worldW = navigation.bounds.max.x - navigation.bounds.min.x;
                float px = (minimapViewport != null ? minimapViewport.rect.width : 200f) * worldW / minimapSpan;
                minimapMap.sizeDelta = new Vector2(px, px);
            }
            foreach (var loc in navigation.locations)
            {
                if (loc == null || loc.anchor == null || !loc.showOnMap || !OnMap(loc.category)) continue;
                var m = new Marker { loc = loc };
                Color c; float size; bool circle = true; float rot = 0f;
                switch (loc.category)
                {
                    case NavCategory.Station: c = StationWhite; size = 18f; circle = false; break;
                    case NavCategory.Landmark: c = LandmarkCyan; size = 12f; circle = false; rot = 45f; break;
                    case NavCategory.ResearchSample: c = SampleBlue; size = 22f; break;
                    case NavCategory.RepairPart: c = RepairOrange; size = 20f; circle = false; rot = 45f; break;
                    default: c = OxygenGreen; size = 9f; break;
                }
                if (fullMap != null)
                {
                    var img = Icon(fullMap, "M_" + loc.id, c, size, circle, rot);
                    img.raycastTarget = true;
                    m.full = img.rectTransform; m.fullImg = img;
                    m.full.anchoredPosition = Local(ToMap01(loc.anchor.position), fullMap);
                    m.button = img.gameObject.AddComponent<Button>();
                    var nav = m.button.navigation; nav.mode = Navigation.Mode.None; m.button.navigation = nav;
                    var captured = loc; m.button.onClick.AddListener(() => Select(captured));
                    if (loc.category == NavCategory.Station || loc.category == NavCategory.Landmark || loc.category == NavCategory.ResearchSample)
                    {
                        var lgo = new GameObject("Label", typeof(RectTransform));
                        var lrt = (RectTransform)lgo.transform; lrt.SetParent(m.full, false); lrt.localRotation = Quaternion.Euler(0, 0, -rot);
                        lrt.anchoredPosition = new Vector2(0f, -16f); lrt.sizeDelta = new Vector2(150f, 18f);
                        var t = lgo.AddComponent<TextMeshProUGUI>(); t.text = loc.displayName.ToUpperInvariant(); t.fontSize = loc.category == NavCategory.ResearchSample ? 11 : 12; t.alignment = TextAlignmentOptions.Center; t.color = c; t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap;
                    }
                }
                if (minimapMap != null && loc.category != NavCategory.Landmark)
                {
                    var mi = Icon(minimapMap, "m_" + loc.id, c, Mathf.Max(7f, size * 0.7f), circle, rot);
                    m.mini = mi.rectTransform;
                    m.mini.anchoredPosition = Local(ToMap01(loc.anchor.position), minimapMap);
                }
                Markers.Add(m);
            }
            if (minimapWaypoint != null) minimapWaypoint.SetAsLastSibling();
            if (fullWaypoint != null) fullWaypoint.SetAsLastSibling();
            if (fullArrow != null) fullArrow.SetAsLastSibling();
        }

        bool RepairUnlocked
        {
            get
            {
                if (missions == null || missions.definition == null || missions.StageIndex < 0) return false;
                int unlock = missions.definition.stages.FindIndex(s => s.id == repairUnlockStage);
                return unlock >= 0 && missions.StageIndex >= unlock;
            }
        }

        public bool IsLocked(NavLocation l) => l.category == NavCategory.RepairPart && !RepairUnlocked;

        /// <summary>Visibility / lock state of all markers (event-driven, not per frame).</summary>
        public void RefreshMarkers()
        {
            bool unlocked = RepairUnlocked;
            foreach (var m in Markers)
            {
                bool collected = navigation.IsCollected(m.loc) || (!string.IsNullOrEmpty(m.loc.linkedItemId) && m.loc.anchor != null && !m.loc.anchor.gameObject.activeInHierarchy && m.loc.category == NavCategory.ResearchSample);
                bool locked = m.loc.category == NavCategory.RepairPart && !unlocked;
                if (m.full != null)
                {
                    m.full.gameObject.SetActive(!collected);
                    if (m.button != null) m.button.interactable = !locked;
                    if (m.fullImg != null && m.loc.category == NavCategory.RepairPart) m.fullImg.color = locked ? LockedGrey : RepairOrange;
                }
                if (m.mini != null) m.mini.gameObject.SetActive(!collected && !locked);
            }
        }

        public Marker Find(string locId) => Markers.Find(x => x.loc.id == locId);

        // ------------------------------------------------------------------ full map
        public void Toggle() { if (IsOpen) Close(); else Open(); }

        public bool Open()
        {
            if (IsOpen || fullRoot == null) return false;
            var gm = GameManager.Instance;
            if (gm != null && !gm.OpenModal(GameManager.MapModalKey)) return false;
            RefreshMarkers();
            fullRoot.SetActive(true);
            UpdateFull(); UpdateInfo();
            if (closeButton != null && EventSystem.current != null) EventSystem.current.SetSelectedGameObject(closeButton.gameObject);
            return true;
        }

        public void Close()
        {
            var gm = GameManager.Instance;
            if (gm != null && gm.IsModalOpenFor(GameManager.MapModalKey)) gm.CloseModal(GameManager.MapModalKey);   // -> OnModal hides
            else if (fullRoot != null) fullRoot.SetActive(false);
        }

        /// <summary>Marker click: set (or clear when clicked again) the waypoint.</summary>
        public void Select(NavLocation loc)
        {
            if (guidance == null || loc == null || IsLocked(loc)) return;
            if (guidance.ManualTarget == loc) guidance.ClearManualTarget();
            else { guidance.SetManualTarget(loc); OceanSecrets.Audio.AudioManager.Sfx("waypoint"); }
            UpdateInfo();
        }

        void UpdateInfo()
        {
            if (infoText == null || guidance == null) return;
            if (!guidance.HasTarget) { infoText.text = "<color=#8FB3CC>Click a marker to set a waypoint.</color>"; return; }
            infoText.text = (guidance.IsManual ? "WAYPOINT: " : "TARGET: ") + guidance.Target.displayName.ToUpperInvariant() +
                            "\nDISTANCE: " + Mathf.RoundToInt(guidance.RouteDistance) + " m" +
                            (guidance.Waypoint != null ? "\n<color=#8FB3CC>via " + guidance.WaypointName + "</color>" : "") +
                            (guidance.IsManual ? "\n<size=80%><color=#8FB3CC>Click the marker again to clear.</color></size>" : "");
        }

        void UpdateFull()
        {
            if (player == null || fullMap == null) return;
            if (fullArrow != null)
            {
                fullArrow.anchoredPosition = Local(ToMap01(player.position), fullMap);
                fullArrow.localRotation = Quaternion.Euler(0, 0, -NavigationRegistry.HeadingDegrees(viewer != null ? viewer : player));
            }
            if (fullWaypoint != null)
            {
                bool has = guidance != null && guidance.HasTarget;
                fullWaypoint.gameObject.SetActive(has);
                if (has) fullWaypoint.anchoredPosition = Local(ToMap01(navigation.PositionOf(guidance.Target)), fullMap);
            }
        }

        // ------------------------------------------------------------------ per frame (minimap)
        public Vector2 MinimapPlayerOffset { get; private set; }

        void LateUpdate()
        {
            if (player == null || navigation == null) return;
            var uv = ToMap01(player.position);
            if (minimapMap != null)
            {
                var off = -Local(uv, minimapMap);
                if ((off - MinimapPlayerOffset).sqrMagnitude > 0.0025f || minimapMap.anchoredPosition != MinimapPlayerOffset) MinimapPlayerOffset = off;
                if (minimapMap.anchoredPosition != MinimapPlayerOffset) minimapMap.anchoredPosition = MinimapPlayerOffset;   // only dirty the canvas when it moved
            }
            if (minimapArrow != null) { float z = -NavigationRegistry.HeadingDegrees(viewer != null ? viewer : player); if (Mathf.Abs(Mathf.DeltaAngle(minimapArrow.localEulerAngles.z, z)) > 0.5f) minimapArrow.localRotation = Quaternion.Euler(0, 0, z); }
            if (minimapWaypoint != null && minimapViewport != null)
            {
                bool has = guidance != null && guidance.HasTarget;
                if (minimapWaypoint.gameObject.activeSelf != has) minimapWaypoint.gameObject.SetActive(has);
                if (has)
                {
                    var d = Local(ToMap01(navigation.PositionOf(guidance.Target)), minimapMap) - Local(uv, minimapMap);
                    float r = minimapViewport.rect.width * 0.5f - 8f;
                    if (d.magnitude > r) d = d.normalized * r;      // clamp to the minimap edge (off-screen waypoint)
                    if ((minimapWaypoint.anchoredPosition - d).sqrMagnitude > 0.01f) minimapWaypoint.anchoredPosition = d;
                }
            }
            // samples and parts pulse on the maps so they catch the eye
            float pulse = 1f + 0.22f * Mathf.Sin(Time.unscaledTime * 4f);
            foreach (var m in Markers)
            {
                if (m.loc.category != NavCategory.ResearchSample && m.loc.category != NavCategory.RepairPart) continue;
                if (m.full != null && m.full.gameObject.activeSelf) m.full.localScale = Vector3.one * pulse;
                if (m.mini != null && m.mini.gameObject.activeSelf) m.mini.localScale = Vector3.one * pulse;
            }
            if (IsOpen)
            {
                UpdateFull();
                infoTimer -= Time.unscaledDeltaTime;
                if (infoTimer <= 0f) { infoTimer = 0.25f; UpdateInfo(); }
            }
        }
    }
}
