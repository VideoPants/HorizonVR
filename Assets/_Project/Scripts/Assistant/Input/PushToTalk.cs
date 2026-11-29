using HorizonVR.Platform;
using HorizonVR.Speech;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HorizonVR.Assistant
{
    /// <summary>
    /// Optional fallback to hands-free voice: hold the push-to-talk action (V on the keyboard, B or the right stick
    /// press on Quest controllers; see Resources/HorizonVR/HorizonVRControls) to record on the shared
    /// <see cref="VoiceCapture"/> stream, release to send. Works whether hands-free is on or off.
    /// </summary>
    public sealed class PushToTalk : MonoBehaviour
    {
        [SerializeField] AssistantTurnController controller;
        [SerializeField, Tooltip("Empty = the VoiceCapture on this object")] VoiceCapture capture;
        [SerializeField, Tooltip("Optional: another action; empty = HorizonVR/PushToTalk")] InputActionReference action;

        InputAction _talk;

        float _pressedAt;

        void Awake()
        {
            if (controller == null) controller = GetComponent<AssistantTurnController>();
        }

        void OnEnable() => _talk = HorizonControls.Resolve(action, HorizonControls.PushToTalk);

        void Update()
        {
            if (_talk == null || controller == null) return;
            if (capture == null) capture = GetComponent<VoiceCapture>();
            if (capture == null) return;

            if (_talk.WasPressedThisFrame() && !controller.Busy)
            {
                if (HorizonControls.FromKeyboard(_talk) && TypedTurnBox.HasFocus) return; // typing a "v"
                if (!AppPermissions.MicrophoneAllowed) controller.SetStatus("Microphone not allowed — allow it in the headset settings.");
                else if (!VoiceCapture.HasMicrophone) controller.SetStatus("No microphone found — type your request below.");
                else
                {
                    if (controller.IsSpeaking) controller.StopSpeaking(); // the user wants to talk now
                    if (capture.BeginManual()) { _pressedAt = Time.unscaledTime; controller.ShowListening(handsFree: false); }
                    else controller.SetStatus("The microphone is still starting — try again in a moment.");
                }
            }
            else if (_talk.WasReleasedThisFrame() && capture.Segmenter != null && capture.Segmenter.Manual)
            {
                var samples = capture.EndManual();
                if (samples != null) _ = controller.SubmitSpeechAsync(samples, capture.SampleRate, _pressedAt);
                else controller.SetStatus($"Too short — hold {HorizonControls.Hint(HorizonControls.PushToTalk)} while you speak.");
            }
        }
    }
}
