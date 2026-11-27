using System.Collections;
using HorizonVR.Actions;
using HorizonVR.Core;
using HorizonVR.Scenarios;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HorizonVR.Tests.PlayMode
{
    /// <summary>Loads the real Kitchen scene and records what its ScenarioRuntime does.</summary>
    public abstract class KitchenSceneFixture
    {
        const string KitchenPath = "Assets/_Project/Scenes/Scenarios/Kitchen.unity";

        protected ScenarioRuntime Runtime;
        protected SceneRegistry Registry;
        protected ActionOutcomeRecord LastOutcome;
        Scene _scene;

        protected WorldModel World => Runtime.World;
        protected string CurrentStep => Runtime.Progress?.Current?.id;

        protected IEnumerator LoadKitchen()
        {
#if UNITY_EDITOR
            var op = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(KitchenPath,
                new LoadSceneParameters(LoadSceneMode.Additive));
            while (!op.isDone) yield return null;
#else
            Assert.Ignore("Kitchen scene tests run in the Editor only.");
#endif
            _scene = SceneManager.GetSceneByPath(KitchenPath);
            yield return null; // Start() → ScenarioRuntime.Initialise
            foreach (var root in _scene.GetRootGameObjects())
                if (Runtime == null) Runtime = root.GetComponentInChildren<ScenarioRuntime>();
            Assert.IsNotNull(Runtime, "Kitchen scene has no ScenarioRuntime");
            Assert.IsTrue(Runtime.IsInitialised);
            Registry = Runtime.GetComponent<SceneRegistry>();
            Runtime.OutcomeProcessed += o => LastOutcome = o;
            Physics.SyncTransforms();
        }

        protected IEnumerator UnloadKitchen()
        {
            if (_scene.IsValid() && _scene.isLoaded)
            {
                var op = SceneManager.UnloadSceneAsync(_scene);
                while (op != null && !op.isDone) yield return null;
            }

            Runtime = null;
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
    }
}
