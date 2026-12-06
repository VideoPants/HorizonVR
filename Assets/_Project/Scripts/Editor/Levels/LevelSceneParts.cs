using HorizonVR.Assistant;
using HorizonVR.Core;
using HorizonVR.Interaction;
using HorizonVR.Scenarios;
using HorizonVR.Speech;
using HorizonVR.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using W = HorizonVR.Editor.SceneWiringUtility;

namespace HorizonVR.Editor
{
    /// <summary>Idempotent building blocks for the base scene (shared services, menu) and scenario scenes (runtime, spawn).</summary>
    public static class LevelSceneParts
    {
        public static GameObject Root(Scene scene, string name)
        {
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == name) return go;
            var created = new GameObject(name);
            SceneManager.MoveGameObjectToScene(created, scene);
            return created;
        }

        /// <summary>Base: one assistant (push-to-talk, typed box, fallback voice) that serves whichever scenario is loaded.</summary>
        public static AssistantTurnController Services(Scene baseScene)
        {
            var services = Root(baseScene, "Services");
            var turn = W.Child(services.transform, "AssistantTurn").gameObject;
            var controller = W.Ensure<AssistantTurnController>(turn);
            W.Ensure<MicrophoneRecorder>(turn);
            W.Ensure<PushToTalk>(turn);
            W.Ensure<TypedTurnBox>(turn);
            var voice = W.Child(turn.transform, "AssistantVoice");
            var source = W.Ensure<AudioSource>(voice.gameObject);
            source.playOnAwake = false;
            source.spatialBlend = 0f; // used when a scenario has no avatar of its own
            var player = W.Ensure<SpeechPlayer>(voice.gameObject);
            Set(controller, "player", player);
            Set(controller, "runtime", null);
            return controller;
        }

        /// <summary>Base: the loader (catalog, rig, hub spot) and the scenario menu.</summary>
        public static void LoaderAndMenu(Scene baseScene, ScenarioCatalog catalog, Transform rig, Transform hub)
        {
            var loaderGo = Root(baseScene, "ScenarioLoader");
            var loader = W.Ensure<ScenarioLoader>(loaderGo);
            var so = new SerializedObject(loader);
            so.FindProperty("catalog").objectReferenceValue = catalog;
            so.FindProperty("startScenario").stringValue = "";
            so.FindProperty("playerRoot").objectReferenceValue = rig;
            so.FindProperty("hubSpawn").objectReferenceValue = hub;
            so.ApplyModifiedPropertiesWithoutUndo();

            var menuGo = W.Child(Root(baseScene, "Services").transform, "ScenarioMenu").gameObject;
            if (hub != null) menuGo.transform.SetPositionAndRotation(hub.position, hub.rotation);
            Set(W.Ensure<ScenarioMenu>(menuGo), "catalog", catalog);
        }

        /// <summary>Scenario: registry + runtime + highlight cues on one root, so the assistant can act in it.</summary>
        public static ScenarioRuntime Runtime(Scene scene, string rootName, ScenarioDefinition definition)
        {
            var root = Root(scene, rootName);
            var registry = W.Ensure<SceneRegistry>(root);
            var runtime = W.Ensure<ScenarioRuntime>(root);
            Set(runtime, "scenario", definition);
            Set(W.Ensure<HighlightService>(root), "registry", registry);
            return runtime;
        }

        /// <summary>Scenario: PlayerSpawn ~1.1 m in front of <paramref name="station"/>, facing it (+Z).</summary>
        public static Transform Spawn(Scene scene, GameObject station, string name)
        {
            foreach (var existing in scene.GetRootGameObjects())
                if (existing.name == name && existing.GetComponent<PlayerSpawn>() != null) return existing.transform;
            var spawn = Root(scene, name);
            W.Ensure<PlayerSpawn>(spawn);
            if (station != null && station.GetComponentInChildren<Renderer>() != null)
            {
                var b = W.WorldBounds(station);
                spawn.transform.SetPositionAndRotation(new Vector3(b.center.x, 0f, b.min.z - 1.1f), Quaternion.identity);
            }

            return spawn.transform;
        }

        public static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
