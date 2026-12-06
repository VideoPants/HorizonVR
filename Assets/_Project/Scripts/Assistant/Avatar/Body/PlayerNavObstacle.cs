using UnityEngine;
using UnityEngine.AI;

namespace HorizonVR
{
    /// <summary>
    /// Keeps NavMesh agents (the avatars) from walking through the user: a standard <see cref="NavMeshObstacle"/>
    /// capsule that follows the headset across the floor (agents steer around it; it carves when the user stands still).
    /// Created once at runtime by <see cref="Ensure"/>; lives next to the XR camera, not inside the rig hierarchy.
    /// </summary>
    [RequireComponent(typeof(NavMeshObstacle))]
    public sealed class PlayerNavObstacle : MonoBehaviour
    {
        [SerializeField] float radius = 0.35f;
        [SerializeField] float height = 1.8f;

        Transform _head;
        NavMeshObstacle _obstacle;

        public static PlayerNavObstacle Ensure()
        {
            var existing = FindAnyObjectByType<PlayerNavObstacle>();
            if (existing != null) return existing;
            var go = new GameObject("PlayerNavObstacle");
            go.AddComponent<NavMeshObstacle>();
            return go.AddComponent<PlayerNavObstacle>();
        }

        void Awake()
        {
            _obstacle = GetComponent<NavMeshObstacle>();
            _obstacle.shape = NavMeshObstacleShape.Capsule;
            _obstacle.radius = radius;
            _obstacle.height = height;
            _obstacle.center = new Vector3(0f, height * 0.5f, 0f);
            _obstacle.carving = true;
            _obstacle.carveOnlyStationary = true; // re-carve only when the user stops moving (cheap on Quest)
            _obstacle.carvingMoveThreshold = 0.1f;
            _obstacle.carvingTimeToStationary = 0.3f;
        }

        void LateUpdate()
        {
            if (_head == null) _head = Camera.main != null ? Camera.main.transform : null;
            if (_head == null) return;
            var p = _head.position;
            var floor = Physics.Raycast(p, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : p.y - 1.6f;
            transform.position = new Vector3(p.x, floor, p.z);
        }
    }
}
