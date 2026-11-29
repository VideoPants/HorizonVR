using System;
using System.Collections.Generic;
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

        [SerializeField, Tooltip("Optional exact spots by object ID or type (CPU -> socket, RAM -> slots). The spot's " +
                                 "position and rotation are used as-is; other objects use the slot row.")]
        List<Fit> fits = new List<Fit>();

        [Serializable]
        public struct Fit
        {
            [Tooltip("Object ID (e.g. PU01_CPU) or object type (e.g. ram)")] public string match;
            public Transform spot;
        }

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

        public IReadOnlyList<Fit> Fits => fits;

        /// <summary>The exact spot for this object (ID match first, then the first free spot for its type).</summary>
        public bool TryGetFit(string objectId, string objectType, Func<Transform, bool> isFree, out Transform spot)
        {
            spot = null;
            foreach (var f in fits)
                if (f.spot != null && f.match == objectId) { spot = f.spot; return true; }
            foreach (var f in fits)
                if (f.spot != null && f.match == objectType && (isFree == null || isFree(f.spot))) { spot = f.spot; return true; }
            return false;
        }

        /// <summary>Adds or replaces the spot for <paramref name="match"/> (editor wiring).</summary>
        public void SetFit(string match, Transform spot)
        {
            fits.RemoveAll(f => f.match == match && (f.spot == null || f.spot == spot || f.spot.name == spot.name));
            fits.Add(new Fit { match = match, spot = spot });
        }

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
