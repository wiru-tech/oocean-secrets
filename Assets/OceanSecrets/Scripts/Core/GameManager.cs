using System.Collections.Generic;
using UnityEngine;

namespace OceanSecrets.Gameplay
{
    /// <summary>
    /// Top-level game state (Boot, Menu, Intro, Playing, Paused, Ending), pause/time scale, modal-UI input blocking,
    /// cursor policy and the bridges from player/input to GameplayEvents.
    /// One instance per scene; a second instance destroys itself. Static Instance is reset every Play session.
    /// Transitions are table-driven and deterministic (TryChangeState returns false for illegal transitions).
    /// </summary>
    [DefaultExecutionOrder(-90)]
    public class GameManager : MonoBehaviour
    {
        public static GameManager Instance { get; private set; }

        [Tooltip("State entered on Start. Gameplay scene booted directly -> Playing. A future menu scene will use Menu.")]
        public GameState initialState = GameState.Playing;
        public PlayerController player;
        public PlayerInputReader input;
        public InventoryManager inventory;
        public MissionManager missions;

        public GameState State { get; private set; } = GameState.Boot;
        public PowerState Power { get; private set; } = PowerState.Normal;
        public int TransitionCount { get; private set; }

        readonly List<string> modals = new List<string>();
        public bool IsModalOpen => modals.Count > 0;
        public int ModalCount => modals.Count;

        /// <summary>True when the camera should keep the cursor locked (normal play, no modal UI).</summary>
        public bool WantsCursorLocked => State == GameState.Playing && modals.Count == 0;
        /// <summary>True when movement/camera/interaction input should be active.</summary>
        public bool GameplayInputAllowed => State == GameState.Playing && modals.Count == 0;

        static readonly Dictionary<GameState, GameState[]> Allowed = new Dictionary<GameState, GameState[]>
        {
            { GameState.Boot,    new[] { GameState.Menu, GameState.Intro, GameState.Playing } },
            { GameState.Menu,    new[] { GameState.Intro, GameState.Playing } },
            { GameState.Intro,   new[] { GameState.Playing, GameState.Menu } },
            { GameState.Playing, new[] { GameState.Paused, GameState.Ending, GameState.Intro } },
            { GameState.Paused,  new[] { GameState.Playing, GameState.Menu } },
            { GameState.Ending,  new[] { GameState.Menu } },
        };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Instance = null; }

        void Awake()
        {
            if (Instance != null && Instance != this) { Debug.LogWarning("[GameManager] Duplicate instance destroyed.", this); Destroy(gameObject); return; }
            Instance = this;
            if (GetComponent<ScoreManager>() == null) gameObject.AddComponent<ScoreManager>();         // time, retries, rank
            if (GetComponent<EndingCinematic>() == null) gameObject.AddComponent<EndingCinematic>();   // plays on GameState.Ending
            // one-time reference resolution (no per-frame searches)
            if (player == null) player = FindAnyObjectByType<PlayerController>();
            if (input == null && player != null) input = player.GetComponent<PlayerInputReader>();
            if (inventory == null) inventory = FindAnyObjectByType<InventoryManager>();
            if (missions == null) missions = FindAnyObjectByType<MissionManager>();
        }

        void OnEnable()
        {
            if (player != null) { player.ModeChanged += OnPlayerMode; player.MovementChanged += OnPlayerMovement; }
        }

        void OnDisable()
        {
            if (player != null) { player.ModeChanged -= OnPlayerMode; player.MovementChanged -= OnPlayerMovement; }
        }

