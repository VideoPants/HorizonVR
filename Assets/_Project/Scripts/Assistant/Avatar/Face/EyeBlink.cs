using UnityEngine;

namespace HorizonVR
{
    /// <summary>Random natural blinks on the face blendshapes (Rocketbox ARKit-style names).</summary>
    public sealed class EyeBlink : MonoBehaviour
    {
        [SerializeField] SkinnedMeshRenderer face;
        [SerializeField] string left = "AK_09_EyeBlinkLeft", right = "AK_10_EyeBlinkRight";
        [SerializeField] Vector2 interval = new Vector2(2.5f, 6f);

        int _l = -1, _r = -1;
        float _next, _t = -1f;

        void Start()
        {
            if (face == null || face.sharedMesh == null) return;
            _l = BlendShapes.Find(face.sharedMesh, left);
            _r = BlendShapes.Find(face.sharedMesh, right);
            _next = Time.time + Random.Range(interval.x, interval.y);
        }

        void Update()
        {
            if (_l < 0 || _r < 0) return;
            if (_t < 0f && Time.time >= _next) _t = 0f;
            if (_t < 0f) return;
            _t += Time.deltaTime / 0.18f;
            var w = Mathf.Sin(Mathf.Clamp01(_t) * Mathf.PI) * 100f;
            face.SetBlendShapeWeight(_l, w);
            face.SetBlendShapeWeight(_r, w);
            if (_t < 1f) return;
            _t = -1f;
            _next = Time.time + Random.Range(interval.x, interval.y);
        }
    }
}
