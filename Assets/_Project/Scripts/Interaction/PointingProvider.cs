using HorizonVR.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace HorizonVR.Interaction
{
    /// <summary>
    /// Condition M input: the task object the controller is pointing at. Works with any XRI interactor
    /// (near-far, ray, simulated ray): uses what it hovers, then the ray hit for non-interactable objects.
    /// </summary>
    public sealed class PointingProvider : MonoBehaviour
    {
        [SerializeField, Tooltip("e.g. the right hand NearFarInteractor of the XR Origin")]
        XRBaseInteractor interactor;

        public string PointedObjectId
        {
            get
            {
                if (interactor == null) return null;
                foreach (var hovered in interactor.interactablesHovered)
                {
                    var id = IdOf(hovered.transform);
                    if (id != null) return id;
                }

                if (interactor is XRRayInteractor ray && ray.TryGetCurrent3DRaycastHit(out var hit))
                    return IdOf(hit.transform);
                return null;
            }
        }

        public void SetInteractor(XRBaseInteractor value) => interactor = value;

        static string IdOf(Transform t)
        {
            var taskObject = t != null ? t.GetComponentInParent<TaskObject>() : null;
            return taskObject != null ? taskObject.Id : null;
        }
    }
}
