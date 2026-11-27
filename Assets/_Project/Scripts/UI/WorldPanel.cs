using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.UI;

namespace HorizonVR.UI
{
    /// <summary>Builds small world-space uGUI panels in code (works with the mouse, the XR simulator and controllers).</summary>
    public static class WorldPanel
    {
        static Font _font;
        static Font Font => _font != null ? _font : _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

        /// <summary>A world-space canvas of <paramref name="size"/> pixels at 1 mm per pixel, with a dark background.</summary>
        public static RectTransform Create(string name, Transform parent, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(GraphicRaycaster), typeof(TrackedDeviceGraphicRaycaster));
            go.transform.SetParent(parent, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = size;
            rect.localScale = Vector3.one * 0.001f;
            var bg = go.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.1f, 0.14f, 0.92f);
            var layout = go.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(28, 28, 24, 24);
            layout.spacing = 14;
            layout.childForceExpandHeight = false;
            layout.childControlHeight = true;
            layout.childControlWidth = true;
            return rect;
        }

        public static Text Label(Transform parent, string text, int size, FontStyle style = FontStyle.Normal)
        {
            var go = new GameObject("Label", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var label = go.AddComponent<Text>();
            label.font = Font;
            label.fontSize = size;
            label.fontStyle = style;
            label.color = Color.white;
            label.text = text;
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Overflow;
            go.AddComponent<LayoutElement>().minHeight = size + 8;
            return label;
        }

        public static Button Button(Transform parent, string text, int height, UnityEngine.Events.UnityAction onClick)
        {
            var go = new GameObject("Button", typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var image = go.AddComponent<Image>();
            image.color = new Color(0.18f, 0.42f, 0.62f);
            var button = go.AddComponent<Button>();
            var colors = button.colors;
            colors.highlightedColor = new Color(0.45f, 0.8f, 1f);
            colors.pressedColor = new Color(0.2f, 0.85f, 1f);
            button.colors = colors;
            button.onClick.AddListener(onClick);
            go.AddComponent<LayoutElement>().minHeight = height;
            var label = Label(go.transform, text, 30);
            label.alignment = TextAnchor.MiddleLeft;
            var lr = label.rectTransform;
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = Vector2.one;
            lr.offsetMin = new Vector2(20, 6);
            lr.offsetMax = new Vector2(-20, -6);
            return button;
        }

        /// <summary>One EventSystem with the XR UI module (mouse + tracked devices), created if the scene has none.</summary>
        public static void EnsureEventSystem(Transform parent)
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(XRUIInputModule));
            go.transform.SetParent(parent, false);
        }
    }
}
