namespace HorizonVR.Speech
{
    /// <summary>
    /// Half duplex: the mic is ignored while the assistant is speaking (or thinking) and for a short tail after, so
    /// the avatar's own TTS — and its echo in the room — never becomes the user's next turn.
    /// </summary>
    public sealed class HalfDuplexGate
    {
        readonly double _tail;
        double _lastActive = double.NegativeInfinity;

        public HalfDuplexGate(float tailSeconds) => _tail = tailSeconds < 0 ? 0 : tailSeconds;

        /// <summary>Call every frame; returns whether the mic is gated now.</summary>
        public bool Update(bool assistantActive, double now)
        {
            if (assistantActive) _lastActive = now;
            return IsGated(now);
        }

        public bool IsGated(double now) => now - _lastActive <= _tail;

        public void Clear() => _lastActive = double.NegativeInfinity;
    }
}
