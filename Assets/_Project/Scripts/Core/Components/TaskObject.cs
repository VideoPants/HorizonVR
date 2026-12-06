using UnityEngine;

namespace HorizonVR.Core
{
    /// <summary>Marks a GameObject as a task object with a stable ID (defaults to the GameObject name).</summary>
    [DisallowMultipleComponent]
    public sealed class TaskObject : MonoBehaviour
    {
        [SerializeField, Tooltip("Stable scene ID, e.g. KT01_Tomato. Empty = GameObject name.")]
        string id;

        [SerializeField, Tooltip("Kind used by the action catalogue, e.g. vegetable, bowl, spoon.")]
        string objectType = "item";

        [SerializeField, Tooltip("Zone the object starts in. Empty = nearest parent Zone.")]
        string startZoneId;

        [SerializeField] string[] startFlags = new string[0];

        public string Id => string.IsNullOrEmpty(id) ? name : id;
        public string ObjectType => objectType;
        public string[] StartFlags => startFlags;

        public string ResolveStartZone()
        {
            if (!string.IsNullOrEmpty(startZoneId)) return startZoneId;
            var parentZone = transform.parent != null ? transform.parent.GetComponentInParent<Zone>() : null;
            return parentZone != null ? parentZone.Id : null;
        }

        public void Configure(string objectId, string type, string zoneId = null)
        {
            id = objectId;
            objectType = type;
            startZoneId = zoneId;
        }
    }
}
