using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OceanSecrets.Gameplay
{
    /// <summary>
    /// Final Results screen shown after the ending cinematic: completion time, oxygen retries and rank (from ScoreManager),
    /// with Play Again and Main Menu buttons. Navy / cyan HUD style, HUD font, fades in through a CanvasGroup.
    /// </summary>
    public class ResultsScreenUI : MonoBehaviour
    {
        public float fadeSeconds = 1f;

        static readonly Color Gold = new Color32(0xFF, 0xB8, 0x1F, 0xFF);
        static readonly Color Green = new Color32(0x6B, 0xE3, 0x9A, 0xFF);
        static readonly Color Yellow = new Color32(0xFF, 0xF2, 0x66, 0xFF);

        GameObject screen;
        CanvasGroup group;
        Button againButton, menuButton;

        public bool IsShown => screen != null;

        public static Color RankColor(ScoreRank rank)
        {
            switch (rank)
            {
                case ScoreRank.S: return Gold;
                case ScoreRank.A: return Green;
                case ScoreRank.B: return Yellow;
                default: return Color.white;
            }
        }

        public void Show()
        {
            if (IsShown) return;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;

            var score = FindAnyObjectByType<ScoreManager>();
            var hud = FindAnyObjectByType<GameplayHUD>(FindObjectsInactive.Include);
            var panel = FindAnyObjectByType<ResearchPanelUI>();
            var font = hud != null && hud.missionTitleText != null ? hud.missionTitleText.font : null;

            screen = UIKit.Screen("ResultsScreen", out group);
            var win = UIKit.Window(screen.transform, new Vector2(640f, 520f));
            UIKit.Label("Heading", win, new Vector2(0f, 205f), new Vector2(600f, 50f), 36f, UIKit.Cyan, FontStyles.Bold, "RESEARCH COMPLETE", font);
            UIKit.Box("Divider", win, new Vector2(0f, 168f), new Vector2(560f, 1f), UIKit.TextDim);

            UIKit.Label("Time", win, new Vector2(0f, 130f), new Vector2(560f, 30f), 22f, UIKit.TextMain, FontStyles.Normal,
                "Total completion time:  <color=#3FE0FF>" + ScoreManager.FormatTime(score != null ? score.PlayTime : -1f) + "</color>", font);
            UIKit.Label("Retries", win, new Vector2(0f, 95f), new Vector2(560f, 30f), 22f, UIKit.TextMain, FontStyles.Normal,
                "Oxygen retries:  <color=#3FE0FF>" + (score != null ? score.RetryCount : 0) + "</color>", font);

            bool found = score != null && score.Bonuses.Count > 0;
            UIKit.Label("Bonus", win, new Vector2(0f, 68f), new Vector2(560f, 22f), 17f, found ? Gold : UIKit.TextDim, FontStyles.Bold,
                found ? "BONUS DISCOVERY:  " + string.Join(", ", score.Bonuses) : "Bonus discovery:  not found", font);

            UIKit.Label("RankCaption", win, new Vector2(0f, 45f), new Vector2(560f, 22f), 14f, UIKit.TextDim, FontStyles.Bold, "FINAL RANK", font);
            UIKit.Label("Rank", win, new Vector2(0f, -40f), new Vector2(560f, 140f), 120f,
                score != null ? RankColor(score.Rank) : Color.white, FontStyles.Bold, score != null ? score.Rank.ToString() : "-", font);

            againButton = UIKit.Button(win, new Vector2(-140f, -190f), "PLAY AGAIN", font, panel);
            againButton.onClick.AddListener(PlayAgain);
            menuButton = UIKit.Button(win, new Vector2(140f, -190f), "MAIN MENU", font, panel);
            menuButton.onClick.AddListener(MainMenu);
            Link(againButton, menuButton); Link(menuButton, againButton);
        }

        // left / right arrows move between the two buttons
        static void Link(Button from, Button to)
        {
            from.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = to, selectOnRight = to };
        }

        void Update()
        {
            if (group == null || group.alpha >= 1f) return;
            group.alpha = Mathf.MoveTowards(group.alpha, 1f, Time.unscaledDeltaTime / Mathf.Max(0.01f, fadeSeconds));
            if (group.alpha < 1f) return;
            group.interactable = true;
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(againButton.gameObject);
        }

        void PlayAgain() => SceneManager.LoadScene(SceneManager.GetActiveScene().name);

        void MainMenu() => SceneManager.LoadScene(MainMenuUI.SceneName);

        void OnDestroy() { if (screen != null) Destroy(screen); }
    }
}
