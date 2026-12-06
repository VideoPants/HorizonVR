using System.Collections.Generic;

namespace HorizonVR.Scenarios
{
    /// <summary>Snapshot of where the user is in a procedure, derived from world state.</summary>
    public sealed class StepProgress
    {
        public StepProgress(IReadOnlyList<string> completedIds, StepDefinition current, bool endStateReached)
        {
            CompletedIds = completedIds;
            Current = current;
            EndStateReached = endStateReached;
        }

        public IReadOnlyList<string> CompletedIds { get; }

        /// <summary>First incomplete step whose required steps are complete; null when everything is done.</summary>
        public StepDefinition Current { get; }

        public bool EndStateReached { get; }
        public bool IsComplete => Current == null && EndStateReached;

        public bool IsDone(string stepId)
        {
            foreach (var id in CompletedIds)
                if (id == stepId) return true;
            return false;
        }
    }
}
