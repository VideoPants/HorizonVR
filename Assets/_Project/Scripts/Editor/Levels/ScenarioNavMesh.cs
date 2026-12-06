using System.IO;
using HorizonVR.Scenarios;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace HorizonVR.Editor
{
    /// <summary>
    /// HorizonVR > Scenarios > Bake NavMesh (open scenarios): a NavMeshSurface per scenario scene, limited to a volume
    /// around its station and scenario floor, so avatars with an AvatarBodyActor can walk there.
    /// </summary>
    public static class ScenarioNavMesh
    {
        [MenuItem("HorizonVR/Scenarios/Bake NavMesh (open scenarios)")]
        public static void BakeOpen()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) { Debug.LogError("[HorizonVR] Leave Play mode first."); return; }
            for (var i = 0; i < SceneManager.sceneCount; i++)
            {
                var scene = SceneManager.GetSceneAt(i);
                if (scene.isLoaded && scene.name != ScenarioScenes.Base && HasRuntime(scene)) Bake(scene);
            }
        }

        /// <summary>Radius of the avatars' NavMeshAgent (AvatarBodySetup); Unity's default Humanoid (0.5 m) keeps them too far from benches.</summary>
        public const float AgentRadius = 0.25f;

        public static NavMeshSurface Bake(Scene scene)
        {
            UseHumanSizedAgent();
            var wasDirty = scene.isDirty;
            var station = Station(scene);
            if (station == null) { Debug.LogError($"[HorizonVR] {scene.name}: no Station_* root to bake around."); return null; }

            var surface = SceneWiringUtility.Ensure<NavMeshSurface>(LevelSceneParts.Root(scene, "NavMesh"));
            var b = SceneWiringUtility.WorldBounds(station);
            surface.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            surface.collectObjects = CollectObjects.Volume;
            surface.center = new Vector3(b.center.x, 1f, b.center.z);
            surface.size = new Vector3(b.size.x + 3f, 2.6f, b.size.z + 3f);
            surface.useGeometry = NavMeshCollectGeometry.RenderMeshes;
            surface.BuildNavMesh();

            var dir = Path.ChangeExtension(scene.path, null);
            SceneWiringUtility.EnsureFolder(dir);
            var path = $"{dir}/NavMesh.asset";
            var bakedData = surface.navMeshData;
            var existingData = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            if (existingData == null)
            {
                AssetDatabase.CreateAsset(bakedData, path);
                existingData = AssetDatabase.LoadAssetAtPath<NavMeshData>(path);
            }
            else if (bakedData != existingData)
            {
                EditorUtility.CopySerialized(bakedData, existingData);
                if (!AssetDatabase.Contains(bakedData))
                    Object.DestroyImmediate(bakedData);
            }

            surface.navMeshData = existingData;
            surface.AddData();
            EditorUtility.SetDirty(surface);
            EditorSceneManager.MarkSceneDirty(scene);
            if (wasDirty) Debug.LogWarning($"[HorizonVR] {scene.name} had unsaved changes: NavMesh baked but scene NOT saved.");
            else EditorSceneManager.SaveScene(scene);
            Debug.Log($"[HorizonVR] NavMesh baked for {scene.name} ({path}).");
            return surface;
        }

        /// <summary>Sets the Humanoid agent type (id 0) used for baking to the avatars' radius (project setting).</summary>
        static void UseHumanSizedAgent()
        {
            var settings = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset");
            if (settings.Length == 0) return;
            var so = new SerializedObject(settings[0]);
            var radius = so.FindProperty("m_Settings.Array.data[0].agentRadius");
            if (radius == null || Mathf.Approximately(radius.floatValue, AgentRadius)) return;
            radius.floatValue = AgentRadius;
            so.ApplyModifiedPropertiesWithoutUndo();
            AssetDatabase.SaveAssets();
        }

        static bool HasRuntime(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.GetComponentInChildren<ScenarioRuntime>(true) != null) return true;
            return false;
        }

        static GameObject Station(Scene scene)
        {
            foreach (var root in scene.GetRootGameObjects())
                if (root.name.StartsWith("Station_")) return root;
            return null;
        }
    }
}
