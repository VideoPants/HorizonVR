using HorizonVR.Actions;
using UnityEngine;

namespace HorizonVR
{
    /// <summary>Optional avatar body layer (walk, reach, carry). The face/gesture controller defers to it while busy.</summary>
    public interface IAvatarBody
    {
        bool IsBusy { get; }

        /// <summary>Where the head should look while acting (null = default, the user).</summary>
        Vector3? LookPoint { get; }
    }

    /// <summary>Optional: told when the body layer has finished acting on an object (for a persona's flourish).</summary>
    public interface IAvatarBodyListener
    {
        void OnBodyActionDone(ActionVerb verb, Transform target);
    }
}
