using HorizonVR.Core;

namespace HorizonVR.Actions
{
    /// <summary>Moves the target into an available zone or container.</summary>
    public sealed class MoveCommand : CommandBase
    {
        public override ActionVerb Verb => ActionVerb.Move;
        protected override DestinationRule Destination => DestinationRule.Zone;

        public override void Execute(ActionRequest request, WorldModel world)
        {
            world.SetFlag(request.TargetId, ObjectFlags.Held, false);
            world.Move(request.TargetId, request.DestinationId);
        }
    }
}
