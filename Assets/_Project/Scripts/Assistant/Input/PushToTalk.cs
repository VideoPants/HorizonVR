using HorizonVR.Speech;
using UnityEngine;
using UnityEngine.InputSystem;

namespace HorizonVR.Assistant
{
    /// <summary>Hold a key (default V) to record, release to send the utterance as an assistant turn.</summary>
    public sealed class PushToTalk : MonoBehaviour
    {
        [SerializeField] AssistantTurnController controller;
        [SerializeField] MicrophoneRecorder recorder;
        [SerializeField] Key key = Key.V;

        void Awake()
        {
            if (controller == null) controller = GetComponent<AssistantTurnController>();
            if (recorder == null) recorder = GetComponent<MicrophoneRecorder>();
        }

        void Update()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || controller == null || recorder == null || TypedTurnBox.HasFocus) return;
            var control = keyboard[key];
            if (control.wasPressedThisFrame && !controller.Busy)
            {
                if (!MicrophoneRecorder.HasMicrophone) controller.SetStatus("No microphone found — type your request below.");
                else if (recorder.Begin()) controller.ShowListening();
            }
            else if (control.wasReleasedThisFrame && recorder.IsRecording)
            {
                var samples = recorder.End();
                if (samples != null) _ = controller.SubmitSpeechAsync(samples, MicrophoneRecorder.SampleRate);
                else controller.SetStatus("Too short — hold V while you speak.");
            }
        }
    }
}
