using System.Collections.Generic;
using HorizonVR.Actions;
using HorizonVR.Backend.Contracts;
using HorizonVR.Core;
using HorizonVR.Scenarios;

namespace HorizonVR.Assistant
{
    /// <summary>What Unity made of one reply: validator outcomes, what to say, what is cued.</summary>
    public sealed class AppliedReply
    {
        public readonly List<ActionOutcomeRecord> Outcomes = new List<ActionOutcomeRecord>();
        public readonly List<string> CuedIds = new List<string>();
        public readonly List<string> Proposals = new List<string>();
        public string Speech;
        public bool AnyRejected;
    }

    /// <summary>
    /// Runs a reply's proposed actions through the scenario's validator/executor (never directly) and shows its
    /// highlight cues. Cues only tint objects that exist in the world; they are cleared on the next reply.
    /// </summary>
    public sealed class ReplyApplier
    {
        readonly ScenarioRuntime _runtime;
        readonly HashSet<string> _cued = new HashSet<string>();

        public ReplyApplier(ScenarioRuntime runtime) => _runtime = runtime;

        public AppliedReply Apply(AssistantReply reply)
        {
            ClearCues();
            var applied = new AppliedReply();
            var world = _runtime.World;
            var requests = new List<ActionRequest>();
            if (reply.Kind == ReplyKind.Action || reply.Kind == ReplyKind.Guidance)
                foreach (var element in reply.Actions ?? new List<ActionElement>())
                {
                    var request = ContractMapper.ToRequest(element);
                    applied.Proposals.Add(request != null ? request.ToString() : $"unknown {element?.Action}");
                    if (request != null) requests.Add(request);
                }

            if (requests.Count > 0)
                applied.Outcomes.AddRange(_runtime.Executor.ExecuteReply(requests, (int)reply.SceneVersion, world));
            foreach (var o in applied.Outcomes) applied.AnyRejected |= !o.Accepted;

            if (!applied.AnyRejected)
                foreach (var id in reply.HighlightIds ?? new List<string>())
                    if (world.HasObject(id) && !world.HasFlag(id, ObjectFlags.Highlighted))
                    {
                        world.SetFlag(id, ObjectFlags.Highlighted);
                        _cued.Add(id);
                        applied.CuedIds.Add(id);
                    }

            applied.Speech = ChooseSpeech(reply, applied);
            return applied;
        }

        /// <summary>Removes this applier's cue tints (never the step-focus highlights it did not set).</summary>
        public void ClearCues()
        {
            var world = _runtime.World;
            foreach (var id in _cued)
                if (world != null && world.HasObject(id)) world.SetFlag(id, ObjectFlags.Highlighted, false);
            _cued.Clear();
        }

        static string ChooseSpeech(AssistantReply reply, AppliedReply applied)
        {
            foreach (var o in applied.Outcomes)
                if (!o.Accepted)
                    return string.IsNullOrEmpty(o.Result.Message) ? "I can't do that right now." : o.Result.Message;
            if (!string.IsNullOrEmpty(reply.Speech)) return reply.Speech;
            if (reply.Clarification != null) return reply.Clarification.Question;
            return reply.Kind == ReplyKind.Error ? "Something went wrong. You can keep going by hand." : "Done.";
        }
    }
}
