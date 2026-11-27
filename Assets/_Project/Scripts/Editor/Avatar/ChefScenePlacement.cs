using HorizonVR.Assistant;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static HorizonVR.Scenarios.Cooking.CookingIds;
using W = HorizonVR.Editor.SceneWiringUtility;

namespace HorizonVR.Editor
{
    /// <summary>Puts the chef next to the Kitchen table facing the user and makes it the assistant's avatar/voice.</summary>
    public static class ChefScenePlacement
    {
        public static ChefAvatarController Place(Scene kitchen, Transform furniture, AssistantTurnController turn)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ChefAvatarSetup.PrefabPath);
            if (prefab == null) return null;
            GameObject chef = null;
            foreach (var go in kitchen.GetRootGameObjects())
                if (go.name == "ChefAvatar") chef = go;
            if (chef == null)
            {
                chef = (GameObject)PrefabUtility.InstantiatePrefab(prefab, kitchen);
                chef.name = "ChefAvatar";
            }

            var table = furniture != null ? furniture.Find(Counter) : null;
            if (table != null)
            {
                var b = W.WorldBounds(table.gameObject);
                chef.transform.position = new Vector3(b.max.x + 0.45f, 0f, b.center.z);
                var face = Vector3.ProjectOnPlane(UserPosition() - chef.transform.position, Vector3.up);
                if (face.sqrMagnitude > 0.01f) chef.transform.rotation = Quaternion.LookRotation(face);
            }

            var controller = chef.GetComponent<ChefAvatarController>();
            if (turn != null)
            {
                var so = new SerializedObject(turn);
                so.FindProperty("avatar").objectReferenceValue = controller;
                so.FindProperty("player").objectReferenceValue = controller.Voice != null
                    ? controller.Voice
                    : chef.GetComponentInChildren<Speech.SpeechPlayer>();
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            return controller;
        }

        /// <summary>Hides the old FabRobot in the base scene (kept in the repo). Saves only a scene that was clean.</summary>
        public static void HideFabRobot()
        {
            var scene = SceneManager.GetSceneByName("HorizonVR_Base");
            if (!scene.IsValid() || !scene.isLoaded) return;
            var wasDirty = scene.isDirty;
            var changed = false;
            foreach (var go in scene.GetRootGameObjects())
                foreach (var robot in go.GetComponentsInChildren<HorizonAvatarController>(true))
                {
                    var target = PrefabUtility.GetOutermostPrefabInstanceRoot(robot.gameObject) ?? robot.gameObject;
                    if (!target.activeSelf) continue;
                    {
                        target.SetActive(false);
                        changed = true;
                    }
                }

            if (!changed) return;
            EditorSceneManager.MarkSceneDirty(scene);
            if (wasDirty) Debug.LogWarning("[HorizonVR] FabRobot hidden; base scene had unsaved changes, NOT saved.");
            else EditorSceneManager.SaveScene(scene);
        }

        static Vector3 UserPosition()
        {
            var cam = Camera.main;
            return cam != null ? cam.transform.position : Vector3.zero;
        }
    }
}
