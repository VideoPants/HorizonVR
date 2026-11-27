using HorizonVR.Core;
using UnityEngine;

namespace HorizonVR.Interaction
{
    /// <summary>Tints highlighted objects (yellow) and the selected object (cyan, wins) as an immediate visual cue.</summary>
    public sealed class HighlightService : MonoBehaviour
    {
        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

        [SerializeField] SceneRegistry registry;
        [SerializeField] Color highlightColor = new Color(1f, 0.85f, 0.2f);
        [SerializeField] Color selectedColor = new Color(0.2f, 0.85f, 1f);
        [SerializeField, Range(0f, 1f)] float tintStrength = 0.45f;

        WorldModel _world;
        MaterialPropertyBlock _block;

        void OnEnable()
        {
            if (registry == null) registry = FindAnyObjectByType<SceneRegistry>();
            if (registry == null) return;
            registry.Rebuilt += Bind;
            Bind(registry.World);
        }

        void OnDisable()
        {
            if (registry != null) registry.Rebuilt -= Bind;
            Bind(null);
        }

        void Bind(WorldModel world)
        {
            if (_world != null) _world.Changed -= OnChanged;
            _world = world;
            if (_world != null) _world.Changed += OnChanged;
        }

        void OnChanged(WorldChange change)
        {
            if (change.Key != ObjectFlags.Highlighted && change.Key != ObjectFlags.Selected) return;
            if (change.Kind != WorldChangeKind.FlagSet && change.Kind != WorldChangeKind.FlagCleared) return;
            if (!registry.TryGetObject(change.ObjectId, out var taskObject)) return;
            var selected = _world.HasFlag(change.ObjectId, ObjectFlags.Selected);
            var on = selected || _world.HasFlag(change.ObjectId, ObjectFlags.Highlighted);
            Apply(taskObject, on, selected ? selectedColor : highlightColor);
        }

        void Apply(TaskObject taskObject, bool on, Color color)
        {
            foreach (var r in taskObject.GetComponentsInChildren<Renderer>())
            {
                if (r.GetComponentInParent<TaskObject>() != taskObject) continue; // e.g. food inside the bowl
                if (!on)
                {
                    r.SetPropertyBlock(null);
                    continue;
                }

                var material = r.sharedMaterial;
                var baseColor = material != null && material.HasProperty(BaseColor)
                    ? material.GetColor(BaseColor)
                    : Color.white;
                if (_block == null) _block = new MaterialPropertyBlock(); // lazily: listeners can fire before Awake
                r.GetPropertyBlock(_block);
                _block.SetColor(BaseColor, Color.Lerp(baseColor, color, tintStrength));
                _block.SetColor(EmissionColor, color * 0.6f);
                r.SetPropertyBlock(_block);
            }
        }
    }
}
