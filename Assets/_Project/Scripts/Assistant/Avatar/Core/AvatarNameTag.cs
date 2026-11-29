using UnityEngine;

namespace HorizonVR
{
    /// <summary>Small floating name above the avatar's head in the persona's colour (who is talking to me?).</summary>
    [RequireComponent(typeof(AssistantAvatar))]
    public sealed class AvatarNameTag : MonoBehaviour
    {
        [SerializeField] float heightAboveHead = 0.32f;
        [SerializeField] float characterSize = 0.012f;

        Transform _tag, _head;

        void Start()
        {
            var avatar = GetComponent<AssistantAvatar>();
            var persona = avatar.Persona;
            if (persona == null || string.IsNullOrEmpty(persona.displayName)) { enabled = false; return; }
            var animator = GetComponent<Animator>();
            _head = animator != null && animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : null;
            var go = new GameObject("NameTag");
            _tag = go.transform;
            _tag.SetParent(transform, false);
            var text = go.AddComponent<TextMesh>();
            text.text = persona.displayName;
            text.color = persona.accentColor;
            text.anchor = TextAnchor.LowerCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 64;
            text.characterSize = characterSize;
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            go.GetComponent<MeshRenderer>().sharedMaterial = text.font.material;
        }

        void LateUpdate()
        {
            if (_tag == null) return;
            var top = _head != null ? _head.position : transform.position + Vector3.up * 1.6f;
            _tag.position = new Vector3(top.x, top.y + heightAboveHead, top.z);
            var cam = Camera.main;
            if (cam != null) _tag.rotation = Quaternion.LookRotation(_tag.position - cam.transform.position, Vector3.up);
        }
    }
}
