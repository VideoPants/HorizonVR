using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace HorizonVR.Scenarios
{
    /// <summary>
    /// Loads one scenario scene ("level") additively on top of the base scene and swaps it for another on request.
    /// The base scene (rig, light, room shell, services, menu) stays loaded and active. With no scenario loaded the
    /// player is in the hub and the menu shows. Scenarios come from a <see cref="ScenarioCatalog"/>.
    /// </summary>
    public class ScenarioLoader : MonoBehaviour
    {
        [SerializeField] ScenarioCatalog catalog;

        [Tooltip("Scenario scene loaded at start. Empty = start in the hub with the menu.")]
        [SerializeField] string startScenario = "";

        [Tooltip("Moved to the scenario's PlayerSpawn on load and back to the hub spawn on exit (the XR rig).")]
        [SerializeField] Transform playerRoot;

        [Tooltip("Hub spot in the base scene. Empty = where the player starts.")]
        [SerializeField] Transform hubSpawn;

        static ScenarioLoader _instance;
        Pose _hubPose;

        /// <summary>Scene name of the loaded scenario, or null (hub).</summary>
        public static string CurrentScenario { get; private set; }

        public static bool IsLoading { get; private set; }

        /// <summary>Raised after a scenario finished loading or unloading (argument null = back in the hub).</summary>
        public static event Action<string> ScenarioChanged;

        public static ScenarioCatalog Catalog => _instance != null ? _instance.catalog : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() // Domain Reload is off
        {
            CurrentScenario = null;
            IsLoading = false;
            ScenarioChanged = null;
            _instance = null;
        }

        void Awake()
        {
            _instance = this;
            var hub = hubSpawn != null ? hubSpawn : playerRoot;
            _hubPose = hub != null ? new Pose(hub.position, hub.rotation) : Pose.identity;
        }

        void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        async void Start()
        {
            // Editor convenience: exactly one scenario open next to Base = play it. Several open = start clean.
            string open = null;
            var count = 0;
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && IsScenario(scene.name)) { open = scene.name; count++; }
            }

            if (count == 1)
            {
                CurrentScenario = open;
                MovePlayer(open);
                ScenarioChanged?.Invoke(open);
                return;
            }

            if (count > 1) await UnloadAllScenariosAsync();
            var start = startScenario;
            var launch = HorizonVR.Platform.LaunchArgs.Get("scenario"); // adb shell am start … -e scenario Kitchen
            if (!string.IsNullOrEmpty(launch))
            {
                if (IsScenario(launch)) { start = launch; Debug.Log($"[ScenarioLoader] Starting in '{launch}' (launch argument)."); }
                else Debug.LogWarning($"[ScenarioLoader] Launch argument scenario '{launch}' is not a scenario scene.");
            }

            if (!string.IsNullOrEmpty(start)) await LoadScenarioAsync(start);
            else ScenarioChanged?.Invoke(null);
        }

        bool IsScenario(string sceneName) =>
            sceneName != ScenarioScenes.Base &&
            (catalog != null ? catalog.FindByScene(sceneName) != null : Array.IndexOf(ScenarioScenes.Scenarios, sceneName) >= 0);

        /// <summary>Unloads the current scenario (if different) and loads <paramref name="scenarioName"/> additively.</summary>
        public static async Awaitable LoadScenarioAsync(string scenarioName)
        {
            if (string.IsNullOrEmpty(scenarioName) || scenarioName == ScenarioScenes.Base)
            {
                Debug.LogError($"[ScenarioLoader] '{scenarioName}' is not a scenario scene.");
                return;
            }

            if (IsLoading) return;
            if (scenarioName == CurrentScenario && SceneManager.GetSceneByName(scenarioName).isLoaded) return;

            IsLoading = true;
            try
            {
                await UnloadCurrent();
                if (!SceneManager.GetSceneByName(scenarioName).isLoaded)
                {
                    var load = SceneManager.LoadSceneAsync(scenarioName, LoadSceneMode.Additive);
                    if (load == null)
                    {
                        Debug.LogError($"[ScenarioLoader] Scene '{scenarioName}' is not in Build Settings.");
                        ScenarioChanged?.Invoke(null);
                        return;
                    }

                    await load;
                }

                CurrentScenario = scenarioName;
                if (_instance != null) _instance.MovePlayer(scenarioName);
            }
            finally { IsLoading = false; }

            ScenarioChanged?.Invoke(scenarioName);
        }

        /// <summary>Leaves the current scenario and returns to the hub (the menu shows again).</summary>
        public static async Awaitable ExitToHubAsync()
        {
            if (IsLoading || CurrentScenario == null) return;
            IsLoading = true;
            try
            {
                await UnloadCurrent();
                if (_instance != null) _instance.MovePlayer(null);
            }
            finally { IsLoading = false; }

            ScenarioChanged?.Invoke(null);
        }

        static async Awaitable UnloadCurrent()
        {
            var current = CurrentScenario;
            CurrentScenario = null;
            if (current != null && SceneManager.GetSceneByName(current).isLoaded)
                await SceneManager.UnloadSceneAsync(current);
        }

        async Awaitable UnloadAllScenariosAsync()
        {
            for (var i = SceneManager.sceneCount - 1; i >= 0; i--)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && IsScenario(scene.name)) await SceneManager.UnloadSceneAsync(scene);
            }

            CurrentScenario = null;
        }

        void MovePlayer(string sceneName)
        {
            if (playerRoot == null) return;
            var pose = _hubPose;
            if (sceneName != null)
            {
                var scene = SceneManager.GetSceneByName(sceneName);
                foreach (var root in scene.GetRootGameObjects())
                {
                    var spawn = root.GetComponentInChildren<PlayerSpawn>();
                    if (spawn == null) continue;
                    pose = new Pose(spawn.transform.position, Quaternion.Euler(0f, spawn.transform.eulerAngles.y, 0f));
                    break;
                }
            }

            playerRoot.SetPositionAndRotation(pose.position, pose.rotation);
            Physics.SyncTransforms(); // a CharacterController on the rig would otherwise snap back
        }

        /// <summary>For UnityEvents / buttons (a UnityEvent cannot call an async method that returns Awaitable).</summary>
        public void LoadScenario(string scenarioName) => _ = LoadScenarioAsync(scenarioName);

        public void ExitToHub() => _ = ExitToHubAsync();
    }
}
