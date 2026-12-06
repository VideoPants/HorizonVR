using System;
using UnityEngine;
#if UNITY_ANDROID && !UNITY_EDITOR
using UnityEngine.Android;
#endif

namespace HorizonVR.Speech
{
    /// <summary>
    /// Always-on microphone (looping clip) feeding an <see cref="UtteranceSegmenter"/>. Hands-free: the VAD decides
    /// when an utterance starts and ends. Push-to-talk fallbacks use <see cref="BeginManual"/>/<see cref="EndManual"/>
    /// on the same stream, so there is only ever one open microphone. Who is "the assistant talking" comes from
    /// <see cref="AssistantActive"/> (half-duplex gate with a tail, see <see cref="VadSettings.ttsTailMs"/>).
    /// </summary>
    public sealed class VoiceCapture : MonoBehaviour
    {
        const int ClipSeconds = 4;

        [SerializeField, Tooltip("Empty = Resources/HorizonVR/VadSettings (or defaults)")] VadSettings settings;

        /// <summary>Test runs set this so a real microphone never opens or produces turns.</summary>
        public static bool DisabledForTests;

        AudioClip _clip;
        string _device;
        int _read;
        float _retryAt;
        bool _loggedWaiting;
        HalfDuplexGate _gate;

        public VadSettings Settings => settings != null ? settings : settings = VadSettings.LoadOrDefault();
        public UtteranceSegmenter Segmenter { get; private set; }
        public IVoiceActivityDetector Vad => Segmenter?.Vad;
        public bool IsOpen => _clip != null;
        public int SampleRate => Segmenter != null ? Segmenter.SampleRate : Settings.sampleRate;

        /// <summary>Hands-free on/off (manual push-to-talk works either way while the mic is open).</summary>
        public bool HandsFree { get; set; } = true;

        /// <summary>True while the assistant speaks or thinks; the mic is gated then (plus the tail).</summary>
        public Func<bool> AssistantActive { get; set; }
        public bool Gated { get; private set; }

        /// <summary>Swap the detector (another algorithm); default = <see cref="EnergyVad"/>.</summary>
        public Func<VadSettings, IVoiceActivityDetector> DetectorFactory { get; set; } = s => new EnergyVad(s);

        public event Action SpeechStarted;
        public event Action<float[]> UtteranceReady;
        public event Action Rejected;

        public static bool HasMicrophone => Microphone.devices.Length > 0;

        public static bool PermissionGranted
        {
            get
            {
#if UNITY_ANDROID && !UNITY_EDITOR
                return Permission.HasUserAuthorizedPermission(Permission.Microphone);
#else
                return true;
#endif
            }
        }

        void OnEnable() => _retryAt = 0f;
        void OnDisable() => Close();

        void Update()
        {
            if (DisabledForTests) { if (IsOpen) Close(); return; }
            if (!IsOpen) { TryOpen(); return; }

            Gated = (_gate ??= new HalfDuplexGate(Settings.ttsTailMs / 1000f)).Update(AssistantActive?.Invoke() ?? false, Time.unscaledTimeAsDouble);
            if (!Microphone.IsRecording(_device)) { Debug.LogWarning("[HorizonVR] Voice: microphone stopped; reopening."); Close(); return; }

            var pos = Microphone.GetPosition(_device);
            if (pos < 0 || pos == _read) return;
            var total = _clip.samples;
            var count = pos > _read ? pos - _read : total - _read + pos;
            // GetData wraps around the end of a looping clip.
            var chunk = new float[count * _clip.channels];
            _clip.GetData(chunk, _read);
            _read = pos;
            if (_clip.channels > 1) chunk = Downmix(chunk, _clip.channels);

            // Hands-free off or the assistant talking: the VAD can't start (the pre-roll stays fresh for push-to-talk).
            Segmenter.Push(chunk, 0, chunk.Length, Gated || !HandsFree);
        }

        void TryOpen()
        {
            if (Time.unscaledTime < _retryAt) return;
            _retryAt = Time.unscaledTime + 1f;
            if (!PermissionGranted || !HasMicrophone)
            {
                if (!_loggedWaiting) Debug.Log($"[HorizonVR] Voice: waiting for {(PermissionGranted ? "a microphone" : "microphone permission")}.");
                _loggedWaiting = true;
                return;
            }

            var s = Settings;
            _device = string.IsNullOrEmpty(s.deviceName) ? null : s.deviceName;
            Microphone.GetDeviceCaps(_device, out var min, out var max);
            var rate = min == 0 && max == 0 ? s.sampleRate : Mathf.Clamp(s.sampleRate, min, max);
            _clip = Microphone.Start(_device, true, ClipSeconds, rate);
            if (_clip == null) { Debug.LogWarning("[HorizonVR] Voice: Microphone.Start failed; retrying."); return; }

            _read = 0;
            var segmenter = new UtteranceSegmenter(DetectorFactory(s), s, _clip.frequency);
            segmenter.SpeechStarted += () => SpeechStarted?.Invoke();
            segmenter.UtteranceReady += u => UtteranceReady?.Invoke(u);
            segmenter.Rejected += () => Rejected?.Invoke();
            Segmenter = segmenter;
            Debug.Log($"[HorizonVR] Voice: mic open '{_device ?? Microphone.devices[0]}' at {_clip.frequency} Hz; VAD {segmenter.Vad.GetType().Name}, " +
                      $"frame {s.frameMs} ms, pre-roll {s.preRollMs} ms, hangover {s.hangoverMs} ms, TTS tail {s.ttsTailMs} ms, hands-free {HandsFree}");
        }

        void Close()
        {
            if (_clip == null) return;
            Microphone.End(_device);
            Destroy(_clip);
            _clip = null;
            Segmenter = null;
        }

        static float[] Downmix(float[] interleaved, int channels)
        {
            var mono = new float[interleaved.Length / channels];
            for (var i = 0; i < mono.Length; i++)
            {
                var sum = 0f;
                for (var c = 0; c < channels; c++) sum += interleaved[i * channels + c];
                mono[i] = sum / channels;
            }

            return mono;
        }

        /// <summary>Push-to-talk: start a manual recording (false if the mic isn't open).</summary>
        public bool BeginManual()
        {
            if (Segmenter == null) return false;
            Segmenter.BeginManual();
            return true;
        }

        public float[] EndManual() => Segmenter?.EndManual();

        /// <summary>Drop anything half-heard (scenario switch).</summary>
        public void Cancel() => Segmenter?.Cancel();
    }
}
