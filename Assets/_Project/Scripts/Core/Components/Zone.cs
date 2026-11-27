using UnityEngine;

namespace HorizonVR.Core
{
    /// <summary>A destination: a surface, the sink or a container (a bowl can be a TaskObject and a Zone).</summary>
    [DisallowMultipleComponent]
    public sealed class Zone : MonoBehaviour
    {
        [SerializeField, Tooltip("Stable ID, e.g. KZ01_PreparationArea. Empty = GameObject name.")]
        string id;

        [SerializeField, Min(0), Tooltip("0 = unlimited")]
        int capacity;

        [SerializeField, Tooltip("Where placed objects snap to. Empty = this transform.")]
        Transform anchor;

        [SerializeField, Tooltip("Spacing between objects placed in this zone (metres).")]
        float slotSpacing = 0.12f;

        [SerializeField, Tooltip("When zones overlap (bowl on board on table), the higher priority wins a drop.")]
        int priority;

        [SerializeField, Tooltip("Placed objects become children of the anchor and move with it (containers).")]
        bool parentContents;

        public string Id
        {
            get
            {
                if (!string.IsNullOrEmpty(id)) return id;
                var taskObject = GetComponent<TaskObject>();
                return taskObject != null ? taskObject.Id : name;
            }
        }

        public int Capacity => capacity;
        public int Priority => priority;
        public bool ParentContents => parentContents;
        public Transform Anchor => anchor != null ? anchor : transform;

        /// <summary>World position for the n-th object in the zone (simple row layout).</summary>
        public Vector3 SlotPosition(int index) => Anchor.position + Anchor.right * (index * slotSpacing);

        public void Configure(string zoneId, int zoneCapacity = 0, int dropPriority = 0, bool isContainer = false,
            float spacing = 0.12f, Transform snapAnchor = null)
        {
            id = zoneId;
            capacity = zoneCapacity;
            priority = dropPriority;
            parentContents = isContainer;
            slotSpacing = spacing;
            anchor = snapAnchor;
        }
    }
}
