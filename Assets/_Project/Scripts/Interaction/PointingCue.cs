using HorizonVR.Core;
using TMPro;
using UnityEngine;

namespace HorizonVR.Interaction
{
    /// <summary>
    /// Clear "you are pointing at X" feedback: a small reticle on the ray hit and a billboard label with the
    /// object's name, so the user knows what "this/that" will mean before speaking. Visual only (no world flags).
    /// </summary>
    public sealed class PointingCue : MonoBehaviour
    {
        [SerializeField] PointingProvider pointing;
        [SerializeField] Color color = new Color(0.35f, 0.9f, 1f, 0.9f);
        [SerializeField] float reticleSize = 0.035f;

        Transform _reticle;
        TextMeshPro _label;
        SceneRegistry _registry;

        void Awake()
        {
            if (pointing == null) pointing = GetComponent<PointingProvider>();
            if (pointing == null) pointing = FindAnyObjectByType<PointingProvider>();
            Build();
        }

        void Build()
        {
            var sphere = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            sphere.name = "PointingReticle";
            Destroy(sphere.GetComponent<Collider>()); // never blocks rays
            sphere.transform.SetParent(transform, false);
            sphere.transform.localScale = Vector3.one * reticleSize;
            var r = sphere.GetComponent<Renderer>();
            var shader = Shader.Find("Universal Render Pipeline/Lit"); // always in builds (scene materials use it)
            if (shader != null)
            {
                var m = new Material(shader);
                m.SetColor("_BaseColor", color);
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", color);
                r.material = m;
            }
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _reticle = sphere.transform;

            var label = new GameObject("PointingLabel");
            label.transform.SetParent(transform, false);
            _label = label.AddComponent<TextMeshPro>();
            _label.fontSize = 0.5f;
            _label.alignment = TextAlignmentOptions.Center;
            _label.color = Color.white;
            _label.outlineWidth = 0.2f;
            _label.outlineColor = new Color32(0, 0, 0, 200);
            _label.rectTransform.sizeDelta = new Vector2(1.2f, 0.2f);
            Show(false);
        }

        void LateUpdate()
        {
            var id = pointing != null ? pointing.PointedObjectId : null;
            if (string.IsNullOrEmpty(id)) { Show(false); return; }
            Show(true);
            var hit = pointing.PointedHit;
            _reticle.position = hit;
            var cam = Camera.main;
            var up = Vector3.up * 0.12f;
            _label.transform.position = hit + up;
            if (cam != null) _label.transform.rotation = Quaternion.LookRotation(_label.transform.position - cam.transform.position);
            _label.text = NameOf(id);
        }

        string NameOf(string id)
        {
            _registry ??= FindAnyObjectByType<SceneRegistry>();
            if (_registry != null && _registry.TryGetObject(id, out var o) && !string.IsNullOrEmpty(o.ObjectType))
                return Nice(o.ObjectType);
            var cut = id.IndexOf('_');
            return Nice(cut >= 0 ? id.Substring(cut + 1) : id);
        }

        static string Nice(string s) => s.Replace('_', ' ').ToLowerInvariant();

        void Show(bool on)
        {
            if (_reticle != null && _reticle.gameObject.activeSelf != on) _reticle.gameObject.SetActive(on);
            if (_label != null && _label.gameObject.activeSelf != on) _label.gameObject.SetActive(on);
        }
    }
}
