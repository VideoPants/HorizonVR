using System;
using System.Collections.Generic;

namespace HorizonVR.Telemetry
{
    /// <summary>One assistant turn as logged to /v1/telemetry/events (type "assistant_turn"). Minimal data, NFR7.</summary>
    public sealed class TurnRecord
    {
        public const string EventType = "assistant_turn";

        public Guid RequestId = Guid.NewGuid();
        public string InputMode; // "speech" | "text"
        public string Condition;
        public string Transcript;
        public string ReplyKind;
        public string Speech;
        public string Error;
        public string Profile;
        public string Model;
        public string StepBefore;
        public string StepAfter;
        public string PointedId; // what the controller pointed at during the utterance (condition M)
        public string GazedId;
        public double? BackendLatencyMs;
        public readonly List<string> Proposals = new List<string>();
        public readonly List<string> Outcomes = new List<string>();
        public readonly TurnTimer Timer = new TurnTimer();

        public Dictionary<string, object> ToPayload() => new Dictionary<string, object>
        {
            ["input_mode"] = InputMode,
            ["condition"] = Condition,
            ["transcript"] = Transcript,
            ["reply_kind"] = ReplyKind,
            ["speech"] = Speech,
            ["error"] = Error,
            ["profile"] = Profile,
            ["model"] = Model,
            ["step_before"] = StepBefore,
            ["step_after"] = StepAfter,
            ["pointed_id"] = PointedId,
            ["gazed_id"] = GazedId,
            ["backend_latency_ms"] = BackendLatencyMs,
            ["proposals"] = Proposals,
            ["outcomes"] = Outcomes,
            ["timings"] = new Dictionary<string, double>(Timer.Stages),
        };

        public string Summary()
        {
            var parts = new List<string>();
            foreach (var kv in Timer.Stages) parts.Add($"{kv.Key.Replace("_ms", "")} {kv.Value:0} ms");
            return $"[{InputMode}] \"{Transcript}\" {(PointedId != null ? $" (pointing {PointedId})" : "")} -> {ReplyKind}: {string.Join(", ", parts)}";
        }
    }
}
