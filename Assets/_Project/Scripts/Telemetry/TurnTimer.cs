using System.Collections.Generic;
using System.Diagnostics;

namespace HorizonVR.Telemetry
{
    /// <summary>Wall-clock stage timings for one assistant turn (stt, llm, validate, tts, total).</summary>
    public sealed class TurnTimer
    {
        readonly Stopwatch _total = Stopwatch.StartNew();
        readonly Stopwatch _stage = new Stopwatch();
        readonly Dictionary<string, double> _ms = new Dictionary<string, double>();

        public IReadOnlyDictionary<string, double> Stages => _ms;
        public double TotalMs => _total.Elapsed.TotalMilliseconds;

        public void Begin() => _stage.Restart();

        /// <summary>Ends the current stage and stores its duration under "<paramref name="stage"/>_ms".</summary>
        public double End(string stage)
        {
            _stage.Stop();
            var ms = _stage.Elapsed.TotalMilliseconds;
            _ms[stage + "_ms"] = System.Math.Round(ms, 1);
            return ms;
        }

        /// <summary>Freezes the total (e.g. when the avatar starts speaking).</summary>
        public void Finish(string label = "total")
        {
            _total.Stop();
            _ms[label + "_ms"] = System.Math.Round(TotalMs, 1);
        }
    }
}
