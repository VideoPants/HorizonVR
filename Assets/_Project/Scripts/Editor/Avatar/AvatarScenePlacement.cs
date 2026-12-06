using HorizonVR.Assistant;
using HorizonVR.Scenarios;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using W = HorizonVR.Editor.SceneWiringUtility;

namespace HorizonVR.Editor
{
    /// <summary>Places a persona's avatar prefab beside a piece of furniture, facing the player (any scenario).</summary>
    public static class AvatarScenePlacement
    {
        /// <summary>Reuses an existing instance of the prefab (or one named like it); moves it only when it is new.</summary>
        public static AssistantAvatar Place(Scene scene, AssistantPersona persona, Transform beside, float gap = 0.45f)
        {
            var prefab = persona != null ? persona.prefab : null;
            if (prefab == null)
            {
                Debug.LogError($"[HorizonVR] Persona {persona?.name} has no prefab; run HorizonVR > Avatar > Build Avatar Prefabs.");
                return null;
            }

            GameObject avatar = null;
            foreach (var go in scene.GetRootGameObjects())
                if (go.name == prefab.name || PrefabUtility.GetCorrespondingObjectFromSource(go) == prefab) avatar = go;
            var created = avatar == null;
            if (created)
            {
                avatar = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                avatar.name = prefab.name;
            }

            if (created && beside != null)
            {
                var b = W.WorldBounds(beside.gameObject);
                avatar.transform.position = new Vector3(b.max.x + gap, 0f, b.center.z);
                var face = Vector3.ProjectOnPlane(UserPosition(scene) - avatar.transform.position, Vector3.up);
                if (face.sqrMagnitude > 0.01f) avatar.transform.rotation = Quaternion.LookRotation(face);
            }

            return avatar.GetComponent<AssistantAvatar>();
        }

        static Vector3 UserPosition(Scene scene)
        {
            foreach (var go in scene.GetRootGameObjects())
                if (go.GetComponent<PlayerSpawn>() != null) return go.transform.position;
            var cam = Camera.main;
            return cam != null ? cam.transform.position : Vector3.zero;
        }
    }
}
