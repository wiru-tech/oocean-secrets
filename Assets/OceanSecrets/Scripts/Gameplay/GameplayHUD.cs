using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace OceanSecrets.Gameplay
{
    /// <summary>
    /// Gameplay HUD. Original fields (mode/env/airlock/prompt/hints/message) keep their behaviour; Stage A adds the mission panel,
    /// a notification queue, reserved slots (oxygen, minimap, flashlight) and a pause panel.
    /// Text is rebuilt only when the underlying value changes (no per-frame string allocations).
    /// </summary>
    public class GameplayHUD : MonoBehaviour
    {
        public PlayerController player;
        public PlayerInteractor interactor;
        public AirlockController airlock;
        public TMP_Text modeText;        // appearance + movement
        public TMP_Text envText;         // environment
        public TMP_Text airlockText;     // airlock state
        public TMP_Text promptText;
        public TMP_Text hintsText;
        public TMP_Text messageText;
        public float messageSeconds = 3f;

        [Header("Stage A")]
        public MissionManager missions;
        public InventoryManager inventory;
        public TMP_Text missionTitleText;
        public TMP_Text objectiveText;
        public TMP_Text progressText;
        public TMP_Text notificationText;
        public TMP_Text oxygenText;          // reserved (Stage B oxygen)
        public TMP_Text flashlightText;      // reserved (Stage C flashlight)
        public RectTransform minimapSlot;    // reserved (Stage B minimap)
        public GameObject notificationPanel;
        public GameObject pausePanel;

        float messageTimer, notifyTimer;
        readonly Queue<KeyValuePair<string, float>> notifications = new Queue<KeyValuePair<string, float>>();

        // change detection
        PlayerMode lastMode = (PlayerMode)(-1); MovementMode lastMove = (MovementMode)(-1); PlayerEnvironment lastEnv = (PlayerEnvironment)(-1);
        AirlockState lastAirState = (AirlockState)(-1); int lastFillPct = -1; AirlockDoor.DoorState lastInner = (AirlockDoor.DoorState)(-1), lastOuter = (AirlockDoor.DoorState)(-1); bool lastOperational;

        void OnEnable()
        {
            GameplayEvents.Message += ShowMessage;
            GameplayEvents.Notification += OnNotification;
            GameplayEvents.MissionStageChanged += OnStage;
            GameplayEvents.ObjectiveChanged += OnObjective;
            GameplayEvents.InventoryChanged += RefreshMission;
            GameplayEvents.GameStateChanged += OnGameState;
            if (interactor != null) interactor.PromptChanged += OnPrompt;
            if (promptText != null) promptText.text = "";
            if (messageText != null) messageText.text = "";
            if (notificationText != null) notificationText.text = "";
            if (notificationPanel != null) notificationPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(GameManager.Instance != null && GameManager.Instance.State == GameState.Paused);
            if (oxygenText != null) oxygenText.text = "O<sub>2</sub>  --";
            if (flashlightText != null) flashlightText.text = "LIGHT  --";
            lastMode = (PlayerMode)(-1); lastAirState = (AirlockState)(-1);
            RefreshMission();
        }

        void OnDisable()
        {
            GameplayEvents.Message -= ShowMessage;
            GameplayEvents.Notification -= OnNotification;
            GameplayEvents.MissionStageChanged -= OnStage;
            GameplayEvents.ObjectiveChanged -= OnObjective;
            GameplayEvents.InventoryChanged -= RefreshMission;
            GameplayEvents.GameStateChanged -= OnGameState;
            if (interactor != null) interactor.PromptChanged -= OnPrompt;
        }

        void OnPrompt(string p) { if (promptText != null) promptText.text = p ?? ""; }

        void ShowMessage(string t)
        {
            if (messageText == null) return;
            messageText.text = t;
            messageTimer = messageSeconds;
        }

        void OnNotification(string text, float seconds)
        {
            if (string.IsNullOrEmpty(text)) return;
            notifications.Enqueue(new KeyValuePair<string, float>(text, Mathf.Max(0.5f, seconds)));
            while (notifications.Count > maxQueuedNotifications) notifications.Dequeue();   // drop the oldest pending toasts
            if (notifyTimer <= 0f) NextNotification();
        }

        [Tooltip("Pending toasts beyond this are dropped (oldest first) so quick pickups never back up for long.")]
        public int maxQueuedNotifications = 3;

        public void ClearNotifications() { notifications.Clear(); notifyTimer = 0f; NextNotification(); }

        void NextNotification()
        {
            if (notifications.Count == 0)
            {
                notifyTimer = 0f;
                if (notificationText != null) notificationText.text = "";
                if (notificationPanel != null) notificationPanel.SetActive(false);
                return;
            }
            var n = notifications.Dequeue();
            notifyTimer = n.Value;
            if (notificationText != null) notificationText.text = n.Key;
            if (notificationPanel != null) notificationPanel.SetActive(true);
        }

        public int PendingNotifications => notifications.Count;
        public string CurrentNotification => notificationText != null ? notificationText.text : "";

        void OnStage(int index, string id) => RefreshMission();
        void OnObjective(string id) => RefreshMission();
        void OnGameState(GameState from, GameState to)
        {
            if (pausePanel != null) pausePanel.SetActive(to == GameState.Paused);
            if (hintsText != null) lastMode = (PlayerMode)(-1);   // force hint refresh
        }

        public void RefreshMission()
        {
            var stage = missions != null ? missions.CurrentStage : null;
            var obj = missions != null ? missions.CurrentObjective : null;
            if (missionTitleText != null) missionTitleText.text = stage != null ? "MISSION: " + stage.title.ToUpperInvariant() : (missions != null && missions.MissionComplete ? "MISSION COMPLETE" : "");
            if (objectiveText != null) objectiveText.text = obj != null ? obj.description : "";
            if (progressText != null)
            {
                if (obj != null && obj.type == ObjectiveType.CollectCategory) progressText.text = missions.GetProgress(obj) + " / " + obj.requiredCount;
                else progressText.text = "";
            }
        }

        static string EnvName(PlayerEnvironment e)
        {
            switch (e)
            {
                case PlayerEnvironment.DryStation: return "Dry Station";
                case PlayerEnvironment.DryAirlock: return "Dry Airlock";
                case PlayerEnvironment.FloodedAirlock: return "Flooded Airlock";
                default: return "Open Ocean";
            }
        }

        void Update()
        {
            if (player != null && (player.Mode != lastMode || player.Movement != lastMove || player.Environment != lastEnv))
            {
                lastMode = player.Mode; lastMove = player.Movement; lastEnv = player.Environment;
                bool diver = player.Mode == PlayerMode.Diver;
                bool swim = player.Movement == MovementMode.Swimming;
                string pauseKey = GameManager.Instance != null ? "Esc pause" : "Esc cursor";
                if (modeText != null) modeText.text = "SUIT: " + (diver ? "DIVER" : "SCIENTIST") + "   MOVE: " + (swim ? "SWIM" : "WALK");
                if (envText != null) envText.text = "ENV: " + EnvName(player.Environment);
                if (hintsText != null)
                    hintsText.text = swim
                        ? "WASD swim | Shift fast | Space up | Ctrl down | G walk | E interact | V view | " + pauseKey
                        : "WASD walk | Shift run | " + (diver ? "G swim (deep water) | " : "") + "E interact | V view | " + pauseKey;
            }
            if (airlockText != null && airlock != null)
            {
                int pct = Mathf.RoundToInt(airlock.Fill * 100f);
                var inner = airlock.inner != null ? airlock.inner.State : (AirlockDoor.DoorState)(-1); var outer = airlock.outer != null ? airlock.outer.State : (AirlockDoor.DoorState)(-1);
                if (airlock.State != lastAirState || pct != lastFillPct || airlock.Operational != lastOperational || inner != lastInner || outer != lastOuter)
                {
                    lastAirState = airlock.State; lastFillPct = pct; lastOperational = airlock.Operational; lastInner = inner; lastOuter = outer;
                    airlockText.text = "AIRLOCK: " + airlock.Describe();
                }
            }
            if (messageTimer > 0f)
            {
                messageTimer -= Time.unscaledDeltaTime;
                if (messageTimer <= 0f && messageText != null) messageText.text = "";
            }
            if (notifyTimer > 0f)
            {
                notifyTimer -= Time.unscaledDeltaTime;
                if (notifyTimer <= 0f) NextNotification();
            }
        }
    }
}
