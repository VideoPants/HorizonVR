using HorizonVR.Core;

namespace HorizonVR.Actions
{
    /// <summary>Presentation only: the avatar shows the action; the world does not change.</summary>
    public sealed class DemonstrateCommand : CommandBase
    {
        public override ActionVerb Verb => ActionVerb.Demonstrate;

        public override void Execute(ActionRequest request, WorldModel world)
        {
            // Intentionally empty: the avatar/ghost preview reacts to ActionExecutor.Processed.
        }
    }
}
