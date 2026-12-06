using HorizonVR.Platform;
using HorizonVR.Scenarios;
using HorizonVR.Speech;
using UnityEngine;

namespace HorizonVR.Assistant
{
    /// <summary>What the mic indicator shows (caption dot, desktop status line).</summary>
    public enum MicIndicator { Off, Ready, Hearing, Thinking, Speaking }

    /// <summary>
    /// Hands-free turns: the always-on <see cref="VoiceCapture"/> (VAD + pre-roll) sends each utterance as an assistant
    /// turn — no button. The mic is half-duplex: gated while the assistant thinks or speaks, plus a short tail
    /// (optional barge-in above a clearly higher level). Push-to-talk (<see cref="PushToTalk"/>) stays as a fallback.
    /// </summary>
    public sealed class HandsFreeVoice : MonoBehaviour
    {
        [SerializeField] AssistantTurnController controller;
        [SerializeField] VoiceCapture capture;

        ScenarioRuntime _served;
        float? _speechStart; // for resolving "this/that" against what was pointed at while speaking

        public MicIndicator Indicator { get; private set; }
        public VoiceCapture Capture => capture;

        /// <summary>Listening without a button right now (mic open, hands-free on, in a scenario).</summary>
        public bool Active => capture != null && capture.IsOpen && capture.HandsFree;

        /// <summary>Hands-free is configured for this platform (it may still be waiting for the mic).</summary>
        public bool Enabled => capture != null && IsEnabledOn(capture.Settings);

        public static bool IsEnabledOn(VadSettings s) =>
            s.handsFree && (s.handsFreeOnDesktop || HorizonControls.InHeadset || Application.platform == RuntimePlatform.Android);

        void Awake()
        {
            if (controller == null) controller = GetComponent<AssistantTurnController>();
            if (capture == null) capture = GetComponent<VoiceCapture>();
            if (capture == null) capture = gameObject.AddComponent<VoiceCapture>();
        }

        void OnEnable()
        {
            capture.AssistantActive = () => controller != null && (controller.Busy || controller.IsSpeaking);
            capture.SpeechStarted += OnSpeechStarted;
            capture.UtteranceReady += OnUtterance;
            capture.Rejected += OnRejected;
        }

        void OnDisable()
        {
            capture.SpeechStarted -= OnSpeechStarted;
            capture.UtteranceReady -= OnUtterance;
            capture.Rejected -= OnRejected;
        }

        bool Verbose => capture.Settings.verboseLog;

        void Update()
        {
            if (controller == null) return;
            var runtime = controller.Runtime;
            if (runtime != _served) { _served = runtime; capture.Cancel(); } // a new scenario: drop anything half-heard
            capture.HandsFree = Enabled && runtime != null && runtime.IsInitialised;

            Indicator = !capture.IsOpen ? MicIndicator.Off
                : controller.Busy ? MicIndicator.Thinking
                : controller.IsSpeaking || (capture.Gated && capture.HandsFree) ? MicIndicator.Speaking
                : capture.Segmenter != null && capture.Segmenter.InUtterance ? MicIndicator.Hearing
                : capture.HandsFree ? MicIndicator.Ready
                : MicIndicator.Off;
        }

        void OnSpeechStarted()
        {
            if (controller == null || controller.Busy) return;
            var vad = capture.Vad;
            if (controller.IsSpeaking) // only reachable with barge-in allowed
            {
                if (Verbose) Debug.Log("[HorizonVR] Voice: barge-in, stopping the assistant's speech.");
                controller.StopSpeaking();
            }

            if (Verbose) Debug.Log($"[HorizonVR] Voice: speech started (level {vad.Level:0.000}, floor {vad.NoiseFloor:0.0000}, threshold {vad.StartThreshold:0.000}).");
            _speechStart = Time.unscaledTime - capture.Settings.preRollMs / 1000f;
            controller.ShowListening(handsFree: true);
        }

        void OnUtterance(float[] samples)
        {
            var seconds = samples.Length / (float)capture.SampleRate;
            if (controller == null || controller.Busy || controller.Runtime == null)
            {
                if (Verbose) Debug.Log($"[HorizonVR] Voice: utterance {seconds:0.00} s ignored (assistant busy or no scenario).");
                return;
            }

            if (Verbose) Debug.Log($"[HorizonVR] Voice: speech ended, {seconds:0.00} s → sending turn.");
            _ = controller.SubmitSpeechAsync(samples, capture.SampleRate, _speechStart);
            _speechStart = null;
        }

        void OnRejected()
        {
            if (Verbose) Debug.Log("[HorizonVR] Voice: too short, ignored (not speech).");
            if (controller != null && !controller.Busy) controller.ShowIdle();
        }
    }
}
