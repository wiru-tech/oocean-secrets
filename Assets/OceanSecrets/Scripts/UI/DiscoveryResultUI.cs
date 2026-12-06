using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace OceanSecrets.Gameplay
{
    /// <summary>
    /// "Discovery Result" screen shown once the research analysis reaches 100 %. Builds its own overlay canvas (same navy /
    /// cyan style as ResearchPanelUI), fades in with a CanvasGroup and, on Continue, reports ending.viewed and moves the
    /// GameManager to Ending (which starts EndingCinematic). Opens as a locked modal so Esc cannot skip it.
    /// </summary>
    public class DiscoveryResultUI : MonoBehaviour
    {
        public const string ModalKey = "discovery.result";
        public const string ViewedFlag = "ending.viewed";

        public string title = "MARINE DISCOVERY CONFIRMED";
        [TextArea(2, 4)]
        public string summary =
            "All five specimens share a living organism unknown to science.\n" +
            "It glows in the dark and appears to help the damaged reef recover.\n" +
            "The ocean has revealed one of its secrets.";
        [Tooltip("Seconds to fade from invisible to fully visible.")]
        public float fadeSeconds = 1f;

        MissionManager missions;
        ResearchPanelUI style;          // source of the font and button sprite already used in the game
        GameObject screen;
        CanvasGroup group;
        Button continueButton;
        bool pending;

        public bool IsShown => screen != null;
        public bool Continued { get; private set; }

        /// <summary>Queues the screen. It appears as soon as the game is Playing and no locked modal is in the way.</summary>
        public void Request(MissionManager missionManager, ResearchPanelUI panel)
        {
            if (IsShown || Continued) return;
            missions = missionManager; style = panel; pending = true;
        }

        void Update()
        {
            if (pending) TryShow();
            if (group == null || group.alpha >= 1f) return;
            group.alpha = Mathf.MoveTowards(group.alpha, 1f, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeSeconds));
            if (group.alpha >= 1f)
            {
                group.interactable = true;      // no accidental Continue while still fading
                if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(continueButton.gameObject);
            }
        }

        void TryShow()
        {
            var gm = GameManager.Instance;
            if (gm != null)
            {
                if (gm.State != GameState.Playing) return;
                if (style != null) style.Close();
                if (gm.IsModalOpenFor(GameManager.MapModalKey)) gm.CloseModal(GameManager.MapModalKey);
                if (gm.IsModalOpen) return;     // e.g. oxygen depleted: wait until it is resolved
                gm.OpenLockedModal(ModalKey);
            }
            else { Cursor.lockState = CursorLockMode.None; Cursor.visible = true; }
            pending = false;
            Build();
        }

        void Continue()
        {
            if (Continued) return;
            var gm = GameManager.Instance;
            if (gm != null && !gm.TryChangeState(GameState.Ending)) return;
            Continued = true;
            if (missions != null) missions.ReportFlag(ViewedFlag);
            Destroy(screen); screen = null; group = null;     // clears the view for the ending cinematic
        }

        void OnDestroy() { if (screen != null) Destroy(screen); }

        // ------------------------------------------------------------------ UI
        void Build()
        {
            var font = style != null && style.titleText != null ? style.titleText.font : null;
            screen = UIKit.Screen("DiscoveryResultScreen", out group);
            var win = UIKit.Window(screen.transform, new Vector2(720f, 360f));
            UIKit.Label("Header", win, new Vector2(0f, 140f), new Vector2(660f, 22f), 14f, UIKit.TextDim, FontStyles.Bold, "DISCOVERY RESULT", font);
            UIKit.Label("Title", win, new Vector2(0f, 98f), new Vector2(680f, 44f), 32f, UIKit.Cyan, FontStyles.Bold, title, font);
            UIKit.Box("Divider", win, new Vector2(0f, 64f), new Vector2(640f, 1f), UIKit.TextDim);
            UIKit.Label("Summary", win, new Vector2(0f, -15f), new Vector2(640f, 130f), 19f, UIKit.TextMain, FontStyles.Normal, summary, font);
            continueButton = UIKit.Button(win, new Vector2(0f, -128f), "CONTINUE  <color=#8FB3CC>[Enter]</color>", font, style);
            continueButton.onClick.AddListener(Continue);
        }
    }
}
