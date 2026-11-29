using System.Collections.Generic;
using UnityEngine;

namespace HorizonVR.Core
{
    /// <summary>
    /// Builds the <see cref="WorldModel"/> from TaskObject/Zone components in the loaded scenes and keeps the
    /// GameObjects in sync with it (objects snap to their zone when the model moves them).
    /// </summary>
    public sealed class SceneRegistry : MonoBehaviour
    {
        readonly Dictionary<string, TaskObject> _objects = new Dictionary<string, TaskObject>();
        readonly Dictionary<string, Zone> _zones = new Dictionary<string, Zone>();
        readonly Dictionary<string, Transform> _homeParents = new Dictionary<string, Transform>();
        readonly Dictionary<string, SettledPose> _settled = new Dictionary<string, SettledPose>();
        readonly Dictionary<string, Placement> _placed = new Dictionary<string, Placement>();

        /// <summary>Where Snap put an object (logical, so a spot stays taken while an avatar is still carrying it there).</summary>
        struct Placement
        {
            public string Zone;
            public Transform Spot;
            public int Slot;
        }

        /// <summary>Where an object last legitimately rested (start pose or last snap).</summary>
        struct SettledPose
        {
            public Transform Parent;
            public Vector3 LocalPosition;
            public Quaternion LocalRotation;

            public Quaternion WorldRotation => Parent != null ? Parent.rotation * LocalRotation : LocalRotation;

            public static SettledPose Of(Transform t) =>
                new SettledPose { Parent = t.parent, LocalPosition = t.localPosition, LocalRotation = t.localRotation };
        }

        [SerializeField, Tooltip("Only collect TaskObjects/Zones from this GameObject's scene (one scenario per scene).")]
        bool ownSceneOnly = true;

        public WorldModel World { get; private set; } = new WorldModel();

        /// <summary>Raised with the new model after <see cref="Rebuild"/> (listeners re-subscribe to it).</summary>
        public event System.Action<WorldModel> Rebuilt;

        public void Rebuild()
        {
            if (World != null) World.Changed -= OnWorldChanged;
            World = new WorldModel();
            _objects.Clear();
            _zones.Clear();
            _homeParents.Clear();
            _settled.Clear();
            _placed.Clear();

            foreach (var zone in FindObjectsByType<Zone>(FindObjectsInactive.Exclude))
            {
                if (!InScope(zone)) continue;
                _zones[zone.Id] = zone;
                World.AddZone(zone.Id, zone.Capacity);
            }

            foreach (var taskObject in FindObjectsByType<TaskObject>(FindObjectsInactive.Exclude))
            {
                if (!InScope(taskObject)) continue;
                _objects[taskObject.Id] = taskObject;
                _homeParents[taskObject.Id] = taskObject.transform.parent;
                _settled[taskObject.Id] = SettledPose.Of(taskObject.transform);
                var record = World.AddObject(taskObject.Id, taskObject.ObjectType, taskObject.ResolveStartZone());
                foreach (var flag in taskObject.StartFlags) World.SetFlag(record.Id, flag);
            }

            World.Changed += OnWorldChanged;
            Rebuilt?.Invoke(World);
        }

        bool InScope(Component c) => !ownSceneOnly || c.gameObject.scene == gameObject.scene;

        public bool TryGetObject(string id, out TaskObject taskObject) => _objects.TryGetValue(id, out taskObject);
        public bool TryGetZone(string id, out Zone zone) => _zones.TryGetValue(id, out zone);

        /// <summary>Returns an object to where it last rested (after a refused or pointless drop).</summary>
        public void Restore(string objectId)
        {
            if (!_objects.TryGetValue(objectId, out var taskObject) || !_settled.TryGetValue(objectId, out var pose))
                return;
            var t = taskObject.transform;
            t.SetParent(pose.Parent, false);
            t.localPosition = pose.LocalPosition;
            t.localRotation = pose.LocalRotation;
            StopBody(t);
        }

        /// <summary>Places the object in a free slot of the zone the model says it is in.</summary>
        public void Snap(string objectId)
        {
            var location = World.LocationOf(objectId);
            if (location == null || !_objects.TryGetValue(objectId, out var taskObject)) return;
            if (!_zones.TryGetValue(location, out var zone)) return;

            var t = taskObject.transform;
            var uprightRotation = _settled.TryGetValue(objectId, out var pose) ? pose.WorldRotation : t.rotation;
            _homeParents.TryGetValue(objectId, out var home);
            if (zone.TryGetFit(objectId, taskObject.ObjectType, spot => SpotIsFree(zone, spot, objectId), out var fit))
            {
                t.SetParent(zone.ParentContents ? fit : home, true); // fitted parts move with what they sit in
                t.SetPositionAndRotation(fit.position, fit.rotation);
                _placed[objectId] = new Placement { Zone = zone.Id, Spot = fit, Slot = -1 };
            }
            else
            {
                var slot = FreeSlot(zone, objectId);
                t.SetParent(zone.ParentContents ? zone.Anchor : home, true);
                t.SetPositionAndRotation(zone.SlotPosition(slot), uprightRotation);
                _placed[objectId] = new Placement { Zone = zone.Id, Spot = null, Slot = slot };
            }
            _settled[objectId] = SettledPose.Of(t);
            StopBody(t);
        }

        bool SpotIsFree(Zone zone, Transform spot, string objectId)
        {
            foreach (var o in World.Objects)
            {
                if (o.Id == objectId || o.Location != zone.Id || !_objects.TryGetValue(o.Id, out var other)) continue;
                if (PlacedIn(o.Id, zone, out var placed) && placed.Spot == spot) return false;
                if ((other.transform.position - spot.position).sqrMagnitude < 0.0004f) return false;
            }

            return true;
        }

        bool PlacedIn(string objectId, Zone zone, out Placement placed) =>
            _placed.TryGetValue(objectId, out placed) && placed.Zone == zone.Id;

        /// <summary>First slot of the zone that no other object in it is standing on.</summary>
        int FreeSlot(Zone zone, string objectId)
        {
            var half = Mathf.Max(0.01f, Vector3.Distance(zone.SlotPosition(0), zone.SlotPosition(1)) * 0.5f);
            for (var i = 0; ; i++)
            {
                var slot = zone.SlotPosition(i);
                var taken = false;
                foreach (var o in World.Objects)
                {
                    if (o.Id == objectId || o.Location != zone.Id || !_objects.TryGetValue(o.Id, out var other)) continue;
                    if (PlacedIn(o.Id, zone, out var placed) && placed.Slot == i) { taken = true; break; }
                    var offset = other.transform.position - slot;
                    offset.y = 0f;
                    if (offset.magnitude < half) { taken = true; break; }
                }

                if (!taken || i > 32) return i;
            }
        }

        static void StopBody(Transform t)
        {
            if (t.TryGetComponent<Rigidbody>(out var body) && !body.isKinematic)
            {
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
            }
        }

        void OnWorldChanged(WorldChange change)
        {
            if (change.Kind == WorldChangeKind.ObjectMoved) Snap(change.ObjectId);
        }

        void OnDestroy()
        {
            if (World != null) World.Changed -= OnWorldChanged;
        }
    }
}
