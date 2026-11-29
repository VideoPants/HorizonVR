using UnityEngine;

namespace HorizonVR.Speech
{
    /// <summary>
    /// Tuning for hands-free voice (Resources/HorizonVR/VadSettings). Levels are RMS of samples in -1..1; times in
    /// milliseconds. Defaults suit the Quest Pro mic in a quiet room and a laptop mic on the desktop.
    /// </summary>
    [CreateAssetMenu(menuName = "HorizonVR/Voice Activity Settings", fileName = "VadSettings")]
    public sealed class VadSettings : ScriptableObject
    {
        public const string ResourcePath = "HorizonVR/VadSettings";

        [Header("Hands-free")]
        [Tooltip("Always listening in scenarios. Off = push-to-talk only.")]
        public bool handsFree = true;
        [Tooltip("Also hands-free in the desktop editor/player (laptop speakers are gated like the headset's).")]
        public bool handsFreeOnDesktop = true;

        [Header("Detection")]
        [Range(10, 30)] public int frameMs = 20;
        [Tooltip("Speech must be this many times louder than the noise floor")]
        [Range(1.5f, 10f)] public float startRatio = 3f;
        [Tooltip("Never start below this RMS, however quiet the room")]
        [Range(0.001f, 0.1f)] public float minStartLevel = 0.012f;
        [Tooltip("Once talking, keep going while above this fraction of the start threshold (hysteresis)")]
        [Range(0.2f, 1f)] public float continueRatio = 0.55f;
        [Tooltip("Loud frames in a row before speech counts as started")]
        [Range(1, 10)] public int attackFrames = 3;
        [Tooltip("Silence after speech before the utterance is sent")]
        [Range(200, 2000)] public int hangoverMs = 750;
        [Tooltip("Shorter utterances (not counting the hangover) are ignored")]
        [Range(100, 1500)] public int minSpeechMs = 300;
        [Range(3, 30)] public int maxUtteranceSeconds = 12;
        [Tooltip("Audio kept from before the start so the first syllable isn't cut")]
        [Range(0, 1000)] public int preRollMs = 350;

        [Header("Noise floor")]
        [Range(0.0005f, 0.05f)] public float initialNoiseFloor = 0.004f;
        [Range(0.0001f, 0.01f)] public float minNoiseFloor = 0.001f;
        [Range(0.005f, 0.2f)] public float maxNoiseFloor = 0.05f;
        [Tooltip("Per-frame adaptation when the room gets louder (slow, so speech doesn't become 'noise')")]
        [Range(0.001f, 0.2f)] public float floorRiseRate = 0.01f;
        [Tooltip("Per-frame adaptation when the room gets quieter")]
        [Range(0.01f, 0.5f)] public float floorFallRate = 0.08f;

        [Header("Half duplex (ignore the avatar's own voice)")]
        [Tooltip("Keep the mic ignored this long after the assistant stops speaking (room echo, speaker ring-out)")]
        [Range(0, 1500)] public int ttsTailMs = 700;
        [Tooltip("Let the user interrupt the assistant by speaking clearly louder than the threshold")]
        public bool allowBargeIn = false;
        [Tooltip("Barge-in needs this many times the normal start threshold…")]
        [Range(1.5f, 10f)] public float bargeInRatio = 3f;
        [Tooltip("…and at least this RMS")]
        [Range(0.01f, 0.5f)] public float bargeInMinLevel = 0.08f;

        [Header("Microphone")]
        [Tooltip("Empty = system default")] public string deviceName = "";
        [Tooltip("Requested capture rate (Whisper wants 16 kHz); clamped to what the device supports")]
        public int sampleRate = 16000;
        [Tooltip("Log every start / end / rejection (handy with adb logcat)")]
        public bool verboseLog = true;

        public int FrameSamples(int rate) => Mathf.Max(1, rate * frameMs / 1000);
        public int Frames(int ms) => Mathf.Max(1, Mathf.CeilToInt(ms / (float)frameMs));

        public static VadSettings LoadOrDefault()
        {
            var s = Resources.Load<VadSettings>(ResourcePath);
            return s != null ? s : CreateInstance<VadSettings>();
        }
    }
}
