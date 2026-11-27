using HorizonVR.Speech;
using UnityEngine;

namespace HorizonVR
{
    /// <summary>
    /// Rocketbox chef: idle/listen/think/talk animation states, one-shot gestures (point, demonstrate, nod, shrug),
    /// head look-at the user and right-hand IK towards a pointed object. Talking follows the voice playback.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public sealed class ChefAvatarController : MonoBehaviour, IAvatarView, IAvatarGestures
    {
        static readonly int StateId = Animator.StringToHash("State");

        [SerializeField] SpeechPlayer voice;
        [SerializeField, Tooltip("Empty = main camera (the user's head)")] Transform lookTarget;
        [SerializeField, Range(0f, 1f)] float lookWeight = 0.85f;
        [SerializeField, Range(0.5f, 5f)] float pointSeconds = 2.5f;

        Animator _animator;
        AvatarState _state = AvatarState.Idle;
        Transform _pointAt;
        float _pointUntil, _pointWeight;
        bool _wasSpeaking;

        public AvatarState CurrentState => _state;
        public SpeechPlayer Voice => voice;
        public bool IsSpeaking => voice != null && voice.IsPlaying;

        void Awake()
        {
            _animator = GetComponent<Animator>();
            if (voice == null) voice = GetComponentInChildren<SpeechPlayer>();
        }

        public void SetState(AvatarState state, string guidanceMessage = null, Transform lookAt = null,
            Transform pointAt = null)
        {
            _state = state;
            if (pointAt != null) PlayGesture(AvatarGesture.Point, pointAt);
        }

        public void PlayGesture(AvatarGesture gesture, Transform target = null)
        {
            if (gesture == AvatarGesture.None || _animator == null) return;
            _animator.SetTrigger(gesture.ToString());
            if (target == null) return;
            _pointAt = target;
            _pointUntil = Time.time + pointSeconds;
        }

        void Update()
        {
            var speaking = IsSpeaking;
            if (_wasSpeaking && !speaking && _state != AvatarState.Listening && _state != AvatarState.Thinking)
                _state = AvatarState.Idle; // finished the reply
            _wasSpeaking = speaking;
            var anim = speaking ? 3 : _state == AvatarState.Listening ? 1 : _state == AvatarState.Thinking ? 2 : 0;
            _animator.SetInteger(StateId, anim);
            var pointing = _pointAt != null && Time.time < _pointUntil;
            _pointWeight = Mathf.MoveTowards(_pointWeight, pointing ? 1f : 0f, Time.deltaTime * 2.5f);
        }

        void OnAnimatorIK(int layerIndex)
        {
            var user = lookTarget != null ? lookTarget : Camera.main != null ? Camera.main.transform : null;
            var look = _pointWeight > 0.5f && _pointAt != null ? _pointAt.position : user != null ? user.position : (Vector3?)null;
            if (look.HasValue)
            {
                _animator.SetLookAtWeight(lookWeight, 0.2f, 0.9f, 0.5f, 0.6f);
                _animator.SetLookAtPosition(look.Value);
            }

            if (_pointAt == null || _pointWeight <= 0f) return;
            var shoulder = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (shoulder == null) return;
            var reach = shoulder.position + (_pointAt.position - shoulder.position).normalized * 0.55f;
            _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, _pointWeight * 0.9f);
            _animator.SetIKPosition(AvatarIKGoal.RightHand, reach);
        }
    }
}
