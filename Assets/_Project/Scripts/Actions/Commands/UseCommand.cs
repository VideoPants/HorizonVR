using HorizonVR.Core;

namespace HorizonVR.Actions
{
    /// <summary>Applies the target tool to the destination (e.g. spoon to bowl = combine). Effects come from the scenario.</summary>
    public sealed class UseCommand : CommandBase
    {
        public override ActionVerb Verb => ActionVerb.Use;
        protected override DestinationRule Destination => DestinationRule.ObjectOrZone;

        public override void Execute(ActionRequest request, WorldModel world)
        {
            // Generic part has no effect; the scenario's action effects decide what 'use' changes.
        }
    }
}
