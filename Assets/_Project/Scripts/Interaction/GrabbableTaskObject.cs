using HorizonVR.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace HorizonVR.Interaction
{
    /// <summary>XRI glue: grabbing reports a hold, releasing reports a drop into the zone under the object.</summary>
    [RequireComponent(typeof(TaskObject), typeof(XRGrabInteractable))]
    public sealed class GrabbableTaskObject : MonoBehaviour
    {
        [SerializeField, Tooltip("Search radius for a zone when released (metres)")]
        float dropRadius = 0.2f;

        TaskObject _taskObject;
        XRGrabInteractable _grab;

        void Awake()
        {
            _taskObject = GetComponent<TaskObject>();
            _grab = GetComponent<XRGrabInteractable>();
        }

        void OnEnable()
        {
            _grab.selectEntered.AddListener(OnGrabbed);
            _grab.selectExited.AddListener(OnReleased);
        }

        void OnDisable()
        {
            _grab.selectEntered.RemoveListener(OnGrabbed);
            _grab.selectExited.RemoveListener(OnReleased);
        }

        void OnGrabbed(SelectEnterEventArgs args) => UserInteractionEvents.RaiseGrab(_taskObject.Id);

        void OnReleased(SelectExitEventArgs args)
        {
            if (args.isCanceled) return;
            var zone = ZoneFinder.FindAt(transform.position, dropRadius, transform);
            UserInteractionEvents.RaiseDrop(_taskObject.Id, zone != null ? zone.Id : null);
        }
    }
}
