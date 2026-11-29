using System;
using System.Collections.Generic;

namespace HorizonVR.Speech
{
    /// <summary>
    /// Cuts a continuous mono stream into utterances with an <see cref="IVoiceActivityDetector"/>: keeps a pre-roll
    /// ring of recent frames so the first syllable survives the attack delay, collects until the VAD ends the
    /// utterance and hands it over. A manual mode (push-to-talk fallback) records everything between Begin and End.
    /// Pure C# so the whole path is testable without a microphone.
    /// </summary>
    public sealed class UtteranceSegmenter
    {
        readonly IVoiceActivityDetector _vad;
        readonly int _frameSize;
        readonly float[] _frame;
        readonly Queue<float[]> _ring = new Queue<float[]>();
        readonly int _ringFrames;
        readonly List<float> _utterance = new List<float>();
        int _fill;
        bool _collecting;

        public UtteranceSegmenter(IVoiceActivityDetector vad, VadSettings settings, int sampleRate)
        {
            _vad = vad ?? throw new ArgumentNullException(nameof(vad));
            SampleRate = sampleRate;
            _frameSize = settings.FrameSamples(sampleRate);
            _frame = new float[_frameSize];
            _ringFrames = settings.Frames(Math.Max(settings.frameMs, settings.preRollMs)) + settings.attackFrames;
            MaxManualSamples = settings.maxUtteranceSeconds * sampleRate * 2;
        }

        public int SampleRate { get; }
        public int FrameSize => _frameSize;
        public IVoiceActivityDetector Vad => _vad;
        public bool Manual { get; private set; }
        public bool InUtterance => _collecting || Manual;
        int MaxManualSamples { get; }

        public event Action SpeechStarted;
        public event Action<float[]> UtteranceReady;
        public event Action Rejected;

        /// <summary>Feed captured samples (any count). <paramref name="gated"/> = the assistant is talking.</summary>
        public void Push(float[] samples, int offset, int count, bool gated)
        {
            for (var i = 0; i < count; i++)
            {
                _frame[_fill++] = samples[offset + i];
                if (_fill < _frameSize) continue;
                _fill = 0;
                OnFrame(gated);
            }
        }

        void OnFrame(bool gated)
        {
            var copy = (float[])_frame.Clone();
            if (Manual)
            {
                if (_utterance.Count < MaxManualSamples) _utterance.AddRange(copy);
                return;
            }

            var ev = _vad.Process(copy, 0, copy.Length, gated);
            if (_collecting) _utterance.AddRange(copy);
            else
            {
                _ring.Enqueue(copy);
                while (_ring.Count > _ringFrames) _ring.Dequeue();
            }

            switch (ev)
            {
                case VadEvent.SpeechStarted:
                    _utterance.Clear();
                    foreach (var f in _ring) _utterance.AddRange(f); // pre-roll + the attack frames
                    _ring.Clear();
                    _collecting = true;
                    SpeechStarted?.Invoke();
                    break;
                case VadEvent.SpeechEnded:
                    _collecting = false;
                    var done = _utterance.ToArray();
                    _utterance.Clear();
                    UtteranceReady?.Invoke(done);
                    break;
                case VadEvent.Rejected:
                    _collecting = false;
                    _utterance.Clear();
                    Rejected?.Invoke();
                    break;
            }
        }

        /// <summary>Push-to-talk: start recording now (with the pre-roll), bypassing the VAD.</summary>
        public void BeginManual()
        {
            if (Manual) return;
            if (!_collecting) { _utterance.Clear(); foreach (var f in _ring) _utterance.AddRange(f); }
            _ring.Clear();
            _collecting = false;
            Manual = true;
            _vad.Reset();
        }

        /// <summary>Push-to-talk released: the recording, or null if shorter than <paramref name="minSeconds"/>.</summary>
        public float[] EndManual(float minSeconds = 0.2f)
        {
            if (!Manual) return null;
            Manual = false;
            var samples = _utterance.Count >= minSeconds * SampleRate ? _utterance.ToArray() : null;
            _utterance.Clear();
            return samples;
        }

        /// <summary>Drop any half-heard utterance (scenario switched, hands-free turned off).</summary>
        public void Cancel()
        {
            _collecting = Manual = false;
            _utterance.Clear();
            _ring.Clear();
            _fill = 0;
            _vad.Reset();
        }
    }
}
