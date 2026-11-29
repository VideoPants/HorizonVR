using System.Collections.Generic;
using HorizonVR.Core;
using UnityEngine;

namespace HorizonVR
{
    /// <summary>
    /// Remembers where every task object last rested, so the body layer can show an already-executed move as a
    /// carry: put the object back at its previous pose, then deliver it to the pose the logic gave it.
    /// Read-only towards the logic: it never changes the world model.
    /// </summary>
    public sealed class ObjectPoseTracker
    {
        public readonly struct Placement
        {
            public Placement(Transform parent, Vector3 localPosition, Quaternion localRotation)
            {
                Parent = parent;
                LocalPosition = localPosition;
                LocalRotation = localRotation;
            }

            public Transform Parent { get; }
            public Vector3 LocalPosition { get; }
            public Quaternion LocalRotation { get; }
            public static Placement Of(Transform t) => new Placement(t.parent, t.localPosition, t.localRotation);

            public void ApplyTo(Transform t)
            {
                t.SetParent(Parent, false);
                t.localPosition = LocalPosition;
                t.localRotation = LocalRotation;
            }
        }

        readonly SceneRegistry _registry;
        readonly Dictionary<string, Pose> _rest = new Dictionary<string, Pose>();
        readonly Dictionary<string, (Pose from, Placement to)> _moved = new Dictionary<string, (Pose, Placement)>();

        public ObjectPoseTracker(SceneRegistry registry)
        {
            _registry = registry;
            Refresh();
        }

        public void Refresh()
        {
            _rest.Clear();
            if (_registry == null || _registry.World == null) return;
            foreach (var o in _registry.World.Objects)
                if (_registry.TryGetObject(o.Id, out var t))
                    _rest[o.Id] = new Pose(t.transform.position, t.transform.rotation);
        }

        /// <summary>Call after the registry snapped <paramref name="id"/> into its new zone.</summary>
        public void OnMoved(string id)
        {
            if (!_registry.TryGetObject(id, out var t)) return;
            var from = _rest.TryGetValue(id, out var p) ? p : new Pose(t.transform.position, t.transform.rotation);
            _moved[id] = (from, Placement.Of(t.transform));
            _rest[id] = new Pose(t.transform.position, t.transform.rotation);
        }

        /// <summary>The last move of <paramref name="id"/> (previous world pose and the final placement), once.</summary>
        public bool TakeMove(string id, out Pose from, out Placement to)
        {
            if (_moved.TryGetValue(id, out var m))
            {
                _moved.Remove(id);
                from = m.from;
                to = m.to;
                return true;
            }

            from = default;
            to = default;
            return false;
        }

        public void ForgetMoves() => _moved.Clear();

        public bool TryGetTransform(string id, out Transform t)
        {
            t = null;
            if (_registry == null || !_registry.TryGetObject(id, out var o)) return false;
            t = o.transform;
            return true;
        }

        public Vector3? ZonePoint(string zoneId) =>
            _registry != null && zoneId != null && _registry.TryGetZone(zoneId, out var z) ? z.Anchor.position : (Vector3?)null;
    }
}
