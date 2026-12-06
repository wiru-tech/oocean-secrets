using System.Collections.Generic;
using UnityEngine;

namespace OceanSecrets.Gameplay
{
    public enum ScoreRank { S, A, B, C }

    /// <summary>
    /// Tracks play time (only while the game is Playing, so the pause menu is excluded), oxygen Retry events and the time
    /// taken by each expedition. Values freeze when the game enters Ending; the Results screen reads them from here.
    /// An expedition runs from the start of its preparation stage until its return tasks are finished:
    /// first = dive preparation -> samples deposited, second = repair preparation -> generator repaired.
    /// Added automatically by GameManager. Values live for the current playthrough only.
    /// </summary>
    public class ScoreManager : MonoBehaviour
    {
        public const int ExpeditionCount = 2;
        static readonly string[] StartStages = { "exp1_prepare", "repair_prep" };
        static readonly string[] EndStages = { "analysis", "final_research" };      // first stage after each expedition

        public float PlayTime { get; private set; }
        public int RetryCount => oxygen != null ? oxygen.RecoveryCount : 0;
        public bool IsFinal { get; private set; }
        public ScoreRank Rank => CalculateRank(PlayTime, RetryCount);

        readonly List<string> bonuses = new List<string>();
        /// <summary>Optional hidden finds made this playthrough (shown on the Results screen; the rank is not affected).</summary>
        public IReadOnlyList<string> Bonuses => bonuses;
        public bool AddBonus(string name)
        {
            if (IsFinal || bonuses.Contains(name)) return false;
            bonuses.Add(name);
            return true;
        }

        readonly float[] startedAt = { -1f, -1f };
        readonly float[] duration = { -1f, -1f };
        OxygenManager oxygen;

        void Awake() { oxygen = FindAnyObjectByType<OxygenManager>(); }

        void OnEnable()
        {
            GameplayEvents.MissionStageChanged += OnStage;
            GameplayEvents.GameStateChanged += OnState;
        }

        void OnDisable()
        {
            GameplayEvents.MissionStageChanged -= OnStage;
            GameplayEvents.GameStateChanged -= OnState;
        }

        void Update()
        {
            var gm = GameManager.Instance;
            if (!IsFinal && gm != null && gm.State == GameState.Playing) PlayTime += Time.unscaledDeltaTime;
        }

        void OnState(GameState from, GameState to) { if (to == GameState.Ending) IsFinal = true; }

        void OnStage(int index, string stageId)
        {
            if (IsFinal) return;
            for (int i = 0; i < ExpeditionCount; i++)
            {
                if (stageId == StartStages[i] && startedAt[i] < 0f) startedAt[i] = PlayTime;
                else if (stageId == EndStages[i] && startedAt[i] >= 0f && duration[i] < 0f) duration[i] = PlayTime - startedAt[i];
            }
        }

        /// <summary>Seconds taken by expedition 0 or 1: final value once finished, running value while active, -1 if not started.</summary>
        public float ExpeditionTime(int i)
        {
            if (i < 0 || i >= ExpeditionCount || startedAt[i] < 0f) return -1f;
            return duration[i] >= 0f ? duration[i] : PlayTime - startedAt[i];
        }

        /// <summary>S: under 15 min, no retries. A: under 20 min, at most 1. B: under 25 min, at most 2. C: anything else.</summary>
        public static ScoreRank CalculateRank(float seconds, int retries)
        {
            if (seconds < 15f * 60f && retries == 0) return ScoreRank.S;
            if (seconds < 20f * 60f && retries <= 1) return ScoreRank.A;
            if (seconds < 25f * 60f && retries <= 2) return ScoreRank.B;
            return ScoreRank.C;
        }

        public static string FormatTime(float seconds)
        {
            if (seconds < 0f) return "--:--";
            int whole = Mathf.FloorToInt(seconds);
            return (whole / 60).ToString("00") + ":" + (whole % 60).ToString("00");
        }
    }
}
