using HorizonVR.Core;

namespace HorizonVR.Actions
{
    /// <summary>The target is now in hand (only one object at a time).</summary>
    public sealed class HoldCommand : CommandBase
    {
        public override ActionVerb Verb => ActionVerb.Hold;

        public override void Execute(ActionRequest request, WorldModel world)
        {
            world.ClearFlagEverywhere(ObjectFlags.Held);
            world.SetFlag(request.TargetId, ObjectFlags.Held);
        }
    }
}
