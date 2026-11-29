using UnityEngine;

namespace HorizonVR.Assistant
{
    /// <summary>Desktop fallback: a small text box (Enter sends) plus the assistant's status line.</summary>
    public sealed class TypedTurnBox : MonoBehaviour
    {
        const string ControlName = "hvr-typed-turn";

        [SerializeField] AssistantTurnController controller;
        [SerializeField] bool visible = true;

        string _text = "";

        /// <summary>True while the user is typing, so push-to-talk and other hotkeys stay quiet.</summary>
        public static bool HasFocus { get; private set; }

        void Awake()
        {
            if (controller == null) controller = GetComponent<AssistantTurnController>();
        }

        void OnDisable() => HasFocus = false;

        void OnGUI()
        {
            if (!visible || controller == null) return;
            var area = new Rect(12, Screen.height - 126, Mathf.Min(560, Screen.width - 24), 114);
            GUI.Box(area, GUIContent.none);
            GUILayout.BeginArea(new Rect(area.x + 8, area.y + 6, area.width - 16, area.height - 12));
            var voice = controller.GetComponent<HandsFreeVoice>();
            if (voice != null)
            {
                var (color, label) = HeadsetStatusCaption.Look(voice.Indicator);
                var old = GUI.contentColor;
                GUI.contentColor = color;
                GUILayout.Label($"Mic: {label}", GUILayout.Height(18));
                GUI.contentColor = old;
            }

            GUILayout.Label(controller.Busy ? controller.Status + "  ⏳" : controller.Status, GUILayout.Height(voice != null ? 36 : 52));
            GUILayout.BeginHorizontal();
            var submit = Event.current.type == EventType.KeyDown &&
                         (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter) &&
                         GUI.GetNameOfFocusedControl() == ControlName;
            GUI.SetNextControlName(ControlName);
            _text = GUILayout.TextField(_text, 200);
            submit |= GUILayout.Button("Send", GUILayout.Width(64));
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
            HasFocus = GUI.GetNameOfFocusedControl() == ControlName;

            if (submit && !controller.Busy && !string.IsNullOrWhiteSpace(_text))
            {
                _ = controller.SubmitTextAsync(_text.Trim());
                _text = "";
                GUI.FocusControl(null);
            }
        }
    }
}
