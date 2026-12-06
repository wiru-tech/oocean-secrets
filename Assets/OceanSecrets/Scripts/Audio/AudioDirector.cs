using OceanSecrets.Environment;
using OceanSecrets.Gameplay;
using OceanSecrets.MarineLife;
using UnityEngine;

namespace OceanSecrets.Audio
{
    /// <summary>
    /// Listens to the game and tells AudioManager what to play. Created by AudioManager when the gameplay scene loads.
    /// Events: items, objectives, power, flashlight, suit, airlock, panels.  Polled (4 times a second): music by mission stage,
    /// ambience by place, oxygen beeps, sharks, jellyfish, whales.  Every frame: footsteps and swimming.
    /// </summary>
    public class AudioDirector : MonoBehaviour
    {
        AudioManager audio_;
        GameManager game;
        MissionManager missions;
        PlayerController player;
        OxygenManager oxygen;
        AirlockController airlock;
        FlashlightController flashlight;
        ResearchAnalysis analysis;
        FishManager fish;
        UnderwaterAtmosphereController atmosphere;

        string lastStage = "";
        PowerState lastPower = PowerState.Normal;
        GameState lastState = GameState.Boot;
        float pollTimer, stepTimer, whaleTimer = 70f, o2Timer, lastO2, lastRefill = -10f, lastPanel = -10f;
        bool depletedPlayed;
        Bounds cave = new Bounds(new Vector3(-87.5f, 18.5f, 26.5f), new Vector3(56f, 21f, 45f));
        Bounds wreck = new Bounds(new Vector3(88f, 0f, -8f), new Vector3(26f, 60f, 36f));
        Bounds industrial = new Bounds(new Vector3(0f, 0f, -88f), new Vector3(50f, 60f, 36f));

        void Awake() { audio_ = AudioManager.Instance; }

        void Start()
        {
            game = GameManager.Instance;
            missions = FindFirstObjectByType<MissionManager>();
            player = FindFirstObjectByType<PlayerController>();
            oxygen = FindFirstObjectByType<OxygenManager>();
            airlock = FindFirstObjectByType<AirlockController>();
            flashlight = FindFirstObjectByType<FlashlightController>();
            analysis = FindFirstObjectByType<ResearchAnalysis>();
            fish = FindFirstObjectByType<FishManager>();
            atmosphere = FindFirstObjectByType<UnderwaterAtmosphereController>();
            if (oxygen != null) { lastO2 = oxygen.Normalized; oxygen.Changed += OnOxygen; }
            if (airlock != null) airlock.StateChanged += OnAirlock;
            if (flashlight != null) flashlight.Changed += OnFlashlight;
            whaleTimer = Random.Range(60f, 90f);
            audio_.PlayMusic("music_menu");       // calm bed for the lab briefing; stage polling changes it
        }

        void OnEnable()
        {
            GameplayEvents.ItemCollected += OnItem;
            GameplayEvents.ObjectiveCompleted += OnObjective;
            GameplayEvents.PlayerModeChanged += OnMode;
            GameplayEvents.ModalChanged += OnModal;
        }

        void OnDisable()
        {
            GameplayEvents.ItemCollected -= OnItem;
            GameplayEvents.ObjectiveCompleted -= OnObjective;
            GameplayEvents.PlayerModeChanged -= OnMode;
            GameplayEvents.ModalChanged -= OnModal;
            if (oxygen != null) oxygen.Changed -= OnOxygen;
            if (airlock != null) airlock.StateChanged -= OnAirlock;
            if (flashlight != null) flashlight.Changed -= OnFlashlight;
            if (audio_ != null)
                foreach (var id in new[] { "swim_loop", "swim_fast_loop", "machine_hum", "shark_hum", "bubbles_loop", "alarm_loop" }) audio_.StopLoop(id);
        }

        // ------------------------------------------------------------------ events -> sounds
        void OnItem(string id, ItemCategory category) =>
            audio_.PlaySFX(category == ItemCategory.ResearchSample ? "sample_collect" : "item_pickup");

        void OnObjective(string id)
        {
            switch (id)
            {
                case "ret.deposit": audio_.PlaySFX("analyzer_deposit"); break;
                case "repair.generator": audio_.PlaySFX("generator_repair"); break;
                case "final.analysis": audio_.PlaySFX("research_complete"); break;
            }
        }

