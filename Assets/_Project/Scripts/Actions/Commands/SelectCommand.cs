using HorizonVR.Core;

namespace HorizonVR.Actions
{
    /// <summary>Marks the target as the current selection (only one at a time).</summary>
    public sealed class SelectCommand : CommandBase
    {
        public override ActionVerb Verb => ActionVerb.Select;

        public override void Execute(ActionRequest request, WorldModel world)
        {
            world.ClearFlagEverywhere(ObjectFlags.Selected);
            world.SetFlag(request.TargetId, ObjectFlags.Selected);
        }
    }
}
