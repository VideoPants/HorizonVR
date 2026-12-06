using HorizonVR.Platform;
using UnityEngine;
using UnityEngine.UI;

namespace HorizonVR.Assistant
{
    /// <summary>
    /// The headset counterpart of <see cref="TypedTurnBox"/>'s status line: a small world-space caption below the view
    /// that lazily follows the head and shows the assistant's status ("Just talk to Sam…", "Listening…", the reply) next
    /// to a mic dot: grey = off, green = ready (pulses with your voice), bright green = hearing you, amber = thinking,
    /// blue = the assistant is speaking (mic ignored).
    /// Only built while a headset is running; the desktop keeps its on-screen box.
    /// </summary>
    public sealed class HeadsetStatusCaption : MonoBehaviour
    {
        [SerializeField] AssistantTurnController controller;
        [SerializeField, Tooltip("Metres in front of / below the eyes")] float distance = 1.1f;
        [SerializeField] float drop = 0.38f;

        Transform _panel;
        Text _text;
        Image _dot;
        Text _dotLabel;
        HandsFreeVoice _voice;

        /// <summary>Indicator colour and short label (shared with the desktop status box).</summary>
        public static (Color color, string label) Look(MicIndicator state) => state switch
        {
            MicIndicator.Ready => (new Color(0.25f, 0.75f, 0.4f), "Listening"),
            MicIndicator.Hearing => (new Color(0.3f, 1f, 0.45f), "Hearing you"),
            MicIndicator.Thinking => (new Color(1f, 0.72f, 0.2f), "Thinking"),
            MicIndicator.Speaking => (new Color(0.35f, 0.6f, 1f), "Speaking"),
            _ => (new Color(0.5f, 0.5f, 0.5f), "Mic off"),
        };

        void Awake()
        {
            if (controller == null) controller = GetComponent<AssistantTurnController>();
            _voice = GetComponent<HandsFreeVoice>();
        }

        void LateUpdate()
        {
            var cam = Camera.main;
            if (controller == null || cam == null || !HorizonControls.InHeadset)
            {
                if (_panel != null) _panel.gameObject.SetActive(false);
                return;
            }

            if (_panel == null) Build();
            _panel.gameObject.SetActive(true);
            _text.text = controller.Busy ? controller.Status + "  …" : controller.Status;
            if (_voice == null) _voice = GetComponent<HandsFreeVoice>();
            var state = _voice != null ? _voice.Indicator : MicIndicator.Off;
            var (color, label) = Look(state);
            var vad = _voice != null && _voice.Capture != null ? _voice.Capture.Vad : null;
            var level = vad != null && state is MicIndicator.Ready or MicIndicator.Hearing ? Mathf.Clamp01(vad.Level / Mathf.Max(0.001f, vad.StartThreshold)) : 0f;
            _dot.color = color;
            _dot.rectTransform.localScale = Vector3.one * (0.75f + 0.35f * level);
            _dotLabel.text = label;
            var t = cam.transform;
            var forward = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            var target = t.position + forward * distance + Vector3.down * drop;
            _panel.position = Vector3.Lerp(_panel.position, target, 1f - Mathf.Exp(-3f * Time.deltaTime));
            _panel.rotation = Quaternion.LookRotation(_panel.position - t.position, Vector3.up);
        }

        void Build()
        {
            var go = new GameObject("HeadsetStatusCaption", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(transform, false);
            go.GetComponent<Canvas>().renderMode = RenderMode.WorldSpace;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(760, 150);
            rect.localScale = Vector3.one * 0.001f;
            go.AddComponent<Image>().color = new Color(0.08f, 0.1f, 0.14f, 0.85f);

            var label = new GameObject("Text", typeof(RectTransform));
            label.transform.SetParent(go.transform, false);
            var lr = (RectTransform)label.transform;
            lr.anchorMin = Vector2.zero;
            lr.anchorMax = Vector2.one;
            lr.offsetMin = new Vector2(140, 14);
            lr.offsetMax = new Vector2(-24, -14);
            _text = label.AddComponent<Text>();
            _text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _text.fontSize = 30;
            _text.color = Color.white;
            _text.alignment = TextAnchor.MiddleCenter;
            _text.horizontalOverflow = HorizontalWrapMode.Wrap;
            _text.verticalOverflow = VerticalWrapMode.Truncate;
            _panel = go.transform;

            var dot = new GameObject("MicDot", typeof(RectTransform));
            dot.transform.SetParent(go.transform, false);
            var dr = (RectTransform)dot.transform;
            dr.anchorMin = dr.anchorMax = new Vector2(0f, 0.5f);
            dr.sizeDelta = new Vector2(64, 64);
            dr.anchoredPosition = new Vector2(70, 14);
            _dot = dot.AddComponent<Image>();
            _dot.sprite = Circle();
            var cap = new GameObject("MicLabel", typeof(RectTransform));
            cap.transform.SetParent(go.transform, false);
            var cr = (RectTransform)cap.transform;
            cr.anchorMin = cr.anchorMax = new Vector2(0f, 0.5f);
            cr.sizeDelta = new Vector2(130, 30);
            cr.anchoredPosition = new Vector2(70, -38);
            _dotLabel = cap.AddComponent<Text>();
            _dotLabel.font = _text.font;
            _dotLabel.fontSize = 18;
            _dotLabel.color = new Color(0.85f, 0.88f, 0.92f);
            _dotLabel.alignment = TextAnchor.MiddleCenter;
            var cam = Camera.main.transform;
            _panel.position = cam.position + cam.forward * distance; // no lerp from the origin on the first frame
        }

        static Sprite _circle;

        /// <summary>A soft-edged disc (no built-in UI sprites in player builds).</summary>
        static Sprite Circle()
        {
            if (_circle != null) return _circle;
            const int n = 64;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[n * n];
            for (var y = 0; y < n; y++)
            for (var x = 0; x < n; x++)
            {
                var d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(n / 2f - d)));
            }

            tex.SetPixels32(px);
            tex.Apply();
            return _circle = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
    }
}
