using HorizonVR.Actions;

namespace HorizonVR
{
    /// <summary>Kitchen chef persona: shows stirring (use) with the work-table demonstration, points at the rest.</summary>
    public sealed class ChefAvatar : AssistantAvatar
    {
        public override AvatarGesture GestureFor(ActionVerb verb) =>
            verb == ActionVerb.Use ? AvatarGesture.Demonstrate : AvatarGesture.Point;
    }
}
