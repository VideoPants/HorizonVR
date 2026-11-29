using System.Collections.Generic;

namespace HorizonVR.Interaction
{
    /// <summary>
    /// Recent samples of "which task object is targeted" (pointing or gaze), so a turn can use what the user
    /// pointed at WHILE speaking ("bring that one") even if the controller is lowered before speech-to-text ends.
    /// </summary>
    public sealed class TargetHistory
    {
        readonly struct Sample
        {
            public readonly float Time;
            public readonly string Id;
            public Sample(float time, string id) { Time = time; Id = id; }
        }

        readonly List<Sample> _samples = new List<Sample>();
        readonly float _keepSeconds;

        public TargetHistory(float keepSeconds = 20f) => _keepSeconds = keepSeconds;

        public int Count => _samples.Count;

        /// <summary>Record the current target (null = nothing) at <paramref name="time"/> (seconds, monotonic).</summary>
        public void Record(float time, string id)
        {
            _samples.Add(new Sample(time, id));
            var cutoff = time - _keepSeconds;
            var drop = 0;
            while (drop < _samples.Count && _samples[drop].Time < cutoff) drop++;
            if (drop > 0) _samples.RemoveRange(0, drop);
        }

        /// <summary>
        /// The object targeted longest during [start - lead, end + tail] (ties: the most recent); if nothing was
        /// targeted then, the last object targeted within <paramref name="sticky"/> s before the window (point, then speak).
        /// </summary>
        public string Resolve(float start, float end, float lead = 1f, float tail = 0.3f, float sticky = 4f)
        {
            var from = start - lead;
            var to = end + tail;
            var counts = new Dictionary<string, int>();
            var lastSeen = new Dictionary<string, float>();
            string best = null;
            foreach (var s in _samples)
            {
                if (s.Time < from || s.Time > to || string.IsNullOrEmpty(s.Id)) continue;
                counts.TryGetValue(s.Id, out var n);
                counts[s.Id] = ++n;
                lastSeen[s.Id] = s.Time;
            }

            foreach (var kv in counts)
                if (best == null || kv.Value > counts[best] || (kv.Value == counts[best] && lastSeen[kv.Key] > lastSeen[best]))
                    best = kv.Key;
            if (best != null) return best;

            for (var i = _samples.Count - 1; i >= 0; i--)
            {
                var s = _samples[i];
                if (s.Time > to) continue;
                if (s.Time < from - sticky) break;
                if (!string.IsNullOrEmpty(s.Id)) return s.Id;
            }

            return null;
        }
    }
}
