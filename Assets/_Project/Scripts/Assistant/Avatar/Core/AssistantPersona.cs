using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorizonVR
{
    /// <summary>
    /// Who an assistant avatar is, as data: name, voice, backend persona, gesture manner, colour and the model it is
    /// built from. One asset per persona (Chef, Assembly Helper, ...); new scenarios pick or create one, no code.
    /// </summary>
    [CreateAssetMenu(menuName = "HorizonVR/Assistant Persona", fileName = "Persona")]
    public sealed class AssistantPersona : ScriptableObject
    {
        [Header("Identity")]
        [Tooltip("Backend persona key (config/personas.yaml), e.g. chef, pc_technician, assistant")]
        public string key = "assistant";
        public string displayName = "Assistant";
        [TextArea(1, 3)] public string role = "Training assistant";
        [Tooltip("Kokoro voice id, e.g. af_heart, am_michael. Empty = the server's default voice")]
        public string voice;
        [Tooltip("Name tag and accents")] public Color accentColor = new Color(0.2f, 0.75f, 1f);

        [Header("Manner")]
        [Tooltip("Swap a requested gesture for another (e.g. a technician nods instead of shrugging)")]
        public List<GestureOverride> gestureOverrides = new List<GestureOverride>();
        [Range(0f, 1f)] public float lookWeight = 0.85f;

        [Header("Build (HorizonVR > Avatar > Build Avatar Prefabs)")]
        [Tooltip("Humanoid model (Rocketbox, or the FabRobot). Rocketbox facial blendshapes give lip-sync")] public GameObject model;
        [Tooltip("Glowing status halo above the head that pulses while talking (the robot look)")] public bool halo;
        [Tooltip("Which Rocketbox clip set (f_* or m_*) drives the body")] public AnimationSet animationSet;
        [Tooltip("AssistantAvatar subclass to add, e.g. StandardAssistantAvatar, ChefAvatar, AssemblyHelperAvatar")]
        public string avatarType = nameof(StandardAssistantAvatar);
        [Tooltip("Set by the builder; the prefab to place in a scenario")] public GameObject prefab;

        [Serializable]
        public struct GestureOverride
        {
            public AvatarGesture when;
            public AvatarGesture play;
        }

        public AvatarGesture Resolve(AvatarGesture requested)
        {
            foreach (var o in gestureOverrides)
                if (o.when == requested) return o.play;
            return requested;
        }
    }

    public enum AnimationSet
    {
        Female,
        Male,
    }
}
