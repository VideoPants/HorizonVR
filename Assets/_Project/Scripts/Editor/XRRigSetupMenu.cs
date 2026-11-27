using HorizonVR.Interaction;
using Unity.XR.CoreUtils;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace HorizonVR.Editor
{
    /// <summary>
    /// Desktop-testable, VR-ready player rig: a prefab variant of the XRI Starter Assets XR Origin plus our
    /// pointing/gaze providers, and the XR Interaction Simulator turned on for Play mode in the Editor.
    /// </summary>
    public static class XRRigSetupMenu
    {
        const string SampleRoot = "Assets/Samples/XR Interaction Toolkit/3.7.0";
        const string StarterRig = SampleRoot + "/Starter Assets/Prefabs/XR Origin (XR Rig).prefab";
        const string SimulatorPrefab = SampleRoot + "/XR Interaction Simulator/XR Interaction Simulator.prefab";
        const string SimulatorSettings = "Assets/XRI/Settings/Resources/XRDeviceSimulatorSettings.asset";
        public const string RigPrefabPath = "Assets/_Project/Prefabs/XR/HorizonXRRig.prefab";
        const string RigName = "PLAYER01_XRRig";

        [MenuItem("HorizonVR/XR/1. Create Rig Prefab + Enable Simulator")]
        public static void CreateRigAndEnableSimulator()
        {
            CreateRigPrefab();
            EnableSimulator();
            AssetDatabase.SaveAssets();
        }

        [MenuItem("HorizonVR/XR/2. Add Rig To Base Scene")]
        public static void AddRigToBaseScene()
        {
            var scene = SceneManager.GetSceneByPath(ScenarioSceneMenu.BasePath);
            if (!scene.IsValid() || !scene.isLoaded)
            {
                Debug.LogError($"[HorizonVR] Open {ScenarioSceneMenu.BasePath} first.");
                return;
            }

            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath);
            if (prefab == null) CreateRigAndEnableSimulator();
            prefab = AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath);

            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != RigName) continue;
                Debug.Log("[HorizonVR] Base scene already has the XR rig.");
                return;
            }

            var rig = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            rig.name = RigName;
            var start = GameObject.Find("PlayerStart");
            if (start != null) rig.transform.SetPositionAndRotation(start.transform.position, start.transform.rotation);

            // The old desktop camera stays in the scene (disabled) so nothing that references it breaks.
            var oldCamera = start != null ? start.transform.Find("Main Camera") : null;
            if (oldCamera != null)
            {
                Undo.RecordObject(oldCamera.gameObject, "Disable old camera");
                oldCamera.gameObject.SetActive(false);
            }

            Undo.RegisterCreatedObjectUndo(rig, "Add XR rig");
            EditorSceneManager.MarkSceneDirty(scene);
            Selection.activeGameObject = rig;
            Debug.Log("[HorizonVR] XR rig added to the base scene. Save the scene to keep it.");
        }

        static void CreateRigPrefab()
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(RigPrefabPath) != null) return;
            var source = AssetDatabase.LoadAssetAtPath<GameObject>(StarterRig);
            if (source == null)
            {
                Debug.LogError($"[HorizonVR] Import the XRI 'Starter Assets' sample first ({StarterRig}).");
                return;
            }

            EnsureFolder("Assets/_Project/Prefabs/XR");
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(source);
            try
            {
                instance.name = "HorizonXRRig";
                var camera = instance.GetComponent<XROrigin>()?.Camera;
                var gaze = instance.AddComponent<GazeProvider>();
                var pointing = instance.AddComponent<PointingProvider>();
                pointing.SetInteractor(FindRightInteractor(instance));
                if (camera != null)
                {
                    var so = new SerializedObject(gaze);
                    so.FindProperty("head").objectReferenceValue = camera.transform;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }

                DisableBrokenAffordances(instance);
                PrefabUtility.SaveAsPrefabAsset(instance, RigPrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(instance);
            }
        }

        /// <summary>
        /// The Starter Assets "Poke Point Affordances" (deprecated affordance system, cosmetic only) throw a
        /// NullReferenceException every frame in Play mode in this setup, so the rig keeps them switched off.
        /// </summary>
        public static int DisableBrokenAffordances(GameObject rig)
        {
            var count = 0;
            foreach (var t in rig.GetComponentsInChildren<Transform>(true))
            {
                if (t.name != "Poke Point Affordances" || !t.gameObject.activeSelf) continue;
                t.gameObject.SetActive(false);
                count++;
            }

            return count;
        }

        static XRBaseInteractor FindRightInteractor(GameObject rig)
        {
            foreach (var interactor in rig.GetComponentsInChildren<NearFarInteractor>(true))
            {
                var parent = interactor.transform.parent;
                if (parent != null && parent.name.Contains("Right")) return interactor;
            }

            return null;
        }

        static void EnableSimulator()
        {
            var settings = AssetDatabase.LoadMainAssetAtPath(SimulatorSettings);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(SimulatorPrefab);
            if (settings == null || prefab == null)
            {
                Debug.LogError("[HorizonVR] XR Interaction Simulator sample or settings not found.");
                return;
            }

            var so = new SerializedObject(settings);
            so.FindProperty("m_AutomaticallyInstantiateSimulatorPrefab").boolValue = true;
            so.FindProperty("m_AutomaticallyInstantiateInEditorOnly").boolValue = true;
            so.FindProperty("m_UseClassic").boolValue = false;
            so.FindProperty("m_SimulatorPrefab").objectReferenceValue = prefab;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(settings);
        }

        static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder)) return;
            var parent = System.IO.Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(folder));
        }
    }
}
