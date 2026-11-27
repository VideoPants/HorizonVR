using HorizonVR.Core;
using UnityEngine;

namespace HorizonVR.Interaction
{
    /// <summary>Condition M input: the task object straight ahead of the headset (head direction, not eye tracking).</summary>
    public sealed class GazeProvider : MonoBehaviour
    {
        [SerializeField, Tooltip("Headset camera. Empty = Camera.main")]
        Transform head;

        [SerializeField] float maxDistance = 4f;

        public string GazedObjectId
        {
            get
            {
                var origin = head != null ? head : Camera.main != null ? Camera.main.transform : null;
                if (origin == null) return null;
                if (!Physics.Raycast(origin.position, origin.forward, out var hit, maxDistance)) return null;
                var taskObject = hit.collider.GetComponentInParent<TaskObject>();
                return taskObject != null ? taskObject.Id : null;
            }
        }
    }
}
