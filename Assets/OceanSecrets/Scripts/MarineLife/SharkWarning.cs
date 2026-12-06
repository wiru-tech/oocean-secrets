using OceanSecrets.Gameplay;
using TMPro;
using UnityEngine;

namespace OceanSecrets.MarineLife
{
    /// <summary>The "DANGER ZONE" text near the top of the screen, and the synthesised warning sound (no audio files).</summary>
    public class SharkWarning
    {
        readonly GameObject canvas;
        readonly TextMeshProUGUI label;
        float hold;
        public bool Visible => canvas.activeSelf;

        public SharkWarning(Transform parent)
        {
            canvas = new GameObject("DangerZoneHUD", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler));
            canvas.transform.SetParent(parent, false);
            var c = canvas.GetComponent<Canvas>();
            c.renderMode = RenderMode.ScreenSpaceOverlay; c.sortingOrder = 60;
            var scaler = canvas.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f); scaler.matchWidthOrHeight = 0.5f;

            var text = new GameObject("Text", typeof(RectTransform));
            var rect = (RectTransform)text.transform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -150f); rect.sizeDelta = new Vector2(600f, 60f);
            label = text.AddComponent<TextMeshProUGUI>();
            var hud = Object.FindAnyObjectByType<GameplayHUD>(FindObjectsInactive.Include);
            if (hud != null && hud.missionTitleText != null) label.font = hud.missionTitleText.font;
            label.text = "DANGER ZONE";
            label.fontSize = 38f; label.fontStyle = FontStyles.Bold; label.characterSpacing = 8f;
            label.alignment = TextAlignmentOptions.Center; label.raycastTarget = false;
            canvas.SetActive(false);
        }

        public void Tick(bool near, bool playing, float dt)
        {
            hold = near ? 1.5f : hold - dt;                        // brief: stays a moment after the shark moves off
            bool show = playing && hold > 0f;
            if (canvas.activeSelf != show) canvas.SetActive(show);
            if (!show) return;
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 7f);
            label.color = new Color(1f, 0.36f, 0.2f, pulse * Mathf.Clamp01(hold / 0.4f));
        }

        public static AudioClip Sound()
        {
            const int rate = 22050;
            var data = new float[(int)(rate * 1.1f)];
            for (int i = 0; i < data.Length; i++)
            {
                float t = (float)i / rate;
                float beat = t % 0.55f;
                float envelope = Mathf.Clamp01(beat * 40f) * Mathf.Exp(-beat * 7f);
                float tone = Mathf.Sin(2f * Mathf.PI * 92f * t) + 0.5f * Mathf.Sin(2f * Mathf.PI * 138f * t) + 0.25f * Mathf.Sin(2f * Mathf.PI * 276f * t);
                data[i] = tone * envelope * 0.45f;
            }
            var clip = AudioClip.Create("SharkWarning", data.Length, 1, rate, false);
            clip.SetData(data, 0);
            return clip;
        }
    }
}
