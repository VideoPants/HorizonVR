namespace HorizonVR.Speech
{
    public enum VadState { Silence, Onset, Speech, Hangover }

    public enum VadEvent
    {
        None,
        /// <summary>Enough loud frames in a row: the user started talking.</summary>
        SpeechStarted,
        /// <summary>Silence for the hangover time after a long-enough utterance: send it.</summary>
        SpeechEnded,
        /// <summary>The sound stopped before it was long enough to be speech (cough, click, door).</summary>
        Rejected,
    }

    /// <summary>
    /// Frame-by-frame voice activity detection. Swap the implementation (energy, WebRTC, Silero…) without touching
    /// capture, gating or the assistant. <paramref name="gated"/> = the assistant itself is talking (half duplex).
    /// </summary>
    public interface IVoiceActivityDetector
    {
        VadState State { get; }

        /// <summary>RMS of the last frame (0..1).</summary>
        float Level { get; }

        /// <summary>The current noise-floor estimate (RMS).</summary>
        float NoiseFloor { get; }

        /// <summary>Level a frame needs to count as speech right now.</summary>
        float StartThreshold { get; }

        VadEvent Process(float[] samples, int offset, int count, bool gated);

        /// <summary>Back to silence (drop a half-heard utterance); keeps what was learned about the room.</summary>
        void Reset();
    }
}
