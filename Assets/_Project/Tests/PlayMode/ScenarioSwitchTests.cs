using System.Collections;
using HorizonVR.Assistant;
using HorizonVR.Backend.Contracts;
using HorizonVR.Core;
using HorizonVR.Scenarios;
using HorizonVR.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace HorizonVR.Tests.PlayMode
{
    /// <summary>Scenarios are levels: one loaded at a time, switching leaves nothing behind, the assistant follows.</summary>
    public class ScenarioSwitchTests
    {
        const string BasePath = "Assets/_Project/Scenes/Main/HorizonVR_Base.unity";

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            for (var i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && (scene.name == ScenarioScenes.Base || System.Array.IndexOf(ScenarioScenes.Scenarios, scene.name) >= 0))
                    yield return SceneManager.UnloadSceneAsync(scene);
            }

            LogAssert.ignoreFailingMessages = false;
        }

        /// <summary>Starts a switch and waits (max 15 s) until the loader reports <paramref name="expected"/>.</summary>
        static IEnumerator Switch(System.Func<Awaitable> start, string expected)
        {
            _ = start();
            yield return Until(expected);
        }

        static IEnumerator Until(string expected)
        {
            var end = Time.realtimeSinceStartup + 15f;
            while (ScenarioLoader.IsLoading || ScenarioLoader.CurrentScenario != expected)
            {
                if (Time.realtimeSinceStartup > end)
                    Assert.Fail($"timed out waiting for '{expected}' (current '{ScenarioLoader.CurrentScenario}', loading {ScenarioLoader.IsLoading})");
                yield return null;
            }

            yield return null; // let Start/Initialise run in the new scene
            yield return null;
        }

        static int Count<T>() where T : Object => Object.FindObjectsByType<T>().Length;

        static bool HasObject(string id)
        {
            foreach (var o in Object.FindObjectsByType<TaskObject>())
                if (o.Id == id) return true;
            return false;
        }

        [UnityTest]
        public IEnumerator KitchenThenPCAssembly_LeavesNothingBehind_AndAssistantFollows()
        {
            yield return Switch(() => ScenarioLoader.LoadScenarioAsync(ScenarioScenes.Kitchen), ScenarioScenes.Kitchen);
            var host = new GameObject("AssistantHost");
            var turn = host.AddComponent<AssistantTurnController>();
            Assert.IsTrue(HasObject("KT01_Tomato"));
            Assert.AreSame(ScenarioRuntime.Active, turn.Runtime);
            Assert.AreEqual(Scenario.Cooking, SceneStateBuilder.BuildScene(turn.Runtime).Scenario);
            Assert.IsInstanceOf<ChefAvatar>(turn.PersonaAvatar, "the chef serves the kitchen");

            yield return Switch(() => ScenarioLoader.LoadScenarioAsync(ScenarioScenes.PCAssembly), ScenarioScenes.PCAssembly);
            Assert.AreEqual(ScenarioScenes.PCAssembly, ScenarioLoader.CurrentScenario);
            Assert.IsFalse(SceneManager.GetSceneByName(ScenarioScenes.Kitchen).isLoaded, "Kitchen unloaded");
            Assert.IsFalse(HasObject("KT01_Tomato"), "no kitchen objects left");
            Assert.IsNull(Object.FindAnyObjectByType<ChefAvatar>(), "chef left with the kitchen");
            Assert.AreEqual(1, Count<AssistantAvatar>(), "one assistant per scenario");
            Assert.AreEqual(1, Count<ScenarioRuntime>());
            Assert.IsTrue(HasObject("PU01_CPU"));
            Assert.AreSame(ScenarioRuntime.Active, turn.Runtime, "assistant rebound to the PC scenario");
            Assert.AreEqual(Scenario.PcAssembly, SceneStateBuilder.BuildScene(turn.Runtime).Scenario);
            Assert.IsInstanceOf<AssemblyHelperAvatar>(turn.PersonaAvatar, "the technician takes over");

            yield return Switch(ScenarioLoader.ExitToHubAsync, null);
            Assert.IsNull(ScenarioLoader.CurrentScenario);
            Assert.AreEqual(0, Count<ScenarioRuntime>());
            Assert.IsNull(turn.Runtime);
            Object.Destroy(host);
        }

        [UnityTest]
        public IEnumerator BaseMenu_EntersAndExitsScenarios_WithOneRigAndOneSetOfServices()
        {
            LogAssert.ignoreFailingMessages = true; // OpenXR has no runtime on the test machine and logs about it
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(BasePath,
                new LoadSceneParameters(LoadSceneMode.Additive));
            for (var i = 0; i < 5; i++) yield return null;

            var menu = Object.FindAnyObjectByType<ScenarioMenu>();
            Assert.IsNotNull(menu, "Base has the scenario menu");
            Assert.IsTrue(menu.MenuVisible, "menu shows in the hub");
            Assert.GreaterOrEqual(menu.Entries.Count, 2);

            foreach (var entry in menu.Entries)
            {
                menu.Enter(entry);
                yield return Until(entry.sceneName);
                Assert.IsFalse(menu.MenuVisible);
                Assert.IsTrue(menu.ExitVisible, "exit button inside a scenario");
                Assert.AreEqual(1, Count<ScenarioLoader>());
                Assert.AreEqual(1, Count<AssistantTurnController>());
                Assert.AreEqual(1, Count<EventSystem>());
                Assert.AreEqual(1, Count<ScenarioRuntime>(), $"only {entry.sceneName} is loaded");
                Assert.AreEqual(1, GameObject.FindGameObjectsWithTag("MainCamera").Length, "one rig");

                menu.Exit();
                yield return Until(null);
                Assert.IsTrue(menu.MenuVisible, "back in the hub");
                Assert.AreEqual(0, Count<ScenarioRuntime>());
            }
        }
    }
}
