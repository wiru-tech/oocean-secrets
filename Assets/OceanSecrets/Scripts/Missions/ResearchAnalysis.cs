using System;
using System.Text;
using UnityEngine;

namespace OceanSecrets.Gameplay
{
    public enum AnalysisState { Idle, Running, Interrupted, Complete }

    [Serializable]
    public class AnalysisSaveState { public int state; public float progress; public bool resumed; }

    /// <summary>
    /// Stage C1 sample analysis: runs 0 -> stopAt (65 %) over 'secondsToStop', then raises analysis.interrupted and triggers the
    /// power failure exactly once. Cannot run twice; cannot complete until power is restored (Stage D).
    /// Shows progress in the shared ResearchPanelUI (text updated only when the integer percentage changes).
    /// </summary>
    public class ResearchAnalysis : MonoBehaviour
    {
        public const string StartObjectiveId = "analysis.run";
        public const string InterruptFlag = "analysis.interrupted";
        public const string ModalKey = ResearchAnalyzer.ModalKey;
        public MissionManager missions;
        public PowerFailureController power;
        public ResearchPanelUI panel;
        [Range(0.1f, 1f)] public float stopAt = 0.65f;
        [Tooltip("Seconds to go from 0 % to the interruption point.")]
        public float secondsToStop = 20f;
        [Tooltip("Seconds to go from the interruption point to 100 % after power is restored.")]
        public float resumeSeconds = 12f;
        public const string ResumeObjectiveId = "final.analysis";
        public const string CompleteFlag = "analysis.complete";
        public bool Resumed { get; private set; }
        public int CompleteCount { get; private set; }

        public AnalysisState State { get; private set; } = AnalysisState.Idle;
        public float Progress { get; private set; }
        public int StartCount { get; private set; }
        public int InterruptCount { get; private set; }
        int lastPct = -1;

        public bool CanStart
        {
            get
            {
                if (State != AnalysisState.Idle || missions == null) return false;
                var o = missions.CurrentObjective;
                return o != null && o.id == StartObjectiveId && missions.IsOpen(o);
            }
        }

        public bool Begin()
        {
            if (!CanStart) return false;
            State = AnalysisState.Running; Progress = 0f; lastPct = -1; StartCount++;
            GameplayEvents.Notify("Sample analysis started", 2.5f);
            ShowPanel();
            return true;
        }

        /// <summary>Stage D: resume from the interruption point once power is restored and the final objective is open.</summary>
        public bool CanResume
        {
            get
            {
                if (State != AnalysisState.Interrupted || missions == null) return false;
                var gm = GameManager.Instance; if (gm != null && gm.Power != PowerState.Restored) return false;
                var o = missions.CurrentObjective;
                return o != null && o.id == ResumeObjectiveId && missions.IsOpen(o);
            }
        }

        public bool Resume()
        {
            if (!CanResume) return false;
            State = AnalysisState.Running; Resumed = true; lastPct = -1;     // Progress kept (65 %)
            GameplayEvents.Notify("Research analysis resumed", 2.5f);
            ShowPanel();
            return true;
        }

        void Update()
        {
            if (State != AnalysisState.Running) return;
            if (Resumed)
            {
                Progress = Mathf.Min(1f, Progress + Time.deltaTime * (1f - stopAt) / Mathf.Max(0.1f, resumeSeconds));
                int p2 = Mathf.FloorToInt(Progress * 100f + 0.001f);
                if (p2 != lastPct) { lastPct = p2; RefreshPanel(); }
                if (Progress >= 1f) Complete();
                return;
            }
            Progress = Mathf.Min(stopAt, Progress + Time.deltaTime * stopAt / Mathf.Max(0.1f, secondsToStop));
            int pct = Mathf.FloorToInt(Progress * 100f + 0.001f);
            if (pct != lastPct) { lastPct = pct; RefreshPanel(); }
            if (Progress >= stopAt) Interrupt();
        }

        void Interrupt()
        {
            if (State != AnalysisState.Running) return;
            State = AnalysisState.Interrupted; Progress = stopAt; InterruptCount++;
            if (power != null) power.Trigger();
            if (missions != null) missions.ReportFlag(InterruptFlag);
            RefreshPanel();
        }

        void Complete()
        {
            if (State != AnalysisState.Running) return;
            State = AnalysisState.Complete; Progress = 1f; CompleteCount++;
            if (missions != null) missions.ReportFlag(CompleteFlag);
            GameplayEvents.Notify("RESEARCH ANALYSIS COMPLETE", 4f);
            RefreshPanel();
            ShowDiscoveryResult();
        }

        void ShowDiscoveryResult()
        {
            var result = GetComponent<DiscoveryResultUI>();
            if (result == null) result = gameObject.AddComponent<DiscoveryResultUI>();
            result.Request(missions, panel);
        }

        public string Bar()
        {
            int filled = Mathf.RoundToInt(Progress * 20f);
            var sb = new StringBuilder("<color=#3FE0FF>");
            for (int i = 0; i < 20; i++) { if (i == filled) sb.Append("</color><color=#2A4A66>"); sb.Append('■'); }
            sb.Append("</color>  ").Append(Mathf.FloorToInt(Progress * 100f + 0.001f)).Append(" %");
            return sb.ToString();
        }

        public string Body()
        {
            if (State == AnalysisState.Complete)
                return "<color=#6BE39A>RESEARCH ANALYSIS COMPLETE</color>\n\n" + Bar() + "\n\nAll 5 specimens analysed.";
            if (State == AnalysisState.Interrupted && GameManager.Instance != null && GameManager.Instance.Power == PowerState.Restored)
                return "<color=#3FE0FF>POWER RESTORED</color> - analysis paused at " + Mathf.RoundToInt(Progress * 100f) + "%\n\n" + Bar() + "\n\nResume the analysis to finish the research.";
            if (State == AnalysisState.Interrupted)
                return "<color=#FF4D5E>POWER FAILURE — ANALYSIS INTERRUPTED AT " + Mathf.RoundToInt(stopAt * 100f) + "%</color>\n\n" + Bar() + "\n\nEmergency power active. Investigate the power failure.";
            return (Resumed ? "Resuming analysis of 5 specimens..." : "Analysing 5 specimens...") + "\n\n" + Bar();
        }

        void ShowPanel()
        {
            if (panel == null) return;
            if (panel.IsOpen && panel.OpenKey == ModalKey) { panel.SetBody(Body()); return; }
            panel.Show(ModalKey, "SPECIMEN ANALYZER", "RESEARCH ANALYSIS", Body());
        }

        void RefreshPanel() { if (panel != null && panel.IsOpen && panel.OpenKey == ModalKey) panel.SetBody(Body()); }

        public AnalysisSaveState Capture() => new AnalysisSaveState { state = (int)State, progress = Progress, resumed = Resumed };
        public void Restore(AnalysisSaveState s) { if (s == null) return; State = (AnalysisState)s.state; Progress = s.progress; Resumed = s.resumed; }
    }
}
