using UnityEngine;

namespace HorizonVR
{
    /// <summary>
    /// Lip-sync fallback: opens the jaw blendshape with the voice loudness. Steps back automatically while
    /// uLipSync (or anything else) is already moving the viseme blendshapes.
    /// </summary>
    public sealed class AmplitudeJaw : MonoBehaviour
    {
        [SerializeField] AudioSource source;
        [SerializeField] SkinnedMeshRenderer face;
        [SerializeField] string jawBlendShape = "AK_25_JawOpen";
        [SerializeField, Tooltip("If any of these move, uLipSync is working and the fallback idles")]
        string[] visemeBlendShapes = { "AA_VI_10_aa", "AA_VI_13_O", "AA_VI_12_I" };
        [SerializeField] float gain = 900f;
        [SerializeField, Range(0f, 100f)] float maxWeight = 60f;

        readonly float[] _samples = new float[256];
        int _jaw = -1;
        int[] _visemes;
        float _weight;

        public bool VisemesActive { get; private set; }

        void Start()
        {
            if (face == null || face.sharedMesh == null) return;
            _jaw = BlendShapes.Find(face.sharedMesh, jawBlendShape);
            _visemes = System.Array.ConvertAll(visemeBlendShapes, n => BlendShapes.Find(face.sharedMesh, n));
        }

        void LateUpdate()
        {
            if (_jaw < 0 || source == null) return;
            VisemesActive = false;
            foreach (var v in _visemes)
                if (v >= 0 && face.GetBlendShapeWeight(v) > 1f) VisemesActive = true;

            var target = 0f;
            if (!VisemesActive && source.isPlaying)
            {
                source.GetOutputData(_samples, 0);
                var sum = 0f;
                foreach (var s in _samples) sum += s * s;
                target = Mathf.Clamp(Mathf.Sqrt(sum / _samples.Length) * gain, 0f, maxWeight);
            }

            _weight = Mathf.Lerp(_weight, target, Time.deltaTime * 18f);
            face.SetBlendShapeWeight(_jaw, _weight);
        }
    }
}
