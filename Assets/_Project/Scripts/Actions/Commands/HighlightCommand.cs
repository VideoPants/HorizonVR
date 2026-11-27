using HorizonVR.Core;

namespace HorizonVR.Actions
{
    /// <summary>Shows the target to the user. Parameter <c>on=false</c> removes the highlight.</summary>
    public sealed class HighlightCommand : CommandBase
    {
        public override ActionVerb Verb => ActionVerb.Highlight;

        public override void Execute(ActionRequest request, WorldModel world)
        {
            var on = !request.Parameters.TryGetValue("on", out var value) || value != "false";
            world.SetFlag(request.TargetId, ObjectFlags.Highlighted, on);
        }
    }
}
