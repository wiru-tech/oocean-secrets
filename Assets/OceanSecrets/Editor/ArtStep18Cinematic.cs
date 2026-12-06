#if UNITY_EDITOR
using System.Linq;
using OceanSecrets.Gameplay;
using TMPro;
using Unity.Cinemachine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.Timeline;
using UnityEngine.UI;

namespace OceanSecrets.EditorTools
{
    /// <summary>
    /// Builds the opening cinematic in the gameplay scene: a Timeline (Cinemachine track, five shots), five Cinemachine cameras,
    /// the caption / terminal / title canvas and the CinematicManager. Safe to run again (it rebuilds everything).
    /// </summary>
    public static class ArtStep18Cinematic
    {
        const string TimelinePath = "Assets/OceanSecrets/Cinematics/OpeningCinematic.playable";

        [MenuItem("OceanSecrets/Art/Step 18 - Opening cinematic")]
        public static void Apply() { Debug.Log(Run()); }

        public static string Run()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return "[ArtStep18] stop Play mode first";
            var scene = SceneManager.GetActiveScene();
            if (scene.path != Phase2Build.GameplayScene) scene = EditorSceneManager.OpenScene(Phase2Build.GameplayScene);
            foreach (var old in scene.GetRootGameObjects().Where(g => g.name == "OceanSecrets_Cinematic").ToArray()) Object.DestroyImmediate(old);

            var root = new GameObject("OceanSecrets_Cinematic");
            var director = root.AddComponent<PlayableDirector>();
            director.playOnAwake = false;
            director.extrapolationMode = DirectorWrapMode.None;
            var manager = root.AddComponent<CinematicManager>();
            var rig = new GameObject("CameraRig"); rig.transform.SetParent(root.transform, false);

            // the brain sits on the gameplay camera and stays off until the cinematic starts
            var camera = Camera.main != null ? Camera.main : Object.FindFirstObjectByType<ThirdPersonCamera>().GetComponent<Camera>();
            var brain = camera.GetComponent<CinemachineBrain>() ?? camera.gameObject.AddComponent<CinemachineBrain>();
            brain.enabled = false;

            // ---- shots: start, duration, blend, from/to position, from/to look-at, from/to field of view
            var defs = new[]
            {
                Def("Shot1_Surface",    0f,  3f,   0f,   new Vector3(-34, 52, -62), new Vector3(-28, 39, -46), new Vector3(-18, 30, -30), new Vector3(-10, 30, -20), 62f, 46f),
                Def("Shot2_Descent",    3f,  5f,   0.5f, new Vector3(-28, 38, -44), new Vector3(-32, 6.5f, -40), new Vector3(-10, 30, -20), new Vector3(-8, 4, -19), 50f, 56f),
                Def("Shot3_Station",    8f,  6f,   0.5f, new Vector3(-32, 6.5f, -40), new Vector3(30, 5.5f, -38), new Vector3(-12, 3.5f, -19), new Vector3(14, 3.5f, -19), 56f, 50f),
                Def("Shot4_Laboratory", 14f, 5f,   0f,   new Vector3(-15.5f, 2.6f, 0.5f), new Vector3(-12.3f, 2.35f, -2.2f), new Vector3(-9.4f, 1.5f, -3.8f), new Vector3(-9.4f, 1.5f, -3.8f), 52f, 46f),
                Def("Shot5_Terminal",   19f, 6.5f, 0.5f, new Vector3(-9.8f, 2.1f, -3.8f), new Vector3(-13.0f, 2.2f, -3.3f), new Vector3(-8.3f, 2.1f, -3.8f), new Vector3(-8.3f, 2.1f, -3.8f), 42f, 48f),
            };
            var timeline = ScriptableObject.CreateInstance<TimelineAsset>();
            AssetDatabase.CreateAsset(timeline, TimelinePath);          // replaces the previous asset
            timeline.name = "OpeningCinematic";
            timeline.durationMode = TimelineAsset.DurationMode.FixedLength;
            timeline.fixedDuration = 29.0;
            var track = timeline.CreateTrack<CinemachineTrack>(null, "Cinemachine Shots");

            manager.shots = new CinematicManager.Shot[defs.Length];
            for (int i = 0; i < defs.Length; i++)
            {
                var d = defs[i];
                var go = new GameObject("CM_" + d.name); go.transform.SetParent(rig.transform, false);
                var vcam = go.AddComponent<CinemachineCamera>();
                var lens = vcam.Lens; lens.FieldOfView = d.fromFov; lens.NearClipPlane = 0.1f; lens.FarClipPlane = 600f; vcam.Lens = lens;
                go.transform.position = d.fromPosition;
                d.camera = vcam;
                manager.shots[i] = d;

                var clip = track.CreateClip<CinemachineShot>();
                clip.displayName = d.name;
                clip.start = d.start - d.blendIn;                           // an overlap with the previous clip is the blend
                clip.duration = d.duration + d.blendIn;
                var shot = (CinemachineShot)clip.asset;
                string id = "vcam_" + i;
                shot.VirtualCamera = new ExposedReference<CinemachineVirtualCameraBase> { exposedName = id };
                director.SetReferenceValue(id, vcam);
            }
            director.playableAsset = timeline;
            director.SetGenericBinding(track, brain);
            EditorUtility.SetDirty(timeline);
            AssetDatabase.SaveAssets();

