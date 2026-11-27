using System;
using HorizonVR.Actions;
using UnityEngine;

namespace HorizonVR.Scenarios
{
    /// <summary>Matches requests by verb, target and destination. Empty lists/IDs match anything.</summary>
    [Serializable]
    public sealed class ActionPattern
    {
        public ActionVerb verb;

        [Tooltip("Empty = any target")]
        public string[] targetIds = new string[0];

        [Tooltip("Empty = any destination")]
        public string destinationId;

        public static ActionPattern Of(ActionVerb verb, string destination = null, params string[] targets) =>
            new ActionPattern { verb = verb, destinationId = destination, targetIds = targets };

        public bool Matches(ActionRequest request) =>
            request.Verb == verb &&
            (targetIds == null || targetIds.Length == 0 || Array.IndexOf(targetIds, request.TargetId) >= 0) &&
            (string.IsNullOrEmpty(destinationId) || destinationId == request.DestinationId);
    }
}
