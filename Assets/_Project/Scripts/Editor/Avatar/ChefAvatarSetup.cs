using HorizonVR.Assistant;
using HorizonVR.Speech;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using W = HorizonVR.Editor.SceneWiringUtility;

namespace HorizonVR.Editor
{
    /// <summary>
    /// Builds Prefabs/Avatar/ChefAvatar.prefab from the Rocketbox chef: animator, look-at/gestures, voice with
    /// uLipSync visemes (+ loudness jaw fallback) and blinks. FabRobot (HorizonAvatar.prefab) stays in the repo.
    /// </summary>
    public static class ChefAvatarSetup
    {
        public const string PrefabPath = "Assets/_Project/Prefabs/Avatar/ChefAvatar.prefab";
        const string Profile = RocketboxImportFix.Root + "LipSync/uLipSync-Profile-UnityChan.asset";

        static readonly (string phoneme, string shape)[] Visemes =
        {
            ("A", "AA_VI_10_aa"), ("I", "AA_VI_12_I"), ("U", "AA_VI_14_U"), ("E", "AA_VI_11_E"),
            ("O", "AA_VI_13_O"), ("N", "AA_VI_08_nn"), ("S", "AA_VI_07_SS"),
        };

        [MenuItem("HorizonVR/Avatar/Build Chef Avatar Prefab")]
        public static GameObject BuildPrefab()
        {
            ChefAvatarAssets.BuildMaterials();
            var controller = ChefAvatarAssets.BuildController();
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ChefAvatarAssets.Model);
            var root = (GameObject)PrefabUtility.InstantiatePrefab(model);
            root.name = "ChefAvatar";
            try
            {
                var animator = W.Ensure<Animator>(root);
                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;

                var face = FindFace(root);
                var head = animator.isHuman ? animator.GetBoneTransform(HumanBodyBones.Head) : root.transform;
                var voice = W.Child(root.transform, "Voice");
                voice.position = head != null ? head.position : root.transform.position + Vector3.up * 1.6f;
                var source = W.Ensure<AudioSource>(voice.gameObject);
                source.playOnAwake = false;
                source.spatialBlend = 0.6f;
                source.minDistance = 1.5f;
                var player = W.Ensure<SpeechPlayer>(voice.gameObject);
                WireLipSync(voice.gameObject, face);

                var chef = W.Ensure<ChefAvatarController>(root);
                Set(chef, "voice", player);
                var jaw = W.Ensure<AmplitudeJaw>(root);
                Set(jaw, "source", source);
                Set(jaw, "face", face);
                Set(W.Ensure<EyeBlink>(root), "face", face);
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                Debug.Log($"[HorizonVR] Chef avatar prefab saved (humanoid={animator.isHuman}, face={face?.name}).");
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        static void WireLipSync(GameObject voice, SkinnedMeshRenderer face)
        {
            var lipSync = W.Ensure<uLipSync.uLipSync>(voice);
            lipSync.profile = AssetDatabase.LoadAssetAtPath<uLipSync.Profile>(Profile);
            var shapes = W.Ensure<uLipSync.uLipSyncBlendShape>(voice);
            shapes.skinnedMeshRenderer = face;
            shapes.blendShapes.Clear();
            foreach (var (phoneme, shape) in Visemes) shapes.AddBlendShape(phoneme, BlendShapes.FullName(face != null ? face.sharedMesh : null, shape));
            shapes.maxBlendShapeValue = 100f;
            for (var i = lipSync.onLipSyncUpdate.GetPersistentEventCount() - 1; i >= 0; i--)
                UnityEventTools.RemovePersistentListener(lipSync.onLipSyncUpdate, i);
            UnityEventTools.AddPersistentListener(lipSync.onLipSyncUpdate, shapes.OnLipSyncUpdate);
        }

        static SkinnedMeshRenderer FindFace(GameObject root)
        {
            foreach (var r in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                if (r.gameObject.activeSelf && r.sharedMesh != null && BlendShapes.Find(r.sharedMesh, "AA_VI_10_aa") >= 0)
                    return r;
            Debug.LogWarning("[HorizonVR] No mesh with Rocketbox viseme blendshapes found.");
            return null;
        }

        static void Set(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