            manager.director = director; manager.brain = brain; manager.rig = rig;
            manager.totalDuration = 29f;
            manager.titleStart = 25.8f; manager.titleEnd = 28.1f;
            manager.captions = new[]
            {
                new CinematicManager.Caption { start = 0.4f, end = 2.9f, text = "Pacific Ocean — 30 meters below" },
                new CinematicManager.Caption { start = 3.5f, end = 7.7f, text = "Research Station NEPTUNE — Active" },
                new CinematicManager.Caption { start = 8.6f, end = 13.4f, text = "Day 1 — Sample Collection Mission" },
            };
            BuildCanvas(root.transform, manager);

            EditorUtility.SetDirty(manager);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            return "[ArtStep18] cinematic built: shots=" + defs.Length + " clips=" + track.GetClips().Count() + " duration=" + timeline.duration;
        }

        static CinematicManager.Shot Def(string name, float start, float duration, float blend, Vector3 p0, Vector3 p1, Vector3 l0, Vector3 l1, float f0, float f1)
        {
            return new CinematicManager.Shot { name = name, start = start, duration = duration, blendIn = blend, fromPosition = p0, toPosition = p1, fromLookAt = l0, toLookAt = l1, fromFov = f0, toFov = f1 };
        }

        // ------------------------------------------------------------------ screen (TextMeshPro)
        static void BuildCanvas(Transform parent, CinematicManager m)
        {
            var go = new GameObject("CinematicCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 500;
            var scaler = go.GetComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = 0.5f;
            m.canvas = canvas;

            m.waterTint = Full("WaterTint", go.transform, new Color(0.01f, 0.07f, 0.22f, 0f));

            var cap = Group("Caption", go.transform, new Vector2(0.5f, 0.13f), new Vector2(1500, 120));
            m.captionGroup = cap; m.captionText = Text("Text", cap.transform, 54, FontStyles.Normal, Color.white, TextAlignmentOptions.Center, Vector2.zero, new Vector2(1500, 120));

            var term = Group("Terminal", go.transform, new Vector2(0.5f, 0.5f), new Vector2(1180, 330));
            var panel = term.gameObject.AddComponent<Image>(); panel.color = new Color(0.01f, 0.05f, 0.09f, 0.82f); panel.raycastTarget = false;
            var edge = new GameObject("Edge", typeof(RectTransform), typeof(Image)); edge.transform.SetParent(term.transform, false);
            var edgeRect = (RectTransform)edge.transform; edgeRect.anchorMin = Vector2.zero; edgeRect.anchorMax = new Vector2(0f, 1f); edgeRect.pivot = new Vector2(0f, 0.5f); edgeRect.sizeDelta = new Vector2(6f, 0f);
            edge.GetComponent<Image>().color = new Color32(0x3F, 0xE0, 0xFF, 0xFF); edge.GetComponent<Image>().raycastTarget = false;
            m.terminalGroup = term;
            m.terminalText = Text("Text", term.transform, 46, FontStyles.Normal, new Color32(0x3F, 0xE0, 0xFF, 0xFF), TextAlignmentOptions.MidlineLeft, Vector2.zero, new Vector2(1100, 300));
            m.terminalText.lineSpacing = 18f;

            m.fade = Full("Fade", go.transform, new Color(0, 0, 0, 0));

            var title = Group("Title", go.transform, new Vector2(0.5f, 0.5f), new Vector2(1600, 260));
            m.titleGroup = title;
            var titleText = Text("Text", title.transform, 150, FontStyles.Bold, Color.white, TextAlignmentOptions.Center, Vector2.zero, new Vector2(1600, 260));
            titleText.text = "Ocean Secrets"; titleText.characterSpacing = 12f;

            var hint = Text("SkipHint", go.transform, 26, FontStyles.Normal, new Color(1f, 1f, 1f, 0.7f), TextAlignmentOptions.BottomRight, Vector2.zero, new Vector2(520, 50));
            var hr = hint.rectTransform; hr.anchorMin = hr.anchorMax = new Vector2(1f, 0f); hr.pivot = new Vector2(1f, 0f); hr.anchoredPosition = new Vector2(-40f, 30f);
            hint.text = "Space / Enter — skip";
            m.skipHint = hint.gameObject;
        }

        static Image Full(string name, Transform parent, Color colour)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image)); go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = r.offsetMax = Vector2.zero;
            var img = go.GetComponent<Image>(); img.color = colour; img.raycastTarget = false;
            return img;
        }

        static CanvasGroup Group(string name, Transform parent, Vector2 anchor, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(CanvasGroup)); go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.anchorMin = r.anchorMax = anchor; r.pivot = new Vector2(0.5f, 0.5f); r.sizeDelta = size; r.anchoredPosition = Vector2.zero;
            var g = go.GetComponent<CanvasGroup>(); g.alpha = 0f; g.blocksRaycasts = false; g.interactable = false;
            return g;
        }

        static TMP_Text Text(string name, Transform parent, float size, FontStyles style, Color colour, TextAlignmentOptions align, Vector2 position, Vector2 box)
        {
            var go = new GameObject(name, typeof(RectTransform)); go.transform.SetParent(parent, false);
            var r = (RectTransform)go.transform; r.sizeDelta = box; r.anchoredPosition = position;
            var t = go.AddComponent<TextMeshProUGUI>();
            t.fontSize = size; t.fontStyle = style; t.color = colour; t.alignment = align; t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap; t.text = "";
            return t;
        }
    }
}
#endif
