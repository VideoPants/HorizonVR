using System.Collections.Generic;

namespace HorizonVR.Assistant
{
    /// <summary>
    /// Hands-free mode hears everything: empty transcripts, one-word fragments and the stock phrases speech-to-text
    /// invents for noise ("Thank you.", "you") are not requests, so they are dropped silently instead of answered.
    /// </summary>
    public static class TranscriptFilter
    {
        static readonly HashSet<string> Hallucinations = new HashSet<string>
        {
            "you", "thank you", "thanks", "thank you very much", "thanks for watching", "thank you for watching",
            "bye", "okay", "ok", "hmm", "uh", "um", "so", "the", "a", "oh", "ah", "yeah", "music", "silence",
        };

        public static bool IsNoise(string transcript)
        {
            if (string.IsNullOrWhiteSpace(transcript)) return true;
            var t = Normalize(transcript);
            return t.Length < 2 || Hallucinations.Contains(t);
        }

        static string Normalize(string s)
        {
            var chars = new List<char>(s.Length);
            foreach (var c in s.ToLowerInvariant())
                if (char.IsLetterOrDigit(c) || c == ' ' || c == '\'') chars.Add(c);
            return string.Join(" ", new string(chars.ToArray()).Split(new[] { ' ' }, System.StringSplitOptions.RemoveEmptyEntries));
        }
    }
}
