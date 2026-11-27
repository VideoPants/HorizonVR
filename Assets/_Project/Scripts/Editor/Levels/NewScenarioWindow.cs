using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using P = HorizonVR.Editor.LevelSceneParts;

namespace HorizonVR.Editor
{
    /// <summary>
    /// HorizonVR > Scenarios > New Scenario…: scaffolds a scenario scene (Environment, Station_X/Furniture +
    /// TaskObjects, XRuntime, PlayerSpawn), its ScenarioDefinition, an art folder, the catalog entry and Build Settings.
    /// </summary>
    public sealed class NewScenarioWindow : EditorWindow
    {
        string _name = "Workshop";
        string _title = "";
        string _description = "";

        [MenuItem("HorizonVR/Scenarios/New Scenario…")]
        static void Open() => GetWindow<NewScenarioWindow>(true, "New Scenario").minSize = new Vector2(380, 170);

        void OnGUI()
        {
            _name = EditorGUILayout.TextField("Scene name (PascalCase)", _name);
            _title = EditorGUILayout.TextField("Menu title", _title);
            _description = EditorGUILayout.TextField("Menu description", _description);
            EditorGUILayout.HelpBox("Creates the scene, data asset and folders, and adds it to the menu. " +
                                    "Then add your models under Station_" + _name + ".", MessageType.Info);
            if (GUILayout.Button("Create")) { if (Create(_name, _title, _description) != null) Close(); }
        }

        /// <summary>Returns the new scene path, or null when the name is invalid or taken.</summary>
        public static string Create(string name, string title, string description)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !Regex.IsMatch(name ?? "", "^[A-Z][A-Za-z0-9]+$"))
            {
                Debug.LogError("[HorizonVR] Use a PascalCase scene name (e.g. Workshop), outside Play mode.");
                return null;
            }

            var path = $"{LevelAssets.ScenesDir}/{name}.unity";
            if (File.Exists(path)) { Debug.LogError($"[HorizonVR] {path} already exists."); return null; }

            SceneWiringUtility.EnsureFolder($"Assets/_Project/Art/Scenarios/{name}");
            var def = LevelAssets.LoadOrCreateDefinition(name, name, "basic_move");
            def.displayName = string.IsNullOrEmpty(title) ? ObjectNames.NicifyVariableName(name) : title;
            def.description = description;
            EditorUtility.SetDirty(def);

            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            SceneManager.SetActiveScene(scene); // new objects must not touch the user's open scenes
            var environment = P.Root(scene, "Environment");
            var station = P.Root(scene, $"Station_{name}");
            var furniture = SceneWiringUtility.Child(station.transform, "Furniture");
            SceneWiringUtility.Child(station.transform, "TaskObjects");
            var table = GameObject.CreatePrimitive(PrimitiveType.Cube); // placeholder, replace with your model
            table.name = "Table_Placeholder";
            table.transform.SetParent(furniture, false);
            table.transform.SetPositionAndRotation(new Vector3(0f, 0.4f, 1.5f), Quaternion.identity);
            table.transform.localScale = new Vector3(1.6f, 0.8f, 0.8f);
            environment.transform.position = Vector3.zero;
            P.Runtime(scene, $"{name}Runtime", def);
            P.Spawn(scene, furniture.gameObject, "PlayerSpawn");
            EditorSceneManager.SaveScene(scene, path);
            if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scene, true);

            LevelAssets.AddToCatalog(def);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HorizonVR] Scenario '{name}' created: {path}, data in {LevelAssets.DataDir}/{name}/.");
            return path;
        }
    }
}
