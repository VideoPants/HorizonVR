using UnityEngine;

namespace HorizonVR.Speech
{
    /// <summary>Push-to-talk capture with Unity's Microphone at 16 kHz mono (what Whisper expects).</summary>
    public sealed class MicrophoneRecorder : MonoBehaviour
    {
        public const int SampleRate = 16000;

        [SerializeField, Tooltip("Empty = system default microphone")] string deviceName;
        [SerializeField, Range(2, 30)] int maxSeconds = 15;

        AudioClip _clip;
        string _device;

        public bool IsRecording => _clip != null && Microphone.IsRecording(_device);
        public static bool HasMicrophone => Microphone.devices.Length > 0;

        public bool Begin()
        {
            if (IsRecording || !HasMicrophone) return false;
            _device = string.IsNullOrEmpty(deviceName) ? null : deviceName;
            _clip = Microphone.Start(_device, false, maxSeconds, SampleRate);
            return _clip != null;
        }

        /// <summary>Stops and returns the recorded samples (trimmed to what was spoken); null if nothing.</summary>
        public float[] End()
        {
            if (_clip == null) return null;
            var length = Microphone.GetPosition(_device);
            if (length <= 0 && !Microphone.IsRecording(_device)) length = _clip.samples; // hit maxSeconds
            Microphone.End(_device);
            float[] samples = null;
            if (length > SampleRate / 5) // shorter than 0.2 s = accidental tap
            {
                samples = new float[length * _clip.channels];
                _clip.GetData(samples, 0);
            }

            Destroy(_clip);
            _clip = null;
            return samples;
        }

        void OnDisable()
        {
            if (_clip != null) End();
        }
    }
}
