using System.Collections.Generic;
using HorizonVR.Core;
using UnityEngine;

namespace HorizonVR.Scenarios
{
    /// <summary>Highlights the current step's focus objects as soon as the step starts (immediate cue).</summary>
    [RequireComponent(typeof(ScenarioRuntime))]
    public sealed class StepFocusHighlighter : MonoBehaviour
    {
        readonly List<string> _shown = new List<string>();
        ScenarioRuntime _runtime;

        void Awake() => _runtime = GetComponent<ScenarioRuntime>();

        void OnEnable()
        {
            _runtime.ProgressChanged += Show;
            if (_runtime.IsInitialised) Show(_runtime.Progress);
        }

        void OnDisable() => _runtime.ProgressChanged -= Show;

        void Show(StepProgress progress)
        {
            var world = _runtime.World;
            foreach (var id in _shown)
                if (world.HasObject(id)) world.SetFlag(id, ObjectFlags.Highlighted, false);
            _shown.Clear();

            if (progress?.Current == null) return;
            foreach (var id in progress.Current.focusObjectIds)
            {
                if (!world.HasObject(id)) continue;
                world.SetFlag(id, ObjectFlags.Highlighted);
                _shown.Add(id);
            }
        }
    }
}
