using HorizonVR.Core;
using HorizonVR.Interaction;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace HorizonVR.Editor
{
    /// <summary>
    /// Scenario-agnostic helpers for wiring a scene: task objects, grabbables, zones and anchors.
    /// Every call is idempotent (safe to run the setup menu again).
    /// </summary>
    public static class SceneWiringUtility
    {
        public static T Ensure<T>(GameObject go) where T : Component
        {
            var c = go.GetComponent<T>();
            return c != null ? c : Undo.AddComponent<T>(go);
        }

        public static Transform Child(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing != null) return existing;
            var go = new GameObject(name);
            Undo.RegisterCreatedObjectUndo(go, "Create " + name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>World bounds of the meshes under <paramref name="go"/> (zero-size at its position if none).</summary>
        public static Bounds WorldBounds(GameObject go)
        {
            var b = new Bounds(go.transform.position, Vector3.zero);
            var found = false;
            foreach (var r in go.GetComponentsInChildren<Renderer>())
            {
                if (!(r is MeshRenderer || r is SkinnedMeshRenderer) || r.GetComponent<TextMesh>() != null) continue;
                if (found) b.Encapsulate(r.bounds);
                else b = r.bounds;
                found = true;
            }

            return b;
        }

        /// <summary>Box collider around the renderers (assumes no rotation between root and meshes beyond yaw).</summary>
        public static BoxCollider FitBoxCollider(GameObject go, float minHeight = 0f, bool trigger = false)
        {
            var box = Ensure<BoxCollider>(go);
            var b = WorldBounds(go);
            var t = go.transform;
            var size = b.size;
            var center = b.center;
            if (size.y < minHeight)
            {
                center.y += (minHeight - size.y) * 0.5f;
                size.y = minHeight;
            }

            var scale = t.lossyScale;
            box.center = t.InverseTransformPoint(center);
            box.size = new Vector3(size.x / scale.x, size.y / scale.y, size.z / scale.z);
            box.isTrigger = trigger;
            return box;
        }

        public static TaskObject MakeTaskObject(GameObject go, string id, string type, string startZoneId)
        {
            var taskObject = Ensure<TaskObject>(go);
            taskObject.Configure(id, type, startZoneId);
            EditorUtility.SetDirty(taskObject);
            return taskObject;
        }

        /// <summary>Kinematic, gravity-free XRI grab: objects stay where the scenario puts them.</summary>
        public static void MakeGrabbable(GameObject go)
        {
            FitBoxCollider(go, 0.03f);
            var body = Ensure<Rigidbody>(go);
            body.isKinematic = true;
            body.useGravity = false;
            var grab = Ensure<XRGrabInteractable>(go);
            grab.movementType = XRBaseInteractable.MovementType.Instantaneous;
            grab.throwOnDetach = false;
            grab.useDynamicAttach = true;
            Ensure<GrabbableTaskObject>(go);
            EditorUtility.SetDirty(grab);
        }

        public static Zone MakeZone(GameObject go, string id, int priority, bool container, float spacing,
            Transform anchor)
        {
            var zone = Ensure<Zone>(go);
            zone.Configure(id, 0, priority, container, spacing, anchor);
            EditorUtility.SetDirty(zone);
            return zone;
        }

        public static Transform Anchor(Transform zoneRoot, Vector3 worldPosition, string name = "Anchor")
        {
            var anchor = Child(zoneRoot, name);
            anchor.SetPositionAndRotation(worldPosition, Quaternion.Euler(0f, zoneRoot.eulerAngles.y, 0f));
            return anchor;
        }

        public static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = System.IO.Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }
    }
}
