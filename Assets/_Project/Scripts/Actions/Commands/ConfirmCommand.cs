using HorizonVR.Core;

namespace HorizonVR.Actions
{
    /// <summary>Acknowledges a step or result; the world does not change unless a scenario effect says so.</summary>
    public sealed class ConfirmCommand : CommandBase
    {
        public override ActionVerb Verb => ActionVerb.Confirm;

        public override void Execute(ActionRequest request, WorldModel world)
        {
            // Intentionally empty: recipe effects (e.g. 'completed') are applied by the scenario rules.
        }
    }
}
