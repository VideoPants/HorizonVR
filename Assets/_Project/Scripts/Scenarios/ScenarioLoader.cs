using UnityEngine;
using UnityEngine.SceneManagement;

namespace HorizonVR.Scenarios
{
    /// <summary>
    /// Loads one scenario scene additively on top of the base scene, and swaps it for another on request.
    /// Put one instance in the base scene (HorizonVR_Base). The base scene stays the active scene.
    /// If the scenario is already open (for example both scenes are open in the Editor), nothing is loaded twice.
    /// </summary>
    public class ScenarioLoader : MonoBehaviour
    {
        [Tooltip("Scenario loaded when the base scene starts. Leave empty to load none (call LoadScenarioAsync yourself).")]
        [SerializeField] private string startScenario = ScenarioScenes.Kitchen;

        /// <summary>Name of the scenario scene that is currently loaded, or null.</summary>
        public static string CurrentScenario { get; private set; }

        private async void Start()
        {
            // Pick up a scenario that is already open (Editor with Base + scenario open).
            foreach (var name in ScenarioScenes.Scenarios)
            {
                if (SceneManager.GetSceneByName(name).isLoaded)
                    CurrentScenario = name;
            }

            if (CurrentScenario == null && !string.IsNullOrEmpty(startScenario))
                await LoadScenarioAsync(startScenario);
        }

        /// <summary>Unloads the current scenario (if different) and loads <paramref name="scenarioName"/> additively.</summary>
        public static async Awaitable LoadScenarioAsync(string scenarioName)
        {
            if (string.IsNullOrEmpty(scenarioName) || scenarioName == ScenarioScenes.Base)
            {
                Debug.LogError($"[ScenarioLoader] '{scenarioName}' is not a scenario scene.");
                return;
            }

            if (scenarioName == CurrentScenario && SceneManager.GetSceneByName(scenarioName).isLoaded)
                return;

            if (CurrentScenario != null && SceneManager.GetSceneByName(CurrentScenario).isLoaded)
                await SceneManager.UnloadSceneAsync(CurrentScenario);

            CurrentScenario = null;
            if (SceneManager.GetSceneByName(scenarioName).isLoaded)
            {
                CurrentScenario = scenarioName;
                return;
            }

            var load = SceneManager.LoadSceneAsync(scenarioName, LoadSceneMode.Additive);
            if (load == null)
            {
                Debug.LogError($"[ScenarioLoader] Scene '{scenarioName}' is not in Build Settings.");
                return;
            }

            await load;
            CurrentScenario = scenarioName;
        }

        /// <summary>For UnityEvents / buttons (a UnityEvent cannot call an async method that returns Awaitable).</summary>
        public void LoadScenario(string scenarioName) => _ = LoadScenarioAsync(scenarioName);
    }
}
