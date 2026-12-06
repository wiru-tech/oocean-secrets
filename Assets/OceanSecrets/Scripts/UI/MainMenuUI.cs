using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace OceanSecrets.Gameplay
{
    /// <summary>Simple main menu (scene OceanSecrets_MainMenu): title, Play and Quit, in the game's navy / cyan style.</summary>
    public class MainMenuUI : MonoBehaviour
    {
        public const string SceneName = "OceanSecrets_MainMenu";
        public const string GameSceneName = "OceanSecrets_Gameplay";
        [Tooltip("Font used by the gameplay HUD.")]
        public TMP_FontAsset font;

        void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            if (EventSystem.current == null)
                new GameObject("EventSystem", typeof(EventSystem)).AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

            var screen = UIKit.Screen("MainMenuScreen", out var group);
            group.alpha = 1f; group.interactable = true;
            var win = UIKit.Window(screen.transform, new Vector2(640f, 430f));
            UIKit.Label("Title", win, new Vector2(0f, 100f), new Vector2(600f, 60f), 48f, UIKit.Cyan, FontStyles.Bold, "OCEAN SECRETS", font);
            UIKit.Box("Divider", win, new Vector2(0f, 55f), new Vector2(560f, 1f), UIKit.TextDim);

            var play = UIKit.Button(win, new Vector2(0f, -20f), "PLAY", font, null);
            play.onClick.AddListener(() => SceneManager.LoadScene(GameSceneName));
            var settings = UIKit.Button(win, new Vector2(0f, -90f), "SETTINGS", font, null);
            settings.onClick.AddListener(() => OceanSecrets.Audio.AudioSettingsPanel.Show(font));
            var quit = UIKit.Button(win, new Vector2(0f, -160f), "QUIT", font, null);
            quit.onClick.AddListener(Application.Quit);
            play.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = settings, selectOnUp = quit };
            settings.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = quit, selectOnUp = play };
            quit.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnDown = play, selectOnUp = settings };
            if (OceanSecrets.Audio.AudioManager.Instance != null) OceanSecrets.Audio.AudioManager.Instance.PlayMusic("music_menu");
            EventSystem.current.SetSelectedGameObject(play.gameObject);
        }
    }
}
