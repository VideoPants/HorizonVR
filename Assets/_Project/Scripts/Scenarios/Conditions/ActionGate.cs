using System;
using HorizonVR.Actions;
using UnityEngine;

namespace HorizonVR.Scenarios
{
    /// <summary>
    /// "This kind of action belongs to this step": blocked with <see cref="ValidationReason.WrongStep"/> until the
    /// step's required steps are done, and with <see cref="ValidationReason.PreconditionFailed"/> when the target
    /// lacks <see cref="requiredTargetFlag"/> (e.g. only rinsed vegetables go into the bowl).
    /// </summary>
    [Serializable]
    public sealed class ActionGate
    {
        public ActionPattern pattern = new ActionPattern();

        [Tooltip("Optional: the target must have this flag, e.g. rinsed")]
        public string requiredTargetFlag;

        [Tooltip("What the avatar says when the flag is missing")]
        public string failMessage;

        public static ActionGate For(ActionPattern pattern, string requiredFlag = null, string message = null) =>
            new ActionGate { pattern = pattern, requiredTargetFlag = requiredFlag, failMessage = message };
    }
}
