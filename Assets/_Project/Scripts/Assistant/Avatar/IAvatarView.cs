using UnityEngine;

namespace HorizonVR
{
    /// <summary>What the assistant turn needs from any avatar (FabRobot, Rocketbox chef, ...).</summary>
    public interface IAvatarView
    {
        void SetState(AvatarState state, string guidanceMessage = null, Transform lookAt = null, Transform pointAt = null);
    }

    public enum AvatarGesture
    {
        None,
        Point,
        Demonstrate,
        Nod,
        Shrug,
    }

    /// <summary>Optional: avatars with body gestures (reply.gesture, refusals).</summary>
    public interface IAvatarGestures
    {
        void PlayGesture(AvatarGesture gesture, Transform target = null);
    }
}