        void OnMode(PlayerMode mode, MovementMode movement) { if (lastState == GameState.Playing) audio_.PlaySFX("suit_change"); }
        void OnFlashlight(bool on) => audio_.PlaySFX("flashlight");

        void OnModal(string key, bool open)
        {
            if (Time.unscaledTime - lastPanel < 0.15f) return;
            lastPanel = Time.unscaledTime;
            audio_.PlaySFX(open ? "ui_open" : "ui_close");
        }

        void OnAirlock(AirlockState from, AirlockState to)
        {
            switch (to)
            {
                case AirlockState.InnerDoorOpen:
                case AirlockState.OuterDoorOpen:
                case AirlockState.Sealed:
                    audio_.PlaySFX("door_clunk"); break;
                case AirlockState.Flooding: audio_.PlaySFX("airlock_flood"); break;
                case AirlockState.Draining: audio_.PlaySFX("airlock_drain"); break;
            }
        }

        void OnOxygen(float normalized)
        {
            if (normalized > lastO2 + 0.02f && Time.unscaledTime - lastRefill > 1.5f)
            {
                lastRefill = Time.unscaledTime;
                audio_.PlaySFX("o2_refill");
                depletedPlayed = false;
            }
            lastO2 = normalized;
        }

        // ------------------------------------------------------------------ polling
        void Update()
        {
            if (audio_ == null) return;
            var state = game != null ? game.State : GameState.Playing;
            if (state != lastState)
            {
                if (state == GameState.Paused) { audio_.PlaySFX("ui_open"); AddPauseButton(); }
                else if (lastState == GameState.Paused) audio_.PlaySFX("ui_close");
                if (state == GameState.Ending) audio_.PlayMusic("music_triumph");
                lastState = state;
            }
            Movement(state);

            pollTimer -= Time.unscaledDeltaTime;
            if (pollTimer > 0f) return;
            pollTimer = 0.25f;
            Music();
            Ambience(state);
            Oxygen(state);
            Creatures();
            if (analysis != null)
            {
                if (analysis.State == AnalysisState.Running) audio_.PlayLoop("machine_hum", 0.7f); else audio_.StopLoop("machine_hum");
            }
        }

        bool pauseButtonAdded;
        /// <summary>Adds an AUDIO SETTINGS button to the existing pause panel (once).</summary>
        void AddPauseButton()
        {
            if (pauseButtonAdded) return;
            var hud = FindFirstObjectByType<GameplayHUD>();
            if (hud == null || hud.pausePanel == null) return;
            pauseButtonAdded = true;
            var button = UIKit.Button(hud.pausePanel.transform, Vector2.zero, "AUDIO SETTINGS", null, null);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.28f);
            rect.anchoredPosition = Vector2.zero;
            button.onClick.AddListener(() => AudioSettingsPanel.Show(null));
        }

        void Music()
        {
            string stage = missions != null ? missions.CurrentStageId : "";
            var power = game != null ? game.Power : PowerState.Normal;
            if (lastState == GameState.Ending) return;

            if (stage != lastStage || power != lastPower)
            {
                if (power != lastPower && lastPower == PowerState.Normal && power != PowerState.Restored) audio_.PlaySFX("power_failure");
                lastStage = stage; lastPower = power;
                string track;
                if (power == PowerState.Flickering || power == PowerState.Blackout || power == PowerState.Emergency) track = "music_tense";
                else switch (stage)
                {
                    case "power_failure": track = "music_tense"; break;
                    case "repair_prep": case "exp2_collect": case "repair": track = "music_repair"; break;
                    case "ending": track = "music_triumph"; break;
                    case "lab_briefing": case "": track = "music_menu"; break;
                    default: track = "music_explore"; break;
                }
                audio_.PlayMusic(track);
            }
        }

        string PlaceAmbient(out bool station)
        {
            station = false;
            if (player == null) return "amb_ocean";
            Vector3 p = player.transform.position;
            float water = atmosphere != null ? atmosphere.waterLevel : 30f;
            var env = EnvironmentZone.Evaluate(p, water);
            if (env == EnvironmentState.DryInterior) { station = true; return "amb_station"; }
            if (env == EnvironmentState.Airlock)
            {
                bool outside = airlock != null && airlock.State == AirlockState.OuterDoorOpen;
                station = !outside;
                return outside ? "amb_ocean" : "amb_station";
            }
            if (cave.Contains(p)) return "amb_cave";
            if (wreck.Contains(p)) return "amb_wreck";
            if (industrial.Contains(p)) return "amb_industrial";
            return "amb_ocean";
        }

