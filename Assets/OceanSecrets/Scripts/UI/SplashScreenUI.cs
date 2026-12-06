using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace OceanSecrets.Gameplay
{
    /// <summary>
    /// Launch splash (scene OceanSecrets_Splash, first in the build list; its GameManager stays in Boot). Logo and tagline
    /// pulse once on navy - fade in, hold, fade out over 3 seconds - then the GameManager moves to Menu and the Main Menu
    /// scene loads. No input needed and no skip.
    /// </summary>
    public class SplashScreenUI : MonoBehaviour
    {
        public const string SceneName = "OceanSecrets_Splash";
        public float fadeInSeconds = 1f;
        public float holdSeconds = 1f;
        public float fadeOutSeconds = 1f;
        [Tooltip("Font used by the gameplay HUD.")]
        public TMP_FontAsset font;

        IEnumerator Start()
        {
            Time.timeScale = 1f;
            Cursor.visible = false;

            // the backdrop stays solid navy; only the logo group pulses
            var screen = UIKit.Screen("SplashScreen", out var backdrop);
            backdrop.alpha = 1f;
            var logo = new GameObject("Logo", typeof(RectTransform), typeof(CanvasGroup));
            logo.transform.SetParent(screen.transform, false);
            var group = logo.GetComponent<CanvasGroup>();
            group.alpha = 0f;
            UIKit.Label("Title", logo.transform, new Vector2(0f, 30f), new Vector2(1100f, 100f), 76f, UIKit.Cyan, FontStyles.Bold, "OCEAN SECRETS", font);
            UIKit.Box("Divider", logo.transform, new Vector2(0f, -30f), new Vector2(420f, 2f), UIKit.Cyan);
            UIKit.Label("Tagline", logo.transform, new Vector2(0f, -65f), new Vector2(1100f, 40f), 24f, UIKit.TextDim, FontStyles.Normal,
                "A story-driven underwater research adventure", font);

            yield return null;      // let the scene finish loading, so the fade starts from the first visible frame

            float total = fadeInSeconds + holdSeconds + fadeOutSeconds;
            for (float time = 0f; time < total; time += Mathf.Min(Time.unscaledDeltaTime, 0.05f))
            {
                float rise = Mathf.Clamp01(time / Mathf.Max(0.01f, fadeInSeconds));
                float fall = Mathf.Clamp01((total - time) / Mathf.Max(0.01f, fadeOutSeconds));
                group.alpha = Mathf.SmoothStep(0f, 1f, Mathf.Min(rise, fall));
                logo.transform.localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(Mathf.PI * time / total));   // slow swell, like a current
                yield return null;
            }
            group.alpha = 0f;

            var gm = GameManager.Instance;
            if (gm != null) gm.TryChangeState(GameState.Menu);
            SceneManager.LoadScene(MainMenuUI.SceneName);
        }
    }
}
