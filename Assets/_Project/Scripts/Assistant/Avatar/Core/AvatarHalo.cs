using UnityEngine;

namespace HorizonVR
{
    /// <summary>
    /// Status halo floating above an assistant's head (the robot look). Follows the head, spins faster while
    /// listening or thinking, takes the state's colour, and pulses with the voice: a robot has no mouth, so this is
    /// how the user sees it talking. Visual only; it reads the avatar's state and never changes it.
    /// </summary>
    [RequireComponent(typeof(AssistantAvatar))]
    public sealed class AvatarHalo : MonoBehaviour
    {
        public const string RingName = "StatusHaloRing";
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] Transform ring;
        [SerializeField] float heightAboveHead = 0.22f;
        [SerializeField] Color idle = new Color(0.17f, 0.89f, 1f);
        [SerializeField] Color listening = new Color(0.3f, 0.72f, 1f);
        [SerializeField] Color thinking = new Color(0.62f, 0.48f, 1f);
        [SerializeField] Color talking = new Color(0.22f, 0.91f, 0.6f);
        [SerializeField] Color clarifying = new Color(1f, 0.72f, 0.22f);
        [SerializeField] Color rejected = new Color(0.95f, 0.29f, 0.34f);

        AssistantAvatar _avatar;
        Transform _head;
        Renderer[] _segments;
        MaterialPropertyBlock _block;
        Color _color;

        /// <summary>Brightness multiplier: 1 at rest, above 1 while the voice is playing.</summary>
        public float Glow { get; private set; } = 1f;
        public Transform Ring => ring;

        void Awake()
        {
            _avatar = GetComponent<AssistantAvatar>();
            var animator = GetComponent<Animator>();
            _head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            if (ring == null) ring = transform.Find(RingName);
            _segments = ring != null ? ring.GetComponentsInChildren<Renderer>(true) : new Renderer[0];
            _block = new MaterialPropertyBlock();
            _color = idle;
        }

        void LateUpdate()
        {
            if (ring == null) return;
            if (_head != null) ring.position = _head.position + Vector3.up * heightAboveHead; // walks and bends with it

            var dt = Time.deltaTime;
            var state = _avatar.CurrentState;
            var speaking = _avatar.IsSpeaking;
            var spin = state == AvatarState.Thinking || state == AvatarState.Clarifying ? 150f
                : state == AvatarState.Listening ? 80f : 26f;
            ring.Rotate(0f, spin * dt, 0f, Space.World);

            var target = speaking ? talking
                : state == AvatarState.Listening ? listening
                : state == AvatarState.Thinking ? thinking
                : state == AvatarState.Clarifying ? clarifying
                : state == AvatarState.Rejected ? rejected
                : idle;
            _color = Color.Lerp(_color, target, dt * 6f);
            var glow = speaking ? 1.25f + 0.6f * Mathf.Abs(Mathf.Sin(Time.time * 9f)) : 1f;
            Glow = Mathf.Lerp(Glow, glow, dt * 12f);

            _block.SetColor(BaseColorId, _color);
            _block.SetColor(EmissionId, _color * (1.5f * Glow));
            foreach (var r in _segments)
                if (r != null) r.SetPropertyBlock(_block);
        }

        /// <summary>
        /// Editor/build helper: a ring of glowing segments above <paramref name="head"/> (or 1.8 m when there is
        /// none), parented to <paramref name="root"/>. No colliders, so it never blocks hands or the NavMesh.
        /// </summary>
        public static Transform BuildRing(Transform root, Transform head, Material material, float heightAboveHead = 0.22f,
            int segments = 12, float radius = 0.16f)
        {
            var existing = root.Find(RingName);
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            var ringGo = new GameObject(RingName);
            var ring = ringGo.transform;
            ring.SetParent(root, false);
            var top = head != null ? head.position : root.position + Vector3.up * 1.6f;
            ring.position = top + Vector3.up * heightAboveHead;

            var length = 2f * Mathf.PI * radius / segments * 0.75f; // small gaps between segments
            for (var i = 0; i < segments; i++)
            {
                var seg = GameObject.CreatePrimitive(PrimitiveType.Cube);
                seg.name = $"HaloSeg_{i}";
                Object.DestroyImmediate(seg.GetComponent<Collider>());
                var angle = i * 360f / segments;
                var t = seg.transform;
                t.SetParent(ring, false);
                t.localRotation = Quaternion.Euler(0f, angle, 0f);
                t.localPosition = t.localRotation * new Vector3(0f, 0f, radius);
                t.localRotation *= Quaternion.Euler(0f, 90f, 0f); // lie along the circle
                t.localScale = new Vector3(0.011f, 0.011f, length);
                var r = seg.GetComponent<MeshRenderer>();
                r.sharedMaterial = material;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
            }

            return ring;
        }
    }
}
