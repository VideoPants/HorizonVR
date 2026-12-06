using HorizonVR.Core;
using HorizonVR.Interaction;
using HorizonVR.Scenarios;
using HorizonVR.Scenarios.Cooking;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static HorizonVR.Scenarios.Cooking.CookingIds;
using W = HorizonVR.Editor.SceneWiringUtility;

namespace HorizonVR.Editor
{
    /// <summary>
    /// Makes the Kitchen scene playable: CC0 props (KC01, KS02, lettuce model), task objects, zones,
    /// the scenario runtime and feedback. Idempotent; saves the scene only if it had no unsaved changes.
    /// </summary>
    public static class KitchenSceneSetupMenu
    {
        const string ScenarioAsset = "Assets/_Project/ScriptableObjects/Scenarios/Kitchen/Kitchen.asset";

        static readonly (string id, string type)[] Grabbables =
        {
            (Tomato, "vegetable"), (Cucumber, "vegetable"), (Lettuce, "vegetable"), (Eggs, "ingredient"),
            (Cheese, "ingredient"), (Bowl, "bowl"), (Spoon1, "spoon"), (Spoon2, "spoon"),
        };

        [MenuItem("HorizonVR/Scenarios/Wire Kitchen Scene")]
        public static void WireKitchen()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("[HorizonVR] Leave Play mode first.");
                return;
            }

            var scene = SceneManager.GetSceneByPath(ScenarioSceneMenu.KitchenPath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                Debug.LogError($"[HorizonVR] Open {ScenarioSceneMenu.KitchenPath} first.");
                return;
            }

            var hadUnsavedChanges = scene.isDirty;
            var taskObjects = Find(scene, "Station_Cooking/TaskObjects");
            var furniture = Find(scene, "Station_Cooking/Furniture");
            if (taskObjects == null || furniture == null)
            {
                Debug.LogError("[HorizonVR] Kitchen scene layout not found (Station_Cooking/TaskObjects, /Furniture).");
                return;
            }

            KitchenProps.Build(taskObjects);
            foreach (var (id, type) in Grabbables)
            {
                var t = taskObjects.Find(id);
                if (t == null)
                {
                    Debug.LogError($"[HorizonVR] Missing kitchen object {id}");
                    continue;
                }

                W.MakeTaskObject(t.gameObject, id, type, Counter);
                W.MakeGrabbable(t.gameObject);
                if (type == "spoon") W.Ensure<StirWithSpoon>(t.gameObject); // drop on the bowl = stir
            }

            WireZones(furniture, taskObjects);
            var runtime = WireRuntime(scene);
            KitchenFeedback.Build(furniture, taskObjects, runtime);
            AvatarScenePlacement.Place(scene, PersonaAssets.Load("Chef"), furniture.Find(Counter)); // Base assistant finds it
            LevelSceneParts.Spawn(scene, furniture.gameObject, "PlayerSpawn");

            EditorSceneManager.MarkSceneDirty(scene);
            if (hadUnsavedChanges)
                Debug.LogWarning("[HorizonVR] Kitchen wired. The scene had unsaved changes, so it was NOT saved.");
            else
            {
                EditorSceneManager.SaveScene(scene);
                Debug.Log("[HorizonVR] Kitchen wired and saved.");
            }
        }

        static void WireZones(Transform furniture, Transform taskObjects)
        {
            // The table model has a back panel, so the work surface is where the props stand, not bounds.max.
            var table = furniture.Find(Counter);
            var top = W.WorldBounds(table.gameObject);
            var surfaceY = taskObjects.Find(PreparationArea).position.y;
            var drop = W.Child(table, "DropArea");
            drop.position = new Vector3(top.center.x, surfaceY, top.center.z);
            var dropBox = W.Ensure<BoxCollider>(drop.gameObject);
            dropBox.isTrigger = true;
            dropBox.center = new Vector3(0f, 0.06f, 0f);
            dropBox.size = new Vector3(top.size.x, 0.12f, top.size.z);
            var tableAnchor = W.Anchor(table, new Vector3(top.min.x + 0.1f, surfaceY, top.min.z + 0.08f));
            W.MakeZone(table.gameObject, Counter, 0, false, 0.1f, tableAnchor);

            var board = taskObjects.Find(PreparationArea);
            W.FitBoxCollider(board.gameObject, 0.12f, trigger: true);
            var boardTop = W.WorldBounds(board.gameObject);
            var boardAnchor = W.Anchor(board, new Vector3(boardTop.center.x, boardTop.max.y, boardTop.center.z));
            W.MakeZone(board.gameObject, PreparationArea, 1, false, 0.1f, boardAnchor);

            var sink = furniture.Find(Sink);
            var sinkBounds = W.WorldBounds(sink.gameObject);
            var basin = W.Anchor(sink, new Vector3(sinkBounds.center.x, 0.86f, sinkBounds.center.z));
            basin.position -= basin.right * 0.09f; // three slots centred on the basin
            W.MakeZone(sink.gameObject, Sink, 1, false, 0.09f, basin);

            var bowl = taskObjects.Find(Bowl);
            var bowlBounds = W.WorldBounds(bowl.gameObject);
            var inside = new Vector3(bowlBounds.center.x - 0.04f, bowlBounds.min.y + 0.012f, bowlBounds.center.z);
            W.MakeZone(bowl.gameObject, Bowl, 2, true, 0.04f, W.Anchor(bowl, inside, "Contents"));
        }

        static ScenarioRuntime WireRuntime(Scene scene)
        {
            GameObject root = null;
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == "KitchenRuntime") root = go;
            if (root == null)
            {
                root = new GameObject("KitchenRuntime");
                Undo.RegisterCreatedObjectUndo(root, "Create KitchenRuntime");
                SceneManager.MoveGameObjectToScene(root, scene);
            }

            W.Ensure<SceneRegistry>(root);
            var runtime = W.Ensure<ScenarioRuntime>(root);
            var so = new SerializedObject(runtime);
            so.FindProperty("scenario").objectReferenceValue = AssetDatabase.LoadAssetAtPath<ScenarioDefinition>(ScenarioAsset);
            so.ApplyModifiedPropertiesWithoutUndo();
            W.Ensure<StepFocusHighlighter>(root);
            var highlight = W.Ensure<HighlightService>(root);
            var hso = new SerializedObject(highlight);
            hso.FindProperty("registry").objectReferenceValue = root.GetComponent<SceneRegistry>();
            hso.ApplyModifiedPropertiesWithoutUndo();
            return runtime;
        }

        static Transform Find(Scene scene, string path)
        {
            var slash = path.IndexOf('/');
            var rootName = slash < 0 ? path : path.Substring(0, slash);
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == rootName)
                    return slash < 0 ? go.transform : go.transform.Find(path.Substring(slash + 1));
            return null;
        }
    }
}
