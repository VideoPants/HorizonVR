using System.Collections.Generic;
using System.IO;
using HorizonVR.Assistant;
using HorizonVR.Scenarios;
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
    /// TaskObjects, XRuntime, PlayerSpawn, the persona's assistant avatar), its ScenarioDefinition, an art folder,
    /// the catalog entry and Build Settings; bakes the NavMesh when HorizonVR_Base (the floor) is open.
    /// </summary>
    public sealed class NewScenarioWindow : EditorWindow
    {
        string _name = "Workshop";
        string _title = "";
        string _description = "";
        int _persona;

        [MenuItem("HorizonVR/Scenarios/New Scenario…")]
        static void Open() => GetWindow<NewScenarioWindow>(true, "New Scenario").minSize = new Vector2(400, 230);

        void OnGUI()
        {
            _name = EditorGUILayout.TextField("Scene name (PascalCase)", _name);
            _title = EditorGUILayout.TextField("Menu title", _title);
            _description = EditorGUILayout.TextField("Menu description", _description);
            var personas = PersonaAssets.All();
            var labels = new List<string> { "(no avatar)" };
            foreach (var p in personas) labels.Add($"{p.name} ({p.displayName}, voice {p.voice})");
            _persona = Mathf.Clamp(EditorGUILayout.Popup("Assistant persona", _persona, labels.ToArray()), 0, personas.Count);
            EditorGUILayout.HelpBox("Creates the scene, data asset and folders, adds it to the menu and places the persona's avatar. " +
                                    "New persona: Create > HorizonVR > Assistant Persona in " + PersonaAssets.Dir +
                                    " (model, voice, key), then reopen this window. Then add your models under Station_" + _name +
                                    " and run HorizonVR > Scenarios > Bake NavMesh with HorizonVR_Base open.", MessageType.Info);
            if (GUILayout.Button("Create"))
            {
                var persona = _persona > 0 ? personas[_persona - 1] : null;
                if (Create(_name, _title, _description, persona) != null) Close();
            }
        }

        /// <summary>Returns the new scene path, or null when the name is invalid or taken.</summary>
        public static string Create(string name, string title, string description, AssistantPersona persona = null)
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
            if (persona != null)
            {
                if (persona.prefab == null && persona.model != null) AssistantAvatarBuilder.Build(persona);
                AvatarScenePlacement.Place(scene, persona, table.transform);
            }

            EditorSceneManager.SaveScene(scene, path);
            if (SceneManager.GetSceneByName(ScenarioScenes.Base).isLoaded) ScenarioNavMesh.Bake(scene); // Base has the floor
            else Debug.Log($"[HorizonVR] Open {ScenarioScenes.Base} with {name} and run HorizonVR > Scenarios > Bake NavMesh so the assistant can walk.");
            if (previous.IsValid()) SceneManager.SetActiveScene(previous);
            EditorSceneManager.CloseScene(scene, true);

            LevelAssets.AddToCatalog(def);
            AssetDatabase.SaveAssets();
            Debug.Log($"[HorizonVR] Scenario '{name}' created: {path}, data in {LevelAssets.DataDir}/{name}/.");
            return path;
        }
    }
}
