using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace HorizonVR.Editor
{
    /// <summary>
    /// The persona assets in ScriptableObjects/Personas. "Create Default Personas" writes Chef (Kitchen) and
    /// AssemblyHelper (PC Assembly) if missing; existing assets are never overwritten, so hand edits stay.
    /// </summary>
    public static class PersonaAssets
    {
        public const string Dir = "Assets/_Project/ScriptableObjects/Personas";
        const string RobotModel = "Assets/_Project/Art/Characters/Avatar/FabRobot/SciFiHumanoidRobot.fbx";

        [MenuItem("HorizonVR/Avatar/Create Default Personas")]
        public static void CreateDefaults()
        {
            SceneWiringUtility.EnsureFolder(Dir);
            Ensure("Chef", p =>
            {
                p.key = "chef";
                p.displayName = "Chef";
                p.role = "Cooking assistant: warm, encouraging, kitchen vocabulary.";
                p.voice = "af_heart";
                p.accentColor = new Color(1f, 0.62f, 0.2f);
                p.model = AssetDatabase.LoadAssetAtPath<GameObject>(RobotModel);
                p.halo = true;
                p.animationSet = AnimationSet.Female;
                p.avatarType = nameof(ChefAvatar);
            });
            Ensure("AssemblyHelper", p =>
            {
                p.key = "pc_technician";
                p.displayName = "Sam - PC technician";
                p.role = "PC assembly helper: calm, precise, names each part and where it goes.";
                p.voice = "am_michael";
                p.accentColor = new Color(0.3f, 0.7f, 1f);
                p.model = AssetDatabase.LoadAssetAtPath<GameObject>(RobotModel);
                p.halo = true;
                p.animationSet = AnimationSet.Male;
                p.avatarType = nameof(AssemblyHelperAvatar);
                p.lookWeight = 0.75f; // looks at the work a little more than at you
                p.gestureOverrides.Add(new AssistantPersona.GestureOverride { when = AvatarGesture.Shrug, play = AvatarGesture.None });
            });
            AssetDatabase.SaveAssets();
        }

        public static List<AssistantPersona> All()
        {
            var list = new List<AssistantPersona>();
            foreach (var guid in AssetDatabase.FindAssets("t:AssistantPersona", new[] { Dir }))
                list.Add(AssetDatabase.LoadAssetAtPath<AssistantPersona>(AssetDatabase.GUIDToAssetPath(guid)));
            return list;
        }

        public static AssistantPersona Load(string name) => AssetDatabase.LoadAssetAtPath<AssistantPersona>($"{Dir}/{name}.asset");

        static void Ensure(string name, System.Action<AssistantPersona> configure)
        {
            if (Load(name) != null) return;
            var persona = ScriptableObject.CreateInstance<AssistantPersona>();
            configure(persona);
            AssetDatabase.CreateAsset(persona, $"{Dir}/{name}.asset");
        }
    }
}
