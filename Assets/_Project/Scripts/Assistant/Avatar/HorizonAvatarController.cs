using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HorizonVR
{
    public enum AvatarState
    {
        Idle,
        Listening,
        Thinking,
        Talking,
        Clarifying,
        Acting,
        Rejected
    }

    /// <summary>
    /// HorizonVR AI Avatar Assistant controller for rigged humanoid models (Fab Sci-Fi Humanoid Robot).
    /// Supports all 7 HorizonVR feedback states (keys 1-7 in Play Mode or Inspector PreviewState),
    /// procedural upper-body + 2-bone IK arm animations per state, head look-at, overhead/pedestal status glow,
    /// and a toggleable world-space guidance card.
    /// </summary>
    public class HorizonAvatarController : MonoBehaviour, IAvatarView
    {
        [Header("Preview State (also press keys 1-7 in Play Mode)")]
        public AvatarState PreviewState = AvatarState.Idle;
        public bool ShowFloatingCard = true;
        public Transform LookAtTarget;
        public Transform PointAtTarget;

        [Header("Skeleton / Rig References (auto-wired on import)")]
        public Transform UpperBodyPivot;
        public Transform HeadPivot;
        public Transform LeftArmPivot;
        public Transform RightArmPivot;
        public Transform HaloRing;
        public Transform ThinkingOrbit;
        public Transform CarryAnchor;

        [Header("State Accent Emissives")]
        public Renderer[] StateAccentRenderers;

        [Header("Optional World-Space Guidance Card")]
        public Transform SpeechCardRoot;
        public TextMeshProUGUI StateBadgeText;
        public TextMeshProUGUI GuidanceText;
        public Image SpeechCardBorder;

        [Header("Motion & Procedural Pose Tunables")]
        public float BreathAngle = 1.4f;
        public float BreathFrequency = 1.45f;
        public float PoseBlendSpeed = 7.5f;
        public bool EnableProceduralPoses = true;

        public AvatarState CurrentState { get; private set; } = AvatarState.Idle;

        private struct BoneSlot
        {
            public Transform Bone;
            public Quaternion RestLocal;
            public Quaternion CurrentLocal;
            public Quaternion TargetLocal;
        }

        // Humanoid rig bone indices inside _bones
        private readonly List<BoneSlot> _bones = new List<BoneSlot>(16);
        private int _iSpine = -1, _iChest = -1, _iUpperChest = -1, _iNeck = -1, _iHead = -1;
        private int _iLShoulder = -1, _iLUpper = -1, _iLLower = -1, _iLHand = -1;
        private int _iRShoulder = -1, _iRUpper = -1, _iRLower = -1, _iRHand = -1;

        private bool _hasRestPoses;
        private float _stateTimer;

        private Color _activeStateColor;
        private Color _targetStateColor;
        private Material[] _accentMats;
        private AvatarState _lastInspectorState;

        private void Awake()
        {
            CaptureRestPoses();

            if (StateAccentRenderers != null)
            {
                _accentMats = new Material[StateAccentRenderers.Length];
                for (int i = 0; i < StateAccentRenderers.Length; i++)
                {
                    if (StateAccentRenderers[i] != null)
                    {
                        _accentMats[i] = new Material(StateAccentRenderers[i].sharedMaterial);
                        StateAccentRenderers[i].material = _accentMats[i];
                    }
                }
            }

            _activeStateColor = HorizonPalette.StateIdle;
            _targetStateColor = HorizonPalette.StateIdle;
            _lastInspectorState = PreviewState;
            SetState(PreviewState);
        }

        private int RegisterBone(Transform t)
        {
            if (t == null) return -1;
            for (int i = 0; i < _bones.Count; i++)
            {
                if (_bones[i].Bone == t) return i;
            }
            _bones.Add(new BoneSlot
            {
                Bone = t,
                RestLocal = t.localRotation,
                CurrentLocal = t.localRotation,
                TargetLocal = t.localRotation
            });
            return _bones.Count - 1;
        }

        public void CaptureRestPoses()
        {
            if (_hasRestPoses && _bones.Count > 0) return;
            _bones.Clear();
            _iSpine = _iChest = _iUpperChest = _iNeck = _iHead = -1;
            _iLShoulder = _iLUpper = _iLLower = _iLHand = -1;
            _iRShoulder = _iRUpper = _iRLower = _iRHand = -1;

            var anim = GetComponentInChildren<Animator>();
            if (anim != null && anim.isHuman)
            {
                _iSpine = RegisterBone(anim.GetBoneTransform(HumanBodyBones.Spine));
                _iChest = RegisterBone(anim.GetBoneTransform(HumanBodyBones.Chest));
                _iUpperChest = RegisterBone(anim.GetBoneTransform(HumanBodyBones.UpperChest));
                _iNeck = RegisterBone(anim.GetBoneTransform(HumanBodyBones.Neck));
                _iHead = RegisterBone(anim.GetBoneTransform(HumanBodyBones.Head));

                _iLShoulder = RegisterBone(anim.GetBoneTransform(HumanBodyBones.LeftShoulder));
                _iLUpper = RegisterBone(anim.GetBoneTransform(HumanBodyBones.LeftUpperArm));
                _iLLower = RegisterBone(anim.GetBoneTransform(HumanBodyBones.LeftLowerArm));
                _iLHand = RegisterBone(anim.GetBoneTransform(HumanBodyBones.LeftHand));

                _iRShoulder = RegisterBone(anim.GetBoneTransform(HumanBodyBones.RightShoulder));
                _iRUpper = RegisterBone(anim.GetBoneTransform(HumanBodyBones.RightUpperArm));
                _iRLower = RegisterBone(anim.GetBoneTransform(HumanBodyBones.RightLowerArm));
                _iRHand = RegisterBone(anim.GetBoneTransform(HumanBodyBones.RightHand));
            }
            else
            {
                _iUpperChest = RegisterBone(UpperBodyPivot);
                _iHead = RegisterBone(HeadPivot);
                _iLUpper = RegisterBone(LeftArmPivot);
                _iRUpper = RegisterBone(RightArmPivot);
            }

            _hasRestPoses = true;
        }

        public void SetState(AvatarState state, string guidanceMessage = null, Transform lookAt = null, Transform pointAt = null)
        {
            if (CurrentState != state)
                _stateTimer = 0f;

            CurrentState = state;
            PreviewState = state;
            _lastInspectorState = state;
            if (lookAt != null) LookAtTarget = lookAt;
            if (pointAt != null) PointAtTarget = pointAt;

            _targetStateColor = state switch
            {
                AvatarState.Listening => HorizonPalette.StateListening,
                AvatarState.Thinking => HorizonPalette.StateThinking,
                AvatarState.Talking => HorizonPalette.StateTalking,
                AvatarState.Clarifying => HorizonPalette.StateClarifying,
                AvatarState.Acting => HorizonPalette.StateActing,
                AvatarState.Rejected => HorizonPalette.StateRejected,
                _ => HorizonPalette.StateIdle
            };

            if (ThinkingOrbit != null)
                ThinkingOrbit.gameObject.SetActive(state == AvatarState.Thinking || state == AvatarState.Clarifying);

            string badge = state.ToString().ToUpperInvariant();
            string msg = !string.IsNullOrEmpty(guidanceMessage) ? guidanceMessage : state switch
            {
                AvatarState.Listening => "Listening for your voice request...",
                AvatarState.Thinking => "Analyzing scene graph & reasoning...",
                AvatarState.Talking => "Here is the next validated step.",
                AvatarState.Clarifying => "Which object did you mean? Please point or confirm.",
                AvatarState.Acting => "Executing validated scene action.",
                AvatarState.Rejected => "Action blocked by validator. Scene unchanged.",
                _ => "Horizon AI Assistant online. Press 1-7 to preview states."
            };

            if (StateBadgeText != null)
            {
                StateBadgeText.text = badge;
                StateBadgeText.color = _targetStateColor;
            }
            if (GuidanceText != null) GuidanceText.text = msg;
            if (SpeechCardBorder != null) SpeechCardBorder.color = _targetStateColor;
        }

        private void Update()
        {
            if (PreviewState != _lastInspectorState)
                SetState(PreviewState);

            if (SpeechCardRoot != null && SpeechCardRoot.gameObject.activeSelf != ShowFloatingCard)
                SpeechCardRoot.gameObject.SetActive(ShowFloatingCard);

            var kb = Keyboard.current;
            if (kb != null)
            {
                if (kb.digit1Key.wasPressedThisFrame) SetState(AvatarState.Idle);
                else if (kb.digit2Key.wasPressedThisFrame) SetState(AvatarState.Listening);
                else if (kb.digit3Key.wasPressedThisFrame) SetState(AvatarState.Thinking);
                else if (kb.digit4Key.wasPressedThisFrame) SetState(AvatarState.Talking);
                else if (kb.digit5Key.wasPressedThisFrame) SetState(AvatarState.Clarifying);
                else if (kb.digit6Key.wasPressedThisFrame) SetState(AvatarState.Acting);
                else if (kb.digit7Key.wasPressedThisFrame) SetState(AvatarState.Rejected);
            }

            float dt = Time.deltaTime;
            float t = Time.time;
            _stateTimer += dt;

            // Smooth emissive state color glow
            _activeStateColor = Color.Lerp(_activeStateColor, _targetStateColor, dt * 8f);
            float pulse = CurrentState switch
            {
                AvatarState.Listening => 2.1f + Mathf.Sin(t * 7f) * 0.55f,
                AvatarState.Thinking => 2.2f + Mathf.Sin(t * 10f) * 0.65f,
                AvatarState.Talking => 2.2f + Mathf.Abs(Mathf.Sin(t * 11f)) * 0.55f,
                AvatarState.Clarifying => 2.3f + Mathf.Sin(t * 8f) * 0.6f,
                AvatarState.Rejected => 2.5f + Mathf.Sin(t * 16f) * 0.7f,
                _ => 1.85f + Mathf.Sin(t * 2f) * 0.2f
            };

            if (_accentMats != null)
            {
                for (int i = 0; i < _accentMats.Length; i++)
                {
                    if (_accentMats[i] == null) continue;
                    _accentMats[i].SetColor("_BaseColor", _activeStateColor);
                    if (_accentMats[i].HasProperty("_EmissionColor"))
                        _accentMats[i].SetColor("_EmissionColor", _activeStateColor * pulse);
                }
            }

            // Status halo & thinking orbiter spin
            if (HaloRing != null)
            {
                float spin = CurrentState == AvatarState.Thinking ? 150f : (CurrentState == AvatarState.Listening ? 80f : 26f);
                HaloRing.Rotate(0f, spin * dt, 0f, Space.Self);
            }
            if (ThinkingOrbit != null && ThinkingOrbit.gameObject.activeSelf)
                ThinkingOrbit.Rotate(0f, -200f * dt, 0f, Space.Self);

            // Billboard guidance card toward camera
            if (SpeechCardRoot != null && SpeechCardRoot.gameObject.activeSelf && Camera.main != null)
            {
                Vector3 toCam = SpeechCardRoot.position - Camera.main.transform.position;
                toCam.y = 0f;
                if (toCam.sqrMagnitude > 0.001f)
                    SpeechCardRoot.rotation = Quaternion.Slerp(SpeechCardRoot.rotation, Quaternion.LookRotation(toCam), dt * 6f);
            }
        }

        private void LateUpdate()
        {
            if (!_hasRestPoses || !EnableProceduralPoses) return;
            EvaluatePose(CurrentState, Time.time, _stateTimer, Time.deltaTime, false);
        }

        /// <summary>
        /// Immediately snaps the avatar into a specific state pose (useful for previews/captures).
        /// </summary>
        public void ApplyPoseImmediate(AvatarState state, float phaseTime = 0.5f)
        {
            CaptureRestPoses();
            SetState(state);
            EvaluatePose(state, phaseTime, phaseTime, 0.016f, true);
        }

        /// <summary>
        /// Restores all rig bones back to their captured rest pose.
        /// </summary>
        public void ResetToRestPose()
        {
            if (!_hasRestPoses) return;
            for (int i = 0; i < _bones.Count; i++)
            {
                var slot = _bones[i];
                if (slot.Bone == null) continue;
                slot.Bone.localRotation = slot.RestLocal;
                slot.CurrentLocal = slot.RestLocal;
                slot.TargetLocal = slot.RestLocal;
                _bones[i] = slot;
            }
        }

        private void EvaluatePose(AvatarState state, float t, float st, float dt, bool instant)
        {
            // Pass 1: reset all bones to rest pose so top-down target computation is exact and drift-free
            for (int i = 0; i < _bones.Count; i++)
            {
                if (_bones[i].Bone != null)
                    _bones[i].Bone.localRotation = _bones[i].RestLocal;
            }

            float breath = Mathf.Sin(t * BreathFrequency) * BreathAngle;

            // Default pose parameters (Idle)
            float torsoPitch = breath;
            float torsoYaw = Mathf.Sin(t * 0.45f) * 1.5f;
            float torsoRoll = 0f;

            float headPitch = Mathf.Sin(t * 0.9f) * 1.8f;
            float headYaw = Mathf.Sin(t * 0.55f) * 5.0f;
            float headRoll = Mathf.Sin(t * 0.4f) * 1.2f;

            float lShoulderLift = 0f;
            float rShoulderLift = 0f;

            float lWeight = 0f;
            float rWeight = 0f;
            Vector3 lTargetLocal = new Vector3(-0.31f, 0.95f, 0.08f);
            Vector3 lPoleLocal = new Vector3(-0.36f, 1.15f, -0.08f);
            Vector3 rTargetLocal = new Vector3(0.31f, 0.95f, 0.08f);
            Vector3 rPoleLocal = new Vector3(0.36f, 1.15f, -0.08f);
            Vector3 lHandRotDeg = Vector3.zero;
            Vector3 rHandRotDeg = Vector3.zero;

            switch (state)
            {
                case AvatarState.Idle:
                    // Natural breathing + gentle subtle arm sway (handled below when weight == 0)
                    break;

                case AvatarState.Listening:
                    // Attentive slight forward lean + distinct curious head tilt + ready hands
                    torsoPitch = 5.5f + breath * 0.7f;
                    torsoYaw = -3f;
                    headPitch = 4f + Mathf.Sin(t * 2.2f) * 2.2f;
                    headYaw = 5f + Mathf.Sin(t * 0.8f) * 3f;
                    headRoll = 15f + Mathf.Sin(t * 1.1f) * 2f; // noticeable attentive ear tilt

                    lWeight = 0.55f;
                    rWeight = 0.55f;
                    lTargetLocal = new Vector3(-0.24f, 1.03f + Mathf.Sin(t * 1.6f) * 0.01f, 0.17f);
                    lPoleLocal = new Vector3(-0.36f, 1.14f, -0.04f);
                    rTargetLocal = new Vector3(0.24f, 1.03f + Mathf.Sin(t * 1.6f + 0.6f) * 0.01f, 0.17f);
                    rPoleLocal = new Vector3(0.36f, 1.14f, -0.04f);
                    break;

                case AvatarState.Thinking:
                    // Classic hand-on-chin pose: right hand rests at chin, left arm folds under to support right elbow
                    torsoPitch = 3.5f + breath * 0.6f;
                    torsoYaw = -5.5f;
                    torsoRoll = -2f;

                    headPitch = -5f + Mathf.Sin(t * 0.9f) * 1.5f; // slight contemplative upward gaze
                    headYaw = 8f + Mathf.Sin(t * 0.65f) * 4f;
                    headRoll = -10f + Mathf.Sin(t * 0.8f) * 1.5f;

                    rShoulderLift = 6f;

                    // Right hand right up against the front of the chin
                    rWeight = 1f;
                    rTargetLocal = new Vector3(
                        0.032f + Mathf.Sin(t * 1.2f) * 0.005f,
                        1.465f + Mathf.Sin(t * 1.5f) * 0.006f,
                        0.185f);
                    rPoleLocal = new Vector3(0.26f, 1.14f, 0.22f);
                    rHandRotDeg = new Vector3(-20f, -22f, 16f);

                    // Left forearm tucked across torso supporting right elbow
                    lWeight = 1f;
                    lTargetLocal = new Vector3(0.145f, 1.185f, 0.21f);
                    lPoleLocal = new Vector3(-0.28f, 1.14f, 0.06f);
                    lHandRotDeg = new Vector3(10f, 18f, 0f);
                    break;

                case AvatarState.Talking:
                    // Expressive, natural conversational hand gestures + subtle head nods
                    torsoPitch = 3f + Mathf.Sin(t * 2.4f) * 1.5f;
                    torsoYaw = Mathf.Sin(t * 1.1f) * 4f;

                    headPitch = Mathf.Sin(t * 4.8f) * 4.5f;
                    headYaw = Mathf.Sin(t * 1.4f) * 7f;
                    headRoll = Mathf.Sin(t * 1.9f) * 4f;

                    // Smooth multi-harmonic conversational arcs (feels organic, not robotic)
                    float rWaveA = Mathf.Sin(t * 3.4f);
                    float rWaveB = Mathf.Cos(t * 2.1f);
                    float lWaveA = Mathf.Sin(t * 2.7f + 1.4f);
                    float lWaveB = Mathf.Cos(t * 1.8f + 0.7f);

                    rWeight = 1f;
                    rTargetLocal = new Vector3(
                        0.21f + rWaveB * 0.065f,
                        1.21f + rWaveA * 0.065f,
                        0.28f + Mathf.Sin(t * 1.9f) * 0.045f);
                    rPoleLocal = new Vector3(0.35f, 1.12f, 0.03f);
                    rHandRotDeg = new Vector3(-15f + rWaveA * 12f, 15f, -15f);

                    lWeight = 1f;
                    lTargetLocal = new Vector3(
                        -0.21f + lWaveB * 0.055f,
                        1.18f + lWaveA * 0.05f,
                        0.26f + Mathf.Cos(t * 1.6f) * 0.035f);
                    lPoleLocal = new Vector3(-0.35f, 1.12f, 0.03f);
                    lHandRotDeg = new Vector3(-12f + lWaveA * 10f, -15f, 15f);
                    break;

                case AvatarState.Clarifying:
                    // Inquisitive "which one / could you clarify?" open questioning gesture + head tilt
                    torsoPitch = 4f + breath * 0.7f;
                    torsoYaw = 4f;
                    headPitch = -2f + Mathf.Sin(t * 2.2f) * 2f;
                    headYaw = -5f + Mathf.Sin(t * 1.1f) * 4f;
                    headRoll = -14f + Mathf.Sin(t * 1.5f) * 2.5f;

                    lShoulderLift = 4f;
                    rShoulderLift = 7f;

                    float qPulse = Mathf.Sin(t * 2.8f) * 0.025f;
                    rWeight = 1f;
                    rTargetLocal = new Vector3(0.30f + qPulse * 0.6f, 1.24f + qPulse, 0.27f);
                    rPoleLocal = new Vector3(0.36f, 1.10f, 0.02f);
                    rHandRotDeg = new Vector3(-25f, 25f, -35f); // open palm-up questioning hand

                    lWeight = 0.85f;
                    lTargetLocal = new Vector3(-0.27f - qPulse * 0.4f, 1.16f + qPulse * 0.6f, 0.22f);
                    lPoleLocal = new Vector3(-0.36f, 1.10f, 0.02f);
                    lHandRotDeg = new Vector3(-18f, -20f, 28f);
                    break;

                case AvatarState.Acting:
                    // Decisive pointing / directing forward-outward gesture (tracks PointAtTarget if assigned)
                    torsoPitch = 5f + breath * 0.6f;
                    torsoYaw = 10f;
                    headPitch = 2f;
                    headYaw = 8f;
                    headRoll = 0f;

                    rShoulderLift = 8f;
                    rWeight = 1f;
                    rTargetLocal = new Vector3(
                        0.34f + Mathf.Sin(t * 2.2f) * 0.012f,
                        1.40f + Mathf.Sin(t * 2.6f) * 0.015f,
                        0.40f);
                    if (PointAtTarget != null)
                    {
                        Vector3 localPt = transform.InverseTransformPoint(PointAtTarget.position);
                        Vector3 shoulderApprox = new Vector3(0.17f, 1.42f, 0.02f);
                        Vector3 dir = (localPt - shoulderApprox).normalized;
                        rTargetLocal = shoulderApprox + dir * 0.46f;
                    }
                    rPoleLocal = new Vector3(0.36f, 1.24f, 0.14f);
                    rHandRotDeg = Vector3.zero;

                    // Left hand poised ready at side
                    lWeight = 0.5f;
                    lTargetLocal = new Vector3(-0.25f, 1.04f, 0.14f);
                    lPoleLocal = new Vector3(-0.35f, 1.15f, -0.06f);
                    break;

                case AvatarState.Rejected:
                    // Bold forearms crossed forming a clean X in front of the chest + disapproving head shake
                    torsoPitch = -4.0f + breath * 0.5f;
                    torsoYaw = 0f;
                    headPitch = 2f;
                    headYaw = Mathf.Sin(st * 6.5f) * 16f; // clear disapproving head shake
                    headRoll = Mathf.Sin(st * 3.25f) * 3f;

                    lShoulderLift = 2f;
                    rShoulderLift = 2f;

                    float xPulse = Mathf.Sin(t * 5.0f) * 0.010f;

                    // Keep elbows wide apart on outer chest so the FOREARMS (not elbows) cross cleanly in an X
                    // Right forearm crosses diagonally UP-LEFT (5cm in front of left forearm)
                    rWeight = 1f;
                    rTargetLocal = new Vector3(-0.085f, 1.395f + xPulse, 0.310f);
                    rPoleLocal = new Vector3(0.42f, 1.02f, 0.18f);
                    rHandRotDeg = Vector3.zero;

                    // Left forearm crosses diagonally UP-RIGHT (cleanly behind right forearm)
                    lWeight = 1f;
                    lTargetLocal = new Vector3(0.085f, 1.395f + xPulse, 0.250f);
                    lPoleLocal = new Vector3(-0.42f, 1.02f, 0.15f);
                    lHandRotDeg = Vector3.zero;
                    break;
            }

            // Override head gaze if LookAtTarget is explicitly assigned
            if (LookAtTarget != null && _iHead >= 0 && _bones[_iHead].Bone != null)
            {
                Vector3 dir = LookAtTarget.position - _bones[_iHead].Bone.position;
                if (dir.sqrMagnitude > 0.02f)
                {
                    Vector3 localDir = transform.InverseTransformDirection(dir.normalized);
                    headYaw = Mathf.Clamp(Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg, -42f, 42f);
                    headPitch = Mathf.Clamp(-Mathf.Asin(Mathf.Clamp(localDir.y, -0.9f, 0.9f)) * Mathf.Rad2Deg, -22f, 22f);
                }
            }

            // Apply Spine -> Chest -> UpperChest smoothly distributed
            ApplyAvatarSpaceDelta(_iSpine, torsoPitch * 0.30f, torsoYaw * 0.30f, torsoRoll * 0.30f);
            ApplyAvatarSpaceDelta(_iChest, torsoPitch * 0.35f, torsoYaw * 0.35f, torsoRoll * 0.35f);
            ApplyAvatarSpaceDelta(_iUpperChest, torsoPitch * 0.35f, torsoYaw * 0.35f, torsoRoll * 0.35f);

            // Apply Neck (35%) -> Head (65%)
            ApplyAvatarSpaceDelta(_iNeck, headPitch * 0.35f, headYaw * 0.35f, headRoll * 0.35f);
            ApplyAvatarSpaceDelta(_iHead, headPitch * 0.65f, headYaw * 0.65f, headRoll * 0.65f);

            // Subtle shoulder lift/shrug
            if (Mathf.Abs(lShoulderLift) > 0.01f)
                ApplyAvatarSpaceDelta(_iLShoulder, 0f, 0f, -lShoulderLift);
            if (Mathf.Abs(rShoulderLift) > 0.01f)
                ApplyAvatarSpaceDelta(_iRShoulder, 0f, 0f, rShoulderLift);

            // Arms: 2-bone IK when active, subtle idle sway when relaxed
            if (lWeight > 0.001f)
            {
                SolveTwoBoneIK(_iLUpper, _iLLower, _iLHand,
                    transform.TransformPoint(lTargetLocal),
                    transform.TransformPoint(lPoleLocal),
                    lWeight, lHandRotDeg);
            }
            else
            {
                ApplyAvatarSpaceDelta(_iLUpper, Mathf.Sin(t * BreathFrequency) * 2.0f, 0f, -Mathf.Sin(t * BreathFrequency) * 1.2f);
            }

            if (rWeight > 0.001f)
            {
                SolveTwoBoneIK(_iRUpper, _iRLower, _iRHand,
                    transform.TransformPoint(rTargetLocal),
                    transform.TransformPoint(rPoleLocal),
                    rWeight, rHandRotDeg);
            }
            else
            {
                ApplyAvatarSpaceDelta(_iRUpper, Mathf.Sin(t * BreathFrequency + 0.9f) * 2.0f, 0f, Mathf.Sin(t * BreathFrequency + 0.9f) * 1.2f);
            }

            // Record Pass 1 target local rotations & Pass 2 smooth Slerp
            float blend = instant ? 1f : (1f - Mathf.Exp(-PoseBlendSpeed * Mathf.Max(dt, 0.0001f)));
            for (int i = 0; i < _bones.Count; i++)
            {
                var slot = _bones[i];
                if (slot.Bone == null) continue;
                slot.TargetLocal = slot.Bone.localRotation;
                slot.CurrentLocal = instant
                    ? slot.TargetLocal
                    : Quaternion.Slerp(slot.CurrentLocal, slot.TargetLocal, blend);
                slot.Bone.localRotation = slot.CurrentLocal;
                _bones[i] = slot;
            }
        }

        /// <summary>
        /// Applies an axis-independent rotation defined in avatar space (+right = forward pitch, +up = right yaw, +forward = left roll).
        /// </summary>
        private void ApplyAvatarSpaceDelta(int boneIndex, float pitchDeg, float yawDeg, float rollDeg)
        {
            if (boneIndex < 0 || boneIndex >= _bones.Count) return;
            var slot = _bones[boneIndex];
            if (slot.Bone == null || slot.Bone.parent == null) return;

            Quaternion deltaWorld =
                Quaternion.AngleAxis(yawDeg, transform.up) *
                Quaternion.AngleAxis(pitchDeg, transform.right) *
                Quaternion.AngleAxis(rollDeg, transform.forward);

            Quaternion baseWorld = slot.Bone.parent.rotation * slot.RestLocal;
            slot.Bone.rotation = deltaWorld * baseWorld;
        }

        /// <summary>
        /// Analytic Law-of-Cosines 2-bone IK solver with elbow hinge twist alignment so shoulders never twist unnaturally.
        /// </summary>
        private void SolveTwoBoneIK(int iUpper, int iLower, int iHand, Vector3 targetWorld, Vector3 poleWorld, float weight, Vector3 handRotAvatarDeg)
        {
            if (iUpper < 0 || iLower < 0 || iHand < 0) return;
            if (iUpper >= _bones.Count || iLower >= _bones.Count || iHand >= _bones.Count) return;

            Transform upper = _bones[iUpper].Bone;
            Transform lower = _bones[iLower].Bone;
            Transform hand = _bones[iHand].Bone;
            if (upper == null || lower == null || hand == null) return;

            Quaternion upperRest = _bones[iUpper].RestLocal;
            Quaternion lowerRest = _bones[iLower].RestLocal;
            Quaternion handRest = _bones[iHand].RestLocal;

            Vector3 A = upper.position;
            Vector3 B = lower.position;
            Vector3 C = hand.position;

            float len1 = Vector3.Distance(A, B);
            float len2 = Vector3.Distance(B, C);
            if (len1 < 0.001f || len2 < 0.001f) return;

            Vector3 at = targetWorld - A;
            float dist = at.magnitude;
            if (dist < 0.001f) return;

            float minDist = Mathf.Abs(len1 - len2) + 0.005f;
            float maxDist = (len1 + len2) - 0.005f;
            float clampedDist = Mathf.Clamp(dist, minDist, maxDist);
            Vector3 dirAT = at / dist;

            // Compute bend direction from pole hint perpendicular to upper->target line
            Vector3 poleVec = poleWorld - A;
            Vector3 bendDir = poleVec - Vector3.Dot(poleVec, dirAT) * dirAT;
            if (bendDir.sqrMagnitude < 0.0001f)
                bendDir = -transform.up;
            bendDir.Normalize();

            // Law of cosines for elbow position
            float cosAlpha = Mathf.Clamp((len1 * len1 + clampedDist * clampedDist - len2 * len2) / (2f * len1 * clampedDist), -1f, 1f);
            float sinAlpha = Mathf.Sqrt(Mathf.Max(0f, 1f - cosAlpha * cosAlpha));

            Vector3 desiredB = A + dirAT * (len1 * cosAlpha) + bendDir * (len1 * sinAlpha);
            Vector3 desiredC = A + dirAT * clampedDist;

            // 1. Swing upper arm toward desired elbow
            Vector3 curUpperDir = (B - A).normalized;
            Vector3 desUpperDir = (desiredB - A).normalized;
            Quaternion swingUpper = Quaternion.FromToRotation(curUpperDir, desUpperDir);
            upper.rotation = swingUpper * upper.rotation;

            // 2. Align upper arm twist so the mechanical elbow hinge matches the desired bend plane
            Vector3 restForearmAfterSwing = (hand.position - lower.position).normalized;
            Vector3 desForearmDir = (desiredC - desiredB).normalized;

            Vector3 restNormal = Vector3.Cross(desUpperDir, restForearmAfterSwing);
            Vector3 desNormal = Vector3.Cross(desUpperDir, desForearmDir);
            if (restNormal.sqrMagnitude > 0.0001f && desNormal.sqrMagnitude > 0.0001f)
            {
                Quaternion twistUpper = Quaternion.FromToRotation(restNormal.normalized, desNormal.normalized);
                upper.rotation = twistUpper * upper.rotation;
            }

            // 3. Bend lower arm so hand reaches desiredC
            Vector3 curLowerDir = (hand.position - lower.position).normalized;
            Vector3 desLowerDir = (desiredC - lower.position).normalized;
            lower.rotation = Quaternion.FromToRotation(curLowerDir, desLowerDir) * lower.rotation;

            // 4. Optional subtle avatar-space wrist adjustment
            if (handRotAvatarDeg.sqrMagnitude > 0.01f)
            {
                Quaternion handDeltaWorld =
                    Quaternion.AngleAxis(handRotAvatarDeg.y, transform.up) *
                    Quaternion.AngleAxis(handRotAvatarDeg.x, transform.right) *
                    Quaternion.AngleAxis(handRotAvatarDeg.z, transform.forward);
                hand.rotation = handDeltaWorld * hand.rotation;
            }

            // 5. Blend IK result against rest pose by weight
            if (weight < 0.999f)
            {
                upper.localRotation = Quaternion.Slerp(upperRest, upper.localRotation, weight);
                lower.localRotation = Quaternion.Slerp(lowerRest, lower.localRotation, weight);
                hand.localRotation = Quaternion.Slerp(handRest, hand.localRotation, weight);
            }
        }
    }
}
