using System.Collections.Generic;

namespace HorizonVR.Actions
{
    public enum ActionSource
    {
        Assistant,
        User,
    }

    /// <summary>One proposed action, from the assistant reply or from the user's own hands.</summary>
    public sealed class ActionRequest
    {
        public ActionRequest(ActionVerb verb, string targetId, string destinationId = null,
            ActionSource source = ActionSource.Assistant)
        {
            Verb = verb;
            TargetId = targetId;
            DestinationId = string.IsNullOrEmpty(destinationId) ? null : destinationId;
            Source = source;
        }

        public ActionVerb Verb { get; }
        public string TargetId { get; }
        public string DestinationId { get; }
        public ActionSource Source { get; }
        public Dictionary<string, string> Parameters { get; } = new Dictionary<string, string>();

        /// <summary>Scene version the proposal was made for; null = do not check staleness.</summary>
        public int? ExpectedSceneVersion { get; set; }

        public override string ToString() =>
            DestinationId == null ? $"{Verb.ToWire()} {TargetId}" : $"{Verb.ToWire()} {TargetId} -> {DestinationId}";
    }
}