        void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                Time.timeScale = 1f;   // never leave the editor/game frozen
            }
        }

        void Start()
        {
            if (Instance != this) return;
            if (initialState == GameState.Playing) SpawnPlayer();
            // a fresh game opens with the cinematic (Intro); it hands over to Playing when it is done
            var opening = initialState == GameState.Playing ? FindAnyObjectByType<CinematicManager>() : null;
            if (opening != null && opening.ShouldPlay() && TryChangeState(GameState.Intro)) { opening.Begin(this); return; }
            TryChangeState(initialState);
        }

        [Header("Spawn (new game)")]
        [Tooltip("Story start position (laboratory). Empty = keep the player where it is placed in the scene.")]
        public Transform playerSpawn;
        public bool SpawnedAtStart { get; private set; }

        /// <summary>Places the player at the spawn marker (position + yaw) safely (CharacterController disabled while moving).</summary>
        public void SpawnPlayer()
        {
            if (player == null || playerSpawn == null) return;
            var cc = player.GetComponent<CharacterController>();
            bool was = cc != null && cc.enabled;
            if (cc != null) cc.enabled = false;
            player.transform.SetPositionAndRotation(playerSpawn.position, Quaternion.Euler(0f, playerSpawn.eulerAngles.y, 0f));
            if (cc != null) cc.enabled = was;
            var cam = FindAnyObjectByType<ThirdPersonCamera>();
            if (cam != null) cam.Yaw = playerSpawn.eulerAngles.y;
            SpawnedAtStart = true;
        }

        void OnPlayerMode(PlayerMode m) { GameplayEvents.RaisePlayerModeChanged(m, player.Movement); }
        void OnPlayerMovement(MovementMode mv) { GameplayEvents.RaisePlayerModeChanged(player.Mode, mv); }

        // ------------------------------------------------------------------ state machine
        public bool CanChangeState(GameState to)
        {
            if (to == State) return false;
            return Allowed.TryGetValue(State, out var targets) && System.Array.IndexOf(targets, to) >= 0;
        }

        public bool TryChangeState(GameState to)
        {
            if (!CanChangeState(to)) return false;
            var from = State;
            State = to;
            TransitionCount++;
            Time.timeScale = to == GameState.Paused ? 0f : 1f;
            ApplyInputPolicy();
            GameplayEvents.RaiseGameStateChanged(from, to);
            return true;
        }

        public bool Pause() => TryChangeState(GameState.Paused);
        public bool Resume() => State == GameState.Paused && TryChangeState(GameState.Playing);
        public bool TogglePause() => State == GameState.Paused ? Resume() : Pause();

        // ------------------------------------------------------------------ modal UI (terminals, map, inventory screens)
        /// <summary>Opens a modal by key (idempotent): gameplay input off, cursor free.</summary>
        public const string MapModalKey = "map.full";
        readonly HashSet<string> lockedModals = new HashSet<string>();
        public string TopModal => modals.Count > 0 ? modals[modals.Count - 1] : null;

        /// <summary>Opens a modal that Esc cannot dismiss (e.g. oxygen depleted - must use Retry).</summary>
        public bool OpenLockedModal(string key) { if (!OpenModal(key)) return false; lockedModals.Add(key); return true; }

        public bool OpenModal(string key)
        {
            if (string.IsNullOrEmpty(key) || modals.Contains(key)) return false;
            modals.Add(key);
            ApplyInputPolicy();
            GameplayEvents.RaiseModalChanged(key, true);
            return true;
        }

        public bool CloseModal(string key)
        {
            if (!modals.Remove(key)) return false;
            lockedModals.Remove(key);
            ApplyInputPolicy();
            GameplayEvents.RaiseModalChanged(key, false);
            return true;
        }

        public bool IsModalOpenFor(string key) => modals.Contains(key);

        void ApplyInputPolicy()
        {
            bool allowed = GameplayInputAllowed;
            if (input != null) input.SetGameplayEnabled(allowed);
            if (!allowed) { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            // when allowed again, ThirdPersonCamera re-locks the cursor (it owns the lock while playing)
        }

        // ------------------------------------------------------------------ power (state only in Stage A)
        public void SetPowerState(PowerState p)
        {
            if (p == Power) return;
            var old = Power; Power = p;
            GameplayEvents.RaisePowerStateChanged(old, p);
        }

        // ------------------------------------------------------------------ input routing (3 button reads per frame)
        void Update()
        {
            if (input == null || !input.IsReady) return;
            if (input.PausePressed)
            {
                if (modals.Count > 0) { if (!lockedModals.Contains(TopModal)) CloseModal(TopModal); }   // Esc closes the top modal first (locked modals ignore Esc)
                else if (State == GameState.Playing || State == GameState.Paused) TogglePause();
            }
            if (input.MapPressed && State == GameState.Playing && (modals.Count == 0 || TopModal == MapModalKey)) GameplayEvents.RaiseMapToggleRequested();   // M opens and closes the map
            if (!GameplayInputAllowed) return;
            // (map toggle handled above)
            if (input.FlashlightPressed) GameplayEvents.RaiseFlashlightToggleRequested();
        }
    }
}
