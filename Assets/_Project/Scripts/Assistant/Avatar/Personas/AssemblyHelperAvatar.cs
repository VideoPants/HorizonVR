using HorizonVR.Actions;

namespace HorizonVR
{
    /// <summary>
    /// PC assembly technician persona: demonstrates handling when inspecting a part and nods once a part it carried
    /// is seated ("that's in"), instead of pointing.
    /// </summary>
    public sealed class AssemblyHelperAvatar : AssistantAvatar
    {
        public override AvatarGesture GestureFor(ActionVerb verb) => verb switch
        {
            ActionVerb.Inspect or ActionVerb.Hold or ActionVerb.Rotate => AvatarGesture.Demonstrate,
            ActionVerb.Confirm => AvatarGesture.Nod,
            _ => AvatarGesture.Point,
        };

        protected override AvatarGesture GestureAfterBodyAction(ActionVerb verb) =>
            verb == ActionVerb.Move ? AvatarGesture.Nod : AvatarGesture.None;
    }
}
