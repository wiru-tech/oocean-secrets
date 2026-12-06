using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace OceanSecrets.Gameplay
{
    /// <summary>Code-built UI pieces in the game's navy / cyan style, shared by the Discovery and Results screens.</summary>
    public static class UIKit
    {
        public static readonly Color Backdrop = new Color(0.02f, 0.05f, 0.10f, 0.94f);
        public static readonly Color Navy = new Color32(0x0B, 0x14, 0x26, 0xF0);
        public static readonly Color Deep = new Color32(0x12, 0x3A, 0x5A, 0xFF);
        public static readonly Color Cyan = new Color32(0x3F, 0xE0, 0xFF, 0xFF);
        public static readonly Color TextMain = new Color32(0xE6, 0xF4, 0xFF, 0xFF);
        public static readonly Color TextDim = new Color32(0x8F, 0xB3, 0xCC, 0xFF);

        /// <summary>Full-screen overlay canvas with a dark backdrop. Starts invisible and not interactable (for fading in).</summary>
        public static GameObject Screen(string name, out CanvasGroup group)
        {
            var screen = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
            var canvas = screen.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 500;
            var scaler = screen.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1280f, 720f); scaler.matchWidthOrHeight = 0.5f;
            group = screen.GetComponent<CanvasGroup>();
            group.alpha = 0f; group.interactable = false;

            var back = Box("Backdrop", screen.transform, Vector2.zero, Vector2.zero, Backdrop);
            back.anchorMin = Vector2.zero; back.anchorMax = Vector2.one; back.offsetMin = back.offsetMax = Vector2.zero;
            back.GetComponent<Image>().raycastTarget = true;     // blocks clicks to anything underneath
            return screen;
        }

        public static RectTransform Window(Transform parent, Vector2 size)
        {
            var win = Box("Window", parent, Vector2.zero, size, Navy);
            Box("TopBar", win, new Vector2(0f, size.y * 0.5f - 2f), new Vector2(size.x, 4f), Cyan);
            return win;
        }

        public static RectTransform Box(string name, Transform parent, Vector2 position, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = position; rect.sizeDelta = size;
            var image = go.GetComponent<Image>();
            image.color = color; image.raycastTarget = false;
            return rect;
        }

        public static void Label(string name, Transform parent, Vector2 position, Vector2 size, float fontSize, Color color, FontStyles fontStyle, string text, TMP_FontAsset font)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchoredPosition = position; rect.sizeDelta = size;
            var label = go.AddComponent<TextMeshProUGUI>();
            if (font != null) label.font = font;
            label.fontSize = fontSize; label.color = color; label.fontStyle = fontStyle;
            label.alignment = TextAlignmentOptions.Center; label.textWrappingMode = TextWrappingModes.Normal;
            label.raycastTarget = false; label.text = text;
        }

        /// <summary>Button using the same sprite as the research panel's Close button (if available).</summary>
        public static Button Button(Transform parent, Vector2 position, string text, TMP_FontAsset font, ResearchPanelUI style)
        {
            var size = new Vector2(250f, 46f);
            var rect = Box("Button", parent, position, size, Deep);
            var image = rect.GetComponent<Image>();
            image.raycastTarget = true;
            if (style != null && style.closeButton != null && style.closeButton.image != null)
            {
                image.sprite = style.closeButton.image.sprite; image.type = style.closeButton.image.type;
            }
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = colors.selectedColor = new Color(0.75f, 0.95f, 1f); colors.pressedColor = new Color(0.5f, 0.85f, 1f);
            button.colors = colors;
            var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav;
            Label("Label", rect, Vector2.zero, size, 17f, TextMain, FontStyles.Bold, text, font);
            return button;
        }
    }
}
