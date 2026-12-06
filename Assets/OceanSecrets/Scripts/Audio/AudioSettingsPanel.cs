using OceanSecrets.Gameplay;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OceanSecrets.Audio
{
    /// <summary>Master / Music / SFX sliders. Built at run time. Sliders preview the change at once; APPLY saves it, CANCEL goes back.</summary>
    public class AudioSettingsPanel : MonoBehaviour
    {
        static AudioSettingsPanel open;
        Slider master, music, sfx;
        float m0, mu0, s0;

        public static bool IsOpen => open != null;

        public static void Show(TMP_FontAsset font)
        {
            if (open != null || AudioManager.Instance == null) return;
            var screen = UIKit.Screen("AudioSettingsScreen", out var group);
            screen.GetComponent<Canvas>().sortingOrder = 700;
            group.alpha = 1f; group.interactable = true;
            var panel = screen.AddComponent<AudioSettingsPanel>();
            panel.Build(screen.transform, font);
            open = panel;
        }

        void Build(Transform root, TMP_FontAsset font)
        {
            var am = AudioManager.Instance;
            m0 = am.Master; mu0 = am.MusicVolume; s0 = am.SfxVolume;
            var win = UIKit.Window(root, new Vector2(560f, 380f));
            UIKit.Label("Title", win, new Vector2(0f, 150f), new Vector2(520f, 44f), 32f, UIKit.Cyan, FontStyles.Bold, "AUDIO SETTINGS", font);
            master = Row(win, "Master", 80f, m0, font);
            music = Row(win, "Music", 20f, mu0, font);
            sfx = Row(win, "Effects", -40f, s0, font);
            var apply = UIKit.Button(win, new Vector2(-135f, -130f), "APPLY", font, null);
            var cancel = UIKit.Button(win, new Vector2(135f, -130f), "CANCEL", font, null);
            apply.onClick.AddListener(() => { Preview(true); Close(); });
            cancel.onClick.AddListener(() => { AudioManager.Instance.SetVolumes(m0, mu0, s0, false); Close(); });
        }

        Slider Row(Transform win, string label, float y, float value, TMP_FontAsset font)
        {
            UIKit.Label(label + "Label", win, new Vector2(-190f, y), new Vector2(150f, 36f), 20f, UIKit.TextMain, FontStyles.Bold, label, font);
            var root = UIKit.Box(label + "Slider", win, new Vector2(40f, y), new Vector2(280f, 14f), new Color(0.07f, 0.16f, 0.26f, 1f));
            var fill = UIKit.Box("Fill", root, Vector2.zero, Vector2.zero, UIKit.Cyan);
            fill.anchorMin = Vector2.zero; fill.anchorMax = Vector2.one; fill.offsetMin = fill.offsetMax = Vector2.zero;
            var handle = UIKit.Box("Handle", root, Vector2.zero, new Vector2(18f, 30f), Color.white);
            handle.GetComponent<Image>().raycastTarget = true;
            var slider = root.gameObject.AddComponent<Slider>();
            slider.fillRect = fill; slider.handleRect = handle; slider.targetGraphic = handle.GetComponent<Image>();
            slider.direction = Slider.Direction.LeftToRight; slider.minValue = 0f; slider.maxValue = 1f; slider.value = value;
            slider.onValueChanged.AddListener(_ => Preview(false));
            var hit = UIKit.Box("Hit", root, Vector2.zero, Vector2.zero, new Color(0, 0, 0, 0));
            hit.anchorMin = new Vector2(0f, -1.5f); hit.anchorMax = new Vector2(1f, 2.5f); hit.offsetMin = hit.offsetMax = Vector2.zero;
            hit.GetComponent<Image>().raycastTarget = true;
            hit.SetAsFirstSibling();
            return slider;
        }

        void Preview(bool save)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.SetVolumes(master.value, music.value, sfx.value, save);
        }

        void Close() { open = null; Destroy(gameObject); }
        void OnDestroy() { if (open == this) open = null; }
    }
}