        void Ambience(GameState state)
        {
            string ambient = PlaceAmbient(out bool station);
            var power = game != null ? game.Power : PowerState.Normal;
            bool failing = station && (power == PowerState.Blackout || power == PowerState.Emergency);
            if (failing)
            {
                audio_.SetAmbient(null);                                  // the hum dies: silence...
                if (power == PowerState.Emergency) audio_.PlayLoop("alarm_loop", 0.45f);   // ...then the alarm
            }
            else
            {
                audio_.StopLoop("alarm_loop");
                audio_.SetAmbient(state == GameState.Menu ? null : ambient);
            }

            // a whale call every 60-90 s while in open ocean
            if (ambient == "amb_ocean" && !station && state == GameState.Playing)
            {
                whaleTimer -= 0.25f;
                if (whaleTimer <= 0f) { audio_.PlaySFX("whale_call", 0.8f); whaleTimer = Random.Range(60f, 90f); }
            }
        }

        void Oxygen(GameState state)
        {
            if (oxygen == null || state != GameState.Playing) return;
            if (oxygen.Depleted)
            {
                if (!depletedPlayed) { depletedPlayed = true; audio_.PlaySFX("o2_depleted"); }
                return;
            }
            if (!oxygen.IsDraining) { o2Timer = 0f; return; }
            float n = oxygen.Normalized;
            o2Timer -= 0.25f;
            if (n <= oxygen.criticalThreshold) { if (o2Timer <= 0f) { audio_.PlaySFX("o2_warn_15"); o2Timer = 3f; } }
            else if (n <= oxygen.lowThreshold) { if (o2Timer <= 0f) { audio_.PlaySFX("o2_warn_30"); o2Timer = 10f; } }
            else o2Timer = 0f;
        }

        void Creatures()
        {
            if (fish == null || player == null) return;
            float shark = float.MaxValue, jelly = float.MaxValue;
            Vector3 p = player.transform.position;
            foreach (var c in fish.Creatures)
            {
                if (c is Shark s) shark = Mathf.Min(shark, s.PlayerDistance);
                else if (c is Jellyfish && c.root != null) jelly = Mathf.Min(jelly, Vector3.Distance(c.Position, p));
            }
            if (shark < 10f) { audio_.PlayLoop("shark_hum"); audio_.SetLoopLevel("shark_hum", Mathf.Clamp01(1.2f - shark / 10f)); }
            else audio_.StopLoop("shark_hum");
            if (jelly < 7f) { audio_.PlayLoop("bubbles_loop"); audio_.SetLoopLevel("bubbles_loop", Mathf.Clamp01(1.1f - jelly / 7f)); }
            else audio_.StopLoop("bubbles_loop");
        }

        // ------------------------------------------------------------------ footsteps and swimming (every frame)
        void Movement(GameState state)
        {
            if (player == null) return;
            bool playing = state == GameState.Playing;
            Vector3 v = player.Velocity;
            if (player.Movement == MovementMode.Swimming)
            {
                float speed = v.magnitude;
                bool fast = speed > (player.swimSpeed + player.fastSwimSpeed) * 0.5f;
                if (playing && speed > 0.3f)
                {
                    audio_.PlayLoop(fast ? "swim_fast_loop" : "swim_loop", Mathf.Clamp01(0.4f + speed / 4f));
                    audio_.StopLoop(fast ? "swim_loop" : "swim_fast_loop");
                }
                else { audio_.StopLoop("swim_loop"); audio_.StopLoop("swim_fast_loop"); }
                return;
            }
            audio_.StopLoop("swim_loop"); audio_.StopLoop("swim_fast_loop");
            float flat = new Vector2(v.x, v.z).magnitude;
            if (!playing || !player.IsGrounded || flat < 0.3f) { stepTimer = 0.1f; return; }
            stepTimer -= Time.deltaTime;
            if (stepTimer > 0f) return;
            stepTimer = flat > 2.5f ? 0.32f : 0.52f;
            float water = atmosphere != null ? atmosphere.waterLevel : 30f;
            var env = EnvironmentZone.Evaluate(player.transform.position, water);
            bool dry = env == EnvironmentState.DryInterior || env == EnvironmentState.Airlock;
            audio_.PlaySFX(dry ? "step_dry" : "step_seabed", Random.Range(0.8f, 1f));
        }
    }
}
