using UnityEngine;

namespace HorizonVR.Speech
{
    /// <summary>
    /// Energy (RMS) voice activity detector with an adaptive noise floor, attack frames, hysteresis and hangover.
    /// Silence → (loud) Onset → (attackFrames loud) Speech ⇄ Hangover → (hangover silent) SpeechEnded / Rejected.
    /// While <c>gated</c> (the assistant is talking) frames count as silence and don't move the noise floor, unless
    /// barge-in is allowed and the frame is clearly louder than normal speech would need to be.
    /// </summary>
    public sealed class EnergyVad : IVoiceActivityDetector
    {
        readonly VadSettings _s;
        int _onset, _frames, _silent;

        public EnergyVad(VadSettings settings)
        {
            _s = settings != null ? settings : ScriptableObject.CreateInstance<VadSettings>();
            NoiseFloor = _s.initialNoiseFloor;
        }

        public VadState State { get; private set; }
        public float Level { get; private set; }
        public float NoiseFloor { get; private set; }
        public float StartThreshold => Mathf.Max(_s.minStartLevel, NoiseFloor * _s.startRatio);
        public float BargeInThreshold => Mathf.Max(_s.bargeInMinLevel, StartThreshold * _s.bargeInRatio);

        /// <summary>Frames in the current utterance so far (speech + hangover).</summary>
        public int UtteranceFrames => _frames;

        /// <summary>Back to silence; the learned noise floor is kept.</summary>
        public void Reset()
        {
            State = VadState.Silence;
            _onset = _frames = _silent = 0;
        }

        public static float Rms(float[] samples, int offset, int count)
        {
            if (samples == null || count <= 0) return 0f;
            double sum = 0;
            for (var i = offset; i < offset + count; i++) sum += samples[i] * samples[i];
            return (float)System.Math.Sqrt(sum / count);
        }

        public VadEvent Process(float[] samples, int offset, int count, bool gated)
        {
            var rms = Level = Rms(samples, offset, count);
            var start = StartThreshold;
            var heard = gated ? (_s.allowBargeIn && rms >= BargeInThreshold ? rms : 0f) : rms;

            switch (State)
            {
                case VadState.Silence:
                    if (heard >= start)
                    {
                        _onset = 1;
                        State = VadState.Onset;
                        return StartIfReady();
                    }

                    if (!gated) AdaptFloor(rms);
                    return VadEvent.None;

                case VadState.Onset:
                    if (heard < start) { State = VadState.Silence; _onset = 0; return VadEvent.None; }
                    _onset++;
                    return StartIfReady();

                default: // Speech or Hangover
                    _frames++;
                    if (heard >= start * _s.continueRatio)
                    {
                        State = VadState.Speech;
                        _silent = 0;
                    }
                    else
                    {
                        State = VadState.Hangover;
                        _silent++;
                        if (_silent >= _s.Frames(_s.hangoverMs)) return End(_frames - _silent);
                    }

                    return _frames >= _s.Frames(_s.maxUtteranceSeconds * 1000) ? End(_frames - _silent) : VadEvent.None;
            }
        }

        VadEvent StartIfReady()
        {
            if (_onset < _s.attackFrames) return VadEvent.None;
            State = VadState.Speech;
            _frames = _onset;
            _silent = 0;
            return VadEvent.SpeechStarted;
        }

        VadEvent End(int voicedFrames)
        {
            State = VadState.Silence;
            _onset = _frames = _silent = 0;
            return voicedFrames >= _s.Frames(_s.minSpeechMs) ? VadEvent.SpeechEnded : VadEvent.Rejected;
        }

        void AdaptFloor(float rms)
        {
            var rate = rms > NoiseFloor ? _s.floorRiseRate : _s.floorFallRate;
            NoiseFloor = Mathf.Clamp(NoiseFloor + (rms - NoiseFloor) * rate, _s.minNoiseFloor, _s.maxNoiseFloor);
        }
    }
}
