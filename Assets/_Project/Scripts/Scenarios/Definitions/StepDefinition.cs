using System.Collections.Generic;
using UnityEngine;

namespace HorizonVR.Scenarios
{
    /// <summary>One procedure step: what to say, what must be done first, and when it counts as done.</summary>
    [CreateAssetMenu(menuName = "HorizonVR/Step", fileName = "Step")]
    public sealed class StepDefinition : ScriptableObject
    {
        public string id;
        public string title;

        [TextArea] public string instruction;
        [TextArea] public string hint;

        [Tooltip("Steps that must be complete before this one (ordering constraints)")]
        public List<string> requiresStepIds = new List<string>();

        [Tooltip("All must hold for the step to be complete. A step with no conditions never completes.")]
        public List<StepCondition> completeWhen = new List<StepCondition>();

        [Tooltip("Actions that belong to this step (blocked until the required steps are complete)")]
        public List<ActionGate> gates = new List<ActionGate>();

        [Tooltip("Objects to highlight when this step becomes current")]
        public List<string> focusObjectIds = new List<string>();

        [Tooltip("What the avatar demonstrates when the user is stuck")]
        public ActionPattern demonstration = new ActionPattern();

        public static StepDefinition Create(string stepId, string stepInstruction, params string[] requires)
        {
            var step = CreateInstance<StepDefinition>();
            step.id = stepId;
            step.name = stepId;
            step.title = stepId;
            step.instruction = stepInstruction;
            step.requiresStepIds.AddRange(requires);
            return step;
        }
    }
}
