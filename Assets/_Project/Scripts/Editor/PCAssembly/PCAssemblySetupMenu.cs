using HorizonVR.Core;
using HorizonVR.Interaction;
using HorizonVR.Scenarios;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static HorizonVR.Scenarios.PCAssembly.PCAssemblyIds;
using W = HorizonVR.Editor.SceneWiringUtility;

namespace HorizonVR.Editor
{
    /// <summary>
    /// HorizonVR > Scenarios > Wire PC Assembly Scene: makes PCAssembly.unity playable like the Kitchen. Data assets,
    /// grabbable parts, zones with fitted spots (<see cref="PCAssemblyFits"/>), runtime + step board + DONE button, the
    /// Assembly Helper avatar and the NavMesh. Idempotent; saves only a scene that had no unsaved changes.
    /// </summary>
    public static class PCAssemblySetupMenu
    {
        const string ScenePath = "Assets/_Project/Scenes/Scenarios/PCAssembly.unity";

        [MenuItem("HorizonVR/Scenarios/Wire PC Assembly Scene")]
        public static void Wire()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[HorizonVR] Leave Play mode first."); return; }
            var scene = SceneManager.GetSceneByPath(ScenePath);
            if (!scene.IsValid() || !scene.isLoaded) { Debug.LogError($"[HorizonVR] Open {ScenePath} first."); return; }
            var wasDirty = scene.isDirty;
            var station = LevelSceneParts.Root(scene, "Station_ComputerAssembly").transform;
            var parts = station.Find("TaskObjects");
            var bench = station.Find("Furniture/" + Workbench);
            if (parts == null || bench == null) { Debug.LogError("[HorizonVR] Station_ComputerAssembly layout not found."); return; }

            var definition = PCAssemblyAssets.Create();
            foreach (var (id, type) in Parts)
            {
                var t = parts.Find(id);
                if (t == null) { Debug.LogError($"[HorizonVR] Missing part {id}"); continue; }
                W.MakeTaskObject(t.gameObject, id, type, Workbench);
                W.MakeGrabbable(t.gameObject);
            }

            PCAssemblyFits.Build(bench, parts);
            var runtime = LevelSceneParts.Runtime(scene, "PCRuntime", definition);
            W.Ensure<StepFocusHighlighter>(runtime.gameObject);
            var top = W.WorldBounds(bench.gameObject);
            StepBoardBuilder.Build(station, runtime, new Vector3(top.min.x + 0.35f, 1.65f, top.max.z + 0.1f), Quaternion.identity);
            StepBoardBuilder.DoneButton(station, "PD99_DoneButton", Case, new Vector3(top.center.x + 0.55f, PCAssemblyFits.SurfaceY(parts), top.min.z + 0.1f));
            AvatarScenePlacement.Place(scene, PersonaAssets.Load("AssemblyHelper"), bench, 0.35f);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!wasDirty) EditorSceneManager.SaveScene(scene);
            ScenarioNavMesh.Bake(scene); // saves again only if the scene was clean before
            Debug.Log(wasDirty ? "[HorizonVR] PC Assembly wired; the scene had unsaved changes, so it was NOT saved."
                : "[HorizonVR] PC Assembly wired and saved.");
        }
    }
}
