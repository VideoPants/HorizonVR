using System;
using HorizonVR.Speech;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;
using W = HorizonVR.Editor.SceneWiringUtility;

namespace HorizonVR.Editor
{
    /// <summary>
    /// Builds Prefabs/Avatar/{Persona}Avatar.prefab from an <see cref="AssistantPersona"/>: its Rocketbox model,
    /// the shared animator for its clip set, the persona's AssistantAvatar subclass, voice with uLipSync visemes
    /// (+ loudness jaw fallback), blinks, name tag and the body layer. Any humanoid Rocketbox persona, no code.
    /// </summary>
    public static class AssistantAvatarBuilder
    {
        public const string PrefabDir = "Assets/_Project/Prefabs/Avatar/";
        const string Profile = RocketboxImportFix.Root + "LipSync/uLipSync-Profile-UnityChan.asset";

        static readonly (string phoneme, string shape)[] Visemes =
        {
            ("A", "AA_VI_10_aa"), ("I", "AA_VI_12_I"), ("U", "AA_VI_14_U"), ("E", "AA_VI_11_E"),
            ("O", "AA_VI_13_O"), ("N", "AA_VI_08_nn"), ("S", "AA_VI_07_SS"),
        };

        public static string PrefabPathFor(AssistantPersona persona) => $"{PrefabDir}{persona.name}Avatar.prefab";

        [MenuItem("HorizonVR/Avatar/Build Avatar Prefabs (all personas)")]
        public static void BuildAll()
        {
            foreach (var persona in PersonaAssets.All())
                if (persona.model != null) Build(persona);
        }

        public static GameObject Build(AssistantPersona persona)
        {
            if (persona == null || persona.model == null)
            {
                Debug.LogError($"[HorizonVR] Persona {persona?.name} has no model to build from.");
                return null;
            }

            RocketboxMaterials.Build(AssetDatabase.GetAssetPath(persona.model));
            var controller = AssistantAnimatorBuilder.Build(persona.animationSet);
            var stage = EditorSceneManager.NewPreviewScene(); // never touches the open scenes
            var root = (GameObject)PrefabUtility.InstantiatePrefab(persona.model, stage);
            root.name = $"{persona.name}Avatar";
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

                var avatar = (AssistantAvatar)root.AddComponent(AvatarType(persona.avatarType));
                Set(avatar, "persona", persona);
                Set(avatar, "voice", player);
                Set(W.Ensure<AmplitudeJaw>(root), "source", source);
                Set(root.GetComponent<AmplitudeJaw>(), "face", face);
                Set(W.Ensure<EyeBlink>(root), "face", face);
                W.Ensure<AvatarNameTag>(root);
                AvatarBodySetup.Apply(root); // optional walk / reach / carry layer
                var prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPathFor(persona));
                persona.prefab = prefab;
                EditorUtility.SetDirty(persona);
                AssetDatabase.SaveAssets();
                Debug.Log($"[HorizonVR] {persona.displayName} avatar saved ({avatar.GetType().Name}, humanoid={animator.isHuman}, face={face?.name}).");
                return prefab;
            }
            finally
            {
                Object.DestroyImmediate(root);
                EditorSceneManager.ClosePreviewScene(stage);
            }
        }

        /// <summary>The persona's AssistantAvatar subclass by name; unknown → StandardAssistantAvatar.</summary>
        public static Type AvatarType(string typeName)
        {
            foreach (var t in TypeCache.GetTypesDerivedFrom<AssistantAvatar>())
                if (!t.IsAbstract && t.Name == typeName) return t;
            return typeof(StandardAssistantAvatar);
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
