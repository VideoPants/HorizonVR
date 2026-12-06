using System.Collections;
using HorizonVR.Actions;
using HorizonVR.Core;
using HorizonVR.Scenarios;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HorizonVR.Tests.PlayMode
{
    /// <summary>Loads one real scenario scene additively and records what its ScenarioRuntime does.</summary>
    public abstract class ScenarioSceneFixture
    {
        protected abstract string ScenePath { get; }

        protected ScenarioRuntime Runtime;
        protected SceneRegistry Registry;
        protected ActionOutcomeRecord LastOutcome;
        Scene _scene;

        protected WorldModel World => Runtime.World;
        protected string CurrentStep => Runtime.Progress?.Current?.id;
        protected Scene LoadedScene => _scene;

        protected IEnumerator LoadScenario()
        {
#if UNITY_EDITOR
            var op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath,
                new LoadSceneParameters(LoadSceneMode.Additive));
            while (!op.isDone) yield return null;
#else
            Assert.Ignore("Scenario scene tests run in the Editor only.");
#endif
            _scene = SceneManager.GetSceneByPath(ScenePath);
            yield return null; // Start() → ScenarioRuntime.Initialise
            foreach (var root in _scene.GetRootGameObjects())
                if (Runtime == null) Runtime = root.GetComponentInChildren<ScenarioRuntime>();
            Assert.IsNotNull(Runtime, ScenePath + " has no ScenarioRuntime");
            Assert.IsTrue(Runtime.IsInitialised);
            Registry = Runtime.GetComponent<SceneRegistry>();
            Runtime.OutcomeProcessed += o => LastOutcome = o;
            Physics.SyncTransforms();
        }

        protected IEnumerator UnloadScenario()
        {
            if (_scene.IsValid() && _scene.isLoaded)
            {
                var op = SceneManager.UnloadSceneAsync(_scene);
                while (op != null && !op.isDone) yield return null;
            }

            Runtime = null;
        }

        /// <summary>The scenario's assistant avatar (the one placed in this scene).</summary>
        protected T SceneObject<T>() where T : Component
        {
            foreach (var root in _scene.GetRootGameObjects())
            {
                var found = root.GetComponentInChildren<T>(true);
                if (found != null) return found;
            }

            return null;
        }

        protected Transform Obj(string id)
        {
            Assert.IsTrue(Registry.TryGetObject(id, out var taskObject), $"{id} not registered");
            return taskObject.transform;
        }

        protected Transform ZoneAnchor(string id)
        {
            Assert.IsTrue(Registry.TryGetZone(id, out var zone), $"zone {id} not registered");
            return zone.Anchor;
        }

        protected Zone ZoneOf(string id)
        {
            Assert.IsTrue(Registry.TryGetZone(id, out var zone), $"zone {id} not registered");
            return zone;
        }
    }

    /// <summary>The Kitchen scene.</summary>
    public abstract class KitchenSceneFixture : ScenarioSceneFixture
    {
        protected override string ScenePath => "Assets/_Project/Scenes/Scenarios/Kitchen.unity";
        protected IEnumerator LoadKitchen() => LoadScenario();
        protected IEnumerator UnloadKitchen() => UnloadScenario();
    }

    /// <summary>The PC Assembly scene.</summary>
    public abstract class PCAssemblySceneFixture : ScenarioSceneFixture
    {
        protected override string ScenePath => "Assets/_Project/Scenes/Scenarios/PCAssembly.unity";
    }
}
