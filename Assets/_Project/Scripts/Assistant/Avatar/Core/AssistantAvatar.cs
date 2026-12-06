using HorizonVR.Actions;
using HorizonVR.Speech;
using UnityEngine;

namespace HorizonVR
{
    /// <summary>
    /// Base for every humanoid assistant avatar: idle/listen/think/talk states, gestures (filtered by the persona),
    /// head look-at and right-hand point IK, voice. Face (lip-sync, jaw, blink) and body (walk, reach, carry) are
    /// separate components on the same object. Subclasses only add a persona's manner (see <see cref="ChefAvatar"/>).
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public abstract class AssistantAvatar : MonoBehaviour, IAvatarView, IAvatarGestures, IAvatarBodyListener
    {
        static readonly int StateId = Animator.StringToHash("State");

        [SerializeField] AssistantPersona persona;
        [SerializeField] SpeechPlayer voice;
        [SerializeField, Tooltip("Empty = main camera (the user's head)")] Transform lookTarget;
        [SerializeField, Range(0.5f, 5f)] float pointSeconds = 2.5f;

        Animator _animator;
        IAvatarBody _body; // optional walk/reach/carry layer (AvatarBodyActor)
        AvatarState _state = AvatarState.Idle;
        Transform _pointAt;
        float _pointUntil, _pointWeight;
        bool _wasSpeaking;

        public AssistantPersona Persona => persona;
        public string PersonaKey => persona != null ? persona.key : null;
        public string VoiceId => persona != null && !string.IsNullOrEmpty(persona.voice) ? persona.voice : null;
        public string DisplayName => persona != null ? persona.displayName : name;
        public AvatarState CurrentState => _state;
        public SpeechPlayer Voice => voice;
        public bool IsSpeaking => voice != null && voice.IsPlaying;
        protected Animator Animator => _animator;

        protected virtual void Awake()
        {
            _animator = GetComponent<Animator>();
            _body = GetComponent<IAvatarBody>();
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
            if (persona != null) gesture = persona.Resolve(gesture);
            if (gesture == AvatarGesture.None || _animator == null) return;
            _animator.SetTrigger(gesture.ToString());
            if (target == null) return;
            _pointAt = target;
            _pointUntil = Time.time + pointSeconds;
        }

        /// <summary>Gesture to show an accepted action when the reply did not ask for one (default: point at it).</summary>
        public virtual AvatarGesture GestureFor(ActionVerb verb) => AvatarGesture.Point;

        /// <summary>Called by the body layer once it has walked to, carried and placed an object.</summary>
        public void OnBodyActionDone(ActionVerb verb, Transform target) => PlayGesture(GestureAfterBodyAction(verb), target);

        /// <summary>A persona's flourish after doing something with its hands (default: none).</summary>
        protected virtual AvatarGesture GestureAfterBodyAction(ActionVerb verb) => AvatarGesture.None;

        protected virtual void Update()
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

        Vector3 _look, _lookVel;
        bool _lookInit;

        protected virtual void OnAnimatorIK(int layerIndex)
        {
            var user = lookTarget != null ? lookTarget : Camera.main != null ? Camera.main.transform : null;
            var look = _body?.LookPoint ?? (_pointWeight > 0.5f && _pointAt != null ? _pointAt.position : user != null ? user.position : (Vector3?)null);
            if (look.HasValue)
            {
                // Glide the gaze between targets instead of snapping the head (critically damped, frame-rate independent).
                _look = _lookInit ? Vector3.SmoothDamp(_look, look.Value, ref _lookVel, 0.18f) : look.Value;
                _lookInit = true;
                _animator.SetLookAtWeight(persona != null ? persona.lookWeight : 0.85f, 0.2f, 0.9f, 0.5f, 0.6f);
                _animator.SetLookAtPosition(_look);
            }

            if (_pointAt == null || _pointWeight <= 0f || (_body != null && _body.IsBusy)) return; // the body owns the hand
            var shoulder = _animator.GetBoneTransform(HumanBodyBones.RightUpperArm);
            if (shoulder == null) return;
            var reach = shoulder.position + (_pointAt.position - shoulder.position).normalized * 0.55f;
            _animator.SetIKPositionWeight(AvatarIKGoal.RightHand, _pointWeight * 0.9f);
            _animator.SetIKPosition(AvatarIKGoal.RightHand, reach);
        }
    }
}
