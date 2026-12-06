using HorizonVR.Core;

namespace HorizonVR.Actions
{
    /// <summary>Brings the target into focus for a closer look.</summary>
    public sealed class InspectCommand : CommandBase
    {
        public override ActionVerb Verb => ActionVerb.Inspect;

        public override void Execute(ActionRequest request, WorldModel world)
        {
            world.SetFlag(request.TargetId, ObjectFlags.Inspected);
        }
    }
}
