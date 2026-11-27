using HorizonVR.Core;
using UnityEngine;

namespace HorizonVR.Scenarios.Cooking
{
    /// <summary>Shows a short water splash at the sink whenever an object becomes <c>rinsed</c>.</summary>
    public sealed class SinkRinseFeedback : MonoBehaviour
    {
        [SerializeField] ScenarioRuntime runtime;
        [SerializeField] ParticleSystem splash;

        WorldModel _world;

        public void Configure(ScenarioRuntime scenarioRuntime, ParticleSystem particles)
        {
            runtime = scenarioRuntime;
            splash = particles;
        }

        void OnEnable()
        {
            if (runtime == null) runtime = FindAnyObjectByType<ScenarioRuntime>();
            if (runtime == null) return;
            runtime.Initialised += Bind;
            if (runtime.IsInitialised) Bind(runtime);
        }

        void OnDisable()
        {
            if (runtime != null) runtime.Initialised -= Bind;
            if (_world != null) _world.Changed -= OnChanged;
        }

        void Bind(ScenarioRuntime r)
        {
            if (_world != null) _world.Changed -= OnChanged;
            _world = r.World;
            _world.Changed += OnChanged;
        }

        void OnChanged(WorldChange change)
        {
            if (change.Kind == WorldChangeKind.FlagSet && change.Key == ObjectFlags.Rinsed && splash != null)
                splash.Play();
        }
    }
}
