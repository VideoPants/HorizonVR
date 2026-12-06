using System;
using UnityEngine;

namespace HorizonVR.Scenarios
{
    public enum EffectSubject
    {
        Target,
        Destination,
    }

    /// <summary>Scenario effect of an accepted action, e.g. "move a vegetable to the sink → it is rinsed".</summary>
    [Serializable]
    public sealed class ActionEffect
    {
        public ActionPattern pattern = new ActionPattern();
        public EffectSubject subject;

        [Tooltip("Flag set on the subject")]
        public string flag;

        public static ActionEffect SetFlag(ActionPattern pattern, EffectSubject subject, string flag) =>
            new ActionEffect { pattern = pattern, subject = subject, flag = flag };
    }
}
