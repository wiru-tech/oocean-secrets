using System.Collections.Generic;
using OceanSecrets.Environment;
using OceanSecrets.MarineLife;
using TMPro;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace OceanSecrets.Gameplay
{
    /// <summary>
    /// Opening cinematic. A Timeline (CinemachineTrack, five Cinemachine cameras, 0.5 s blends, one hard cut into the laboratory)
    /// decides which camera is live. This script moves each camera along its path, shows the captions, types the terminal text,
    /// flickers the station lights on, turns the scientist, and hands over to gameplay.
    /// It runs once per game start: never after a restored save, never twice in one session. Space / Enter skips it.
    /// While it runs the fish, marine snow, sand puffs and the diver's bubble trail are switched off.
    /// </summary>
    public class CinematicManager : MonoBehaviour
    {
        [System.Serializable]
        public class Shot
        {
            public string name;
            public CinemachineCamera camera;
            [Tooltip("Timeline time (s) at which this shot becomes the main picture.")]
            public float start;
            public float duration;
            [Tooltip("Seconds the shot starts early, to blend in from the previous one (0 = hard cut).")]
            public float blendIn = 0.5f;
            public Vector3 fromPosition, toPosition, fromLookAt, toLookAt;
            public float fromFov = 50f, toFov = 50f;
        }

        [System.Serializable]
        public struct Caption { public float start, end; [TextArea] public string text; }

        [Header("Timeline")]
        public PlayableDirector director;
        public CinemachineBrain brain;
        public GameObject rig;
        public float totalDuration = 29f;
        public Shot[] shots = new Shot[0];

        [Header("Text")]
        public Caption[] captions = new Caption[0];
        public CanvasGroup captionGroup;
        public TMP_Text captionText;
        public CanvasGroup terminalGroup;
        public TMP_Text terminalText;
        public float terminalStart = 19.7f, terminalCharsPerSecond = 24f;
        public string[] terminalLines = { "MARINE RESEARCH SYSTEM — ONLINE", "Required Specimens: 5", "Begin collection immediately" };
        public CanvasGroup titleGroup;
        public float titleStart = 26.3f, titleEnd = 28.2f;

        [Header("Screen")]
        public Canvas canvas;
        public Image fade;
        public Image waterTint;
        public GameObject skipHint;

        [Header("Scientist and lights")]
        public Vector3 scientistPosition = new Vector3(-9.4f, 0.55f, -3.8f);
        public float scientistYaw = 90f;
        public float turnStart = 14.9f, turnDuration = 1.4f;
        public float terminalShotHideFrom = 19.0f;
        public float lightsStart = 8.7f, lightsGap = 0.55f;

        public static bool Played { get; private set; }
        public static bool Suppress;
        public bool IsPlaying { get; private set; }
        public float Time01 => totalDuration > 0f ? Mathf.Clamp01((float)(director != null ? director.time : 0.0) / totalDuration) : 1f;

        GameManager gm;
        ThirdPersonCamera follow;
        Camera mainCamera;
        PlayerController player;
        Animator labAnimator;
        readonly List<GameObject> hidden = new List<GameObject>();
        readonly List<Canvas> hiddenCanvases = new List<Canvas>();
        readonly List<Light> lights = new List<Light>();
        ParticleSystem bubbles;
        Material bubbleMaterial;
        bool turnTriggered, ending, skipped;
        float lastTime;
        float endTimer;
        int typedChars;
        Quaternion startRotation;
        string typedAll;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Played = false; Suppress = false; }

        /// <summary>True for a fresh game: not played yet this session, nothing collected, mission not started or restored.</summary>
        public bool ShouldPlay()
        {
            if (Played || Suppress || director == null || shots.Length == 0) return false;
            var missions = FindAnyObjectByType<MissionManager>();
            var inventory = FindAnyObjectByType<InventoryManager>();
            if (missions != null && (missions.StageIndex > 0 || missions.MissionComplete)) return false;
            if (inventory != null && (inventory.CountOf(ItemCategory.ResearchSample) > 0 || inventory.CountOf(ItemCategory.RepairPart) > 0)) return false;
            return true;
        }

        void Awake()
        {
            if (rig != null) rig.SetActive(false);
            if (canvas != null) canvas.gameObject.SetActive(false);
            if (brain != null) brain.enabled = false;
        }

        // ------------------------------------------------------------------ start
        public void Begin(GameManager manager)
        {
            gm = manager;
            Played = true;
            IsPlaying = true;
            mainCamera = Camera.main;
            follow = FindAnyObjectByType<ThirdPersonCamera>();
            player = gm.player != null ? gm.player : FindAnyObjectByType<PlayerController>();

            // fish and particles off, to save frame time
            Hide(FindAnyObjectByType<FishManager>());
            Hide(FindAnyObjectByType<MarineSnow>());
            Hide(FindAnyObjectByType<BubbleTrail>());
            Hide(FindAnyObjectByType<SandPuff>());
            var bubble = FindAnyObjectByType<BubbleTrail>(FindObjectsInactive.Include);
            bubbleMaterial = bubble != null ? bubble.material : null;

            // the game's own HUD stays hidden until gameplay starts
            foreach (var c in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                if (c.isRootCanvas && c != canvas && c.enabled) { c.enabled = false; hiddenCanvases.Add(c); }

            if (follow != null) follow.enabled = false;
            if (player != null)
            {
                var cc = player.GetComponent<CharacterController>();
                bool was = cc != null && cc.enabled;
                if (cc != null) cc.enabled = false;
                player.transform.SetPositionAndRotation(scientistPosition, Quaternion.Euler(0f, scientistYaw, 0f));
                if (cc != null) cc.enabled = was;
                labAnimator = player.labVisual != null ? player.labVisual.GetComponent<Animator>() : null;
                startRotation = player.transform.rotation;
            }

            if (rig != null) rig.SetActive(true);
            if (brain != null) brain.enabled = true;
            if (canvas != null) canvas.gameObject.SetActive(true);
            if (skipHint != null) skipHint.SetActive(true);
            SetAlpha(captionGroup, 0f); SetAlpha(terminalGroup, 0f); SetAlpha(titleGroup, 0f);
            if (terminalText != null) terminalText.text = "";
            if (fade != null) fade.color = new Color(0f, 0f, 0f, 0f);
            if (waterTint != null) waterTint.color = new Color(0.02f, 0.12f, 0.3f, 0f);
            typedAll = string.Join("\n", terminalLines);
            typedChars = 0;
            MakeBubbles();
            MakeLights();

            ApplyShots(0f);
            director.time = 0.0;
            director.extrapolationMode = DirectorWrapMode.None;
            director.Play();
        }

        void Hide(Component component)
        {
            if (component == null) return;
            hidden.Add(component.gameObject);
            component.gameObject.SetActive(false);
        }

        // ------------------------------------------------------------------ every frame
        void Update()
        {
            if (!IsPlaying) return;
            if (ending) { UpdateEnding(); return; }

            var keyboard = Keyboard.current;
            if (keyboard != null && (keyboard.spaceKey.wasPressedThisFrame || keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
            {
                skipped = true;
                BeginEnding();
                return;
            }

            // when the Timeline reaches its end it stops and rewinds: keep our own clock from then on
            float t = director.state == PlayState.Playing ? (float)director.time : lastTime + Time.deltaTime;
            lastTime = t;
            ApplyShots(t);
            UpdateCaptions(t);
            UpdateTerminal(t);
            UpdateTint(t);
            UpdateScientist(t);
            UpdateLights(t);
            UpdateBubbles(t);
            UpdateTitleAndFade(t);
            if (t >= totalDuration) BeginEnding();
        }

        void ApplyShots(float t)
        {
            foreach (var s in shots)
            {
                if (s.camera == null) continue;
                float begin = s.start - s.blendIn;
                float length = s.duration + s.blendIn;
                float u = Mathf.Clamp01((t - begin) / Mathf.Max(0.01f, length));
                float e = Mathf.SmoothStep(0f, 1f, u);
                Vector3 position = Vector3.Lerp(s.fromPosition, s.toPosition, e);
                Vector3 look = Vector3.Lerp(s.fromLookAt, s.toLookAt, e);
                var tr = s.camera.transform;
                tr.position = position;
                var direction = look - position;
                if (direction.sqrMagnitude > 0.0001f) tr.rotation = Quaternion.LookRotation(direction, Vector3.up);
                var lens = s.camera.Lens;
                lens.FieldOfView = Mathf.Lerp(s.fromFov, s.toFov, e);
                s.camera.Lens = lens;
            }
        }

        void UpdateCaptions(float t)
        {
            if (captionGroup == null) return;
            float alpha = 0f;
            string text = "";
            foreach (var c in captions)
            {
                if (t < c.start || t > c.end) continue;
                alpha = Mathf.Min(Mathf.Clamp01((t - c.start) / 0.5f), Mathf.Clamp01((c.end - t) / 0.5f));
                text = c.text;
            }
            if (captionText != null && captionText.text != text && alpha > 0f) captionText.text = text;
            captionGroup.alpha = alpha;
        }

        void UpdateTerminal(float t)
        {
            if (terminalGroup == null || terminalText == null) return;
            float lastShot = shots.Length > 0 ? shots[shots.Length - 1].start + shots[shots.Length - 1].duration : totalDuration;
            terminalGroup.alpha = Mathf.Min(Mathf.Clamp01((t - terminalStart + 0.3f) / 0.4f), Mathf.Clamp01((lastShot - 0.2f - t) / 0.6f));
            int wanted = Mathf.Clamp(Mathf.FloorToInt((t - terminalStart) * terminalCharsPerSecond), 0, typedAll.Length);
            if (wanted != typedChars)
            {
                typedChars = wanted;
                bool cursor = Mathf.FloorToInt(t * 2f) % 2 == 0;
                terminalText.text = typedAll.Substring(0, typedChars) + (cursor ? "_" : " ");
            }
        }

        void UpdateTint(float t)
        {
            if (waterTint == null) return;
            // bright blue at the surface, deep dark blue at depth, clear again once inside
            float alpha;
            if (t < 3f) alpha = 0f;
            else if (t < 8f) alpha = Mathf.Lerp(0f, 0.55f, (t - 3f) / 5f);
            else if (t < 13.5f) alpha = Mathf.Lerp(0.55f, 0.3f, (t - 8f) / 5.5f);
            else alpha = 0f;
            waterTint.color = new Color(0.01f, 0.07f, 0.22f, alpha);
        }

        void UpdateScientist(float t)
        {
            if (player == null || restored) return;      // after the hand-over the player's own visual must stay as gameplay set it
            if (!turnTriggered && t >= turnStart)
            {
                turnTriggered = true;
                if (labAnimator != null) labAnimator.SetTrigger("TurnLeft");
            }
            if (t >= turnStart)
            {
                float u = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - turnStart) / turnDuration));
                player.transform.rotation = startRotation * Quaternion.Euler(0f, 180f * u, 0f);
            }
            // the close-up of the screen is shot from where the scientist stands
            if (player.labVisual != null)
            {
                bool show = t < terminalShotHideFrom;
                if (player.labVisual.activeSelf != show) player.labVisual.SetActive(show);
            }
        }

        // ------------------------------------------------------------------ station lights
        void MakeLights()
        {
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!t.name.StartsWith("Floodlight_Fixture_")) continue;
                var go = new GameObject("Cinematic_" + t.name);
                go.transform.position = t.position + Vector3.down * 0.4f;
                var light = go.AddComponent<Light>();
                light.type = LightType.Point;
                light.range = 16f;
                light.intensity = 0f;
                light.color = new Color(1f, 0.95f, 0.8f);
                light.shadows = LightShadows.None;
                lights.Add(light);
            }
            lights.Sort((a, b) => a.name.CompareTo(b.name));
        }

        void UpdateLights(float t)
        {
            for (int i = 0; i < lights.Count; i++)
            {
                float local = t - (lightsStart + i * lightsGap);
                float level = 0f;
                if (local > 0f)
                {
                    // a couple of flickers, then steady
                    float flicker = local < 0.5f ? (Mathf.Sin(local * 60f + i) > 0f ? 1f : 0.15f) : 1f;
                    level = flicker;
                }
                lights[i].intensity = level * 40f;
            }
        }

        // ------------------------------------------------------------------ bubbles
        void MakeBubbles()
        {
            var go = new GameObject("Cinematic_Bubbles");
            bubbles = go.AddComponent<ParticleSystem>();
            bubbles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = bubbles.main;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.loop = true; main.playOnAwake = false; main.maxParticles = 70;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.12f);
            main.startSpeed = 0f;
            main.startColor = new Color(1f, 1f, 1f, 0.85f);
            var emission = bubbles.emission; emission.enabled = false;
            var shape = bubbles.shape; shape.enabled = true; shape.shapeType = ParticleSystemShapeType.Box; shape.scale = new Vector3(5f, 1f, 5f);
            var velocity = bubbles.velocityOverLifetime; velocity.enabled = true; velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f); velocity.z = new ParticleSystem.MinMaxCurve(-0.1f, 0.1f);
            velocity.y = new ParticleSystem.MinMaxCurve(0.7f, 1.3f);
            var noise = bubbles.noise; noise.enabled = true; noise.strength = 0.2f; noise.frequency = 1.2f; noise.quality = ParticleSystemNoiseQuality.Low;
            var drawer = go.GetComponent<ParticleSystemRenderer>();
            drawer.sharedMaterial = bubbleMaterial;
            drawer.shadowCastingMode = ShadowCastingMode.Off; drawer.receiveShadows = false;
            drawer.maxParticleSize = 0.12f;
            bubbles.Play();
        }

        void UpdateBubbles(float t)
        {
            if (bubbles == null || mainCamera == null) return;
            // only in the water: from the dive until the cut into the laboratory
            bool inWater = t >= 3.4f && t < 14f && bubbleMaterial != null;
            var emission = bubbles.emission;
            emission.enabled = inWater;
            emission.rateOverTime = inWater ? 55f : 0f;
            var shapeTransform = bubbles.transform;
            shapeTransform.position = mainCamera.transform.position + mainCamera.transform.forward * 3.5f + Vector3.down * 2.2f;
        }

        // ------------------------------------------------------------------ title and fades
        void UpdateTitleAndFade(float t)
        {
            float lastShot = shots.Length > 0 ? shots[shots.Length - 1].start + shots[shots.Length - 1].duration : totalDuration;
            float black = 0f;
            if (t > lastShot - 1.2f) black = Mathf.Clamp01((t - (lastShot - 1.2f)) / 1f);       // fade to black at the end of the last shot
            if (t > titleEnd + 0.1f) black = 1f - Mathf.Clamp01((t - (titleEnd + 0.1f)) / Mathf.Max(0.2f, totalDuration - titleEnd - 0.1f));
            if (fade != null) fade.color = new Color(0f, 0f, 0f, black);
            if (titleGroup != null)
                titleGroup.alpha = t < titleStart ? 0f : Mathf.Min(Mathf.Clamp01((t - titleStart) / 0.6f), Mathf.Clamp01((titleEnd - t) / 0.6f));
            if (t > titleEnd - 0.2f) RestoreForGameplay();            // while the screen is black: put everything back
        }

        bool restored;
        void RestoreForGameplay()
        {
            if (restored) return;
            restored = true;
            if (rig != null) rig.SetActive(false);
            if (brain != null) brain.enabled = false;
            if (skipHint != null) skipHint.SetActive(false);
            SetAlpha(captionGroup, 0f); SetAlpha(terminalGroup, 0f);
            if (waterTint != null) waterTint.color = Color.clear;
            if (labAnimator != null) labAnimator.ResetTrigger("TurnLeft");
            if (player != null && player.labVisual != null) player.labVisual.SetActive(player.Mode == PlayerMode.Lab);
            foreach (var l in lights) if (l != null) Destroy(l.gameObject);
            lights.Clear();
            if (bubbles != null) { Destroy(bubbles.gameObject); bubbles = null; }
            foreach (var go in hidden) if (go != null) go.SetActive(true);
            hidden.Clear();
            foreach (var c in hiddenCanvases) if (c != null) c.enabled = true;
            hiddenCanvases.Clear();
            gm.SpawnPlayer();                                         // back to the laboratory spawn point
            if (follow != null) follow.enabled = true;
        }

        // ------------------------------------------------------------------ the end (or a skip)
        void BeginEnding()
        {
            if (ending) return;
            ending = true;
            endTimer = 0f;
            if (director != null) director.Stop();
        }

        void UpdateEnding()
        {
            endTimer += Time.unscaledDeltaTime;
            if (skipped)
            {
                // short fade to black, restore, fade back in
                float a = endTimer < 0.4f ? endTimer / 0.4f : Mathf.Clamp01(1f - (endTimer - 0.5f) / 0.5f);
                if (fade != null) fade.color = new Color(0f, 0f, 0f, a);
                if (endTimer >= 0.4f) { SetAlpha(titleGroup, 0f); RestoreForGameplay(); }
                if (endTimer < 1f) return;
            }
            else
            {
                if (!restored) RestoreForGameplay();
                if (fade != null) fade.color = new Color(0f, 0f, 0f, Mathf.Clamp01(1f - endTimer / 1f));
                if (endTimer < 1f) return;
            }
            Finish();
        }

        void Finish()
        {
            IsPlaying = false;
            if (player != null)                                       // safety net: the player is always visible when control returns
            {
                bool lab = player.Mode == PlayerMode.Lab;
                if (player.labVisual != null) player.labVisual.SetActive(lab);
                if (player.diverVisual != null) player.diverVisual.SetActive(!lab);
            }
            if (fade != null) fade.color = Color.clear;
            if (canvas != null) canvas.gameObject.SetActive(false);
            gm.TryChangeState(GameState.Playing);                     // the player is now in control
            enabled = false;
        }

        static void SetAlpha(CanvasGroup group, float alpha) { if (group != null) group.alpha = alpha; }
    }
}
