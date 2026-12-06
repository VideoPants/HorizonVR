using HorizonVR.Core;
using HorizonVR.Scenarios;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using P = HorizonVR.Editor.LevelSceneParts;

namespace HorizonVR.Editor
{
    /// <summary>
    /// One-time restructure into levels: Base = rig, light, room shell, services + menu; each scenario scene = its own
    /// content, runtime and PlayerSpawn. Idempotent. Scenes that had unsaved changes are wired but not saved.
    /// </summary>
    public static class LevelSetupMenu
    {
        [MenuItem("HorizonVR/Scenarios/Set Up Levels (Hub + Menu + Catalog)")]
        public static void SetUp()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[HorizonVR] Leave Play mode first."); return; }
            var baseScene = Open(ScenarioSceneMenu.BasePath);
            var kitchen = Open(ScenarioSceneMenu.KitchenPath);
            var pc = Open(ScenarioSceneMenu.PCAssemblyPath);
            var dirty = new[] { baseScene.isDirty, kitchen.isDirty, pc.isDirty };

            var kitchenDef = LevelAssets.LoadOrCreateDefinition("Kitchen", ScenarioScenes.Kitchen, "cooking");
            Describe(kitchenDef, "Kitchen", "Make a vegetable bowl with the chef: identify, rinse, combine.");
            var pcDef = LevelAssets.LoadOrCreateDefinition("PCAssembly", ScenarioScenes.PCAssembly, "pc_assembly");
            Describe(pcDef, "PC Assembly", "Build a desktop PC on the workbench: motherboard, CPU, RAM, GPU.");
            LevelAssets.AddToCatalog(kitchenDef);
            LevelAssets.AddToCatalog(pcDef);
            var catalog = LevelAssets.LoadOrCreateCatalog();

            // Base: shared services and the menu. The rig, light and neutral room shell already live here.
            P.Services(baseScene);
            var rig = Find(baseScene, "PLAYER01_XRRig");
            var hub = Find(baseScene, "PlayerStart");
            P.LoaderAndMenu(baseScene, catalog, rig, hub);

            // Kitchen: the assistant moved to Base; the scenario keeps its runtime, chef and a spawn.
            var oldTurn = Find(kitchen, "KitchenRuntime/AssistantTurn");
            if (oldTurn != null) Object.DestroyImmediate(oldTurn.gameObject);
            P.Spawn(kitchen, Find(kitchen, "Station_Cooking/Furniture")?.gameObject, "PlayerSpawn");

            // PC Assembly: a runtime and task objects so the assistant can act there too.
            P.Runtime(pc, "PCRuntime", pcDef);
            var parts = Find(pc, "Station_ComputerAssembly/TaskObjects");
            if (parts != null)
                foreach (Transform part in parts)
                    if (part.GetComponent<TaskObject>() == null)
                        SceneWiringUtility.MakeTaskObject(part.gameObject, part.name, PartType(part.name), null);
            P.Spawn(pc, Find(pc, "Station_ComputerAssembly/Furniture")?.gameObject, "PlayerSpawn");

            AssetDatabase.SaveAssets();
            Save(baseScene, dirty[0]);
            Save(kitchen, dirty[1]);
            Save(pc, dirty[2]);
        }

        static void Describe(ScenarioDefinition def, string title, string description)
        {
            if (string.IsNullOrEmpty(def.displayName)) def.displayName = title;
            if (string.IsNullOrEmpty(def.description)) def.description = description;
            EditorUtility.SetDirty(def);
        }

        static string PartType(string id)
        {
            var name = id.Contains("_") ? id.Substring(id.IndexOf('_') + 1).ToLowerInvariant() : id.ToLowerInvariant();
            if (name.StartsWith("ram")) return "ram";
            if (name.Contains("fan")) return "fan";
            if (name.Contains("power")) return "psu";
            if (name.Contains("case")) return "case";
            return name;
        }

        static Scene Open(string path)
        {
            var scene = SceneManager.GetSceneByPath(path);
            return scene.IsValid() && scene.isLoaded ? scene : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
        }

        public static Transform Find(Scene scene, string path)
        {
            var slash = path.IndexOf('/');
            var rootName = slash < 0 ? path : path.Substring(0, slash);
            foreach (var root in scene.GetRootGameObjects())
                if (root.name == rootName)
                    return slash < 0 ? root.transform : root.transform.Find(path.Substring(slash + 1));
            return null;
        }

        static void Save(Scene scene, bool hadUnsavedChanges)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (hadUnsavedChanges) Debug.LogWarning($"[HorizonVR] {scene.name} had unsaved changes: wired but NOT saved.");
            else EditorSceneManager.SaveScene(scene);
        }
    }
}
