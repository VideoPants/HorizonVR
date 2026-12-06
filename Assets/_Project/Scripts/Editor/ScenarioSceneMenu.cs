using UnityEditor;
using UnityEditor.SceneManagement;

namespace HorizonVR.Editor
{
    /// <summary>
    /// Menu items that open the base scene together with a scenario scene (additively), the way they run in the app.
    /// The base scene is made the active scene so lighting settings and new objects go to it.
    /// </summary>
    public static class ScenarioSceneMenu
    {
        private const string Dir = "Assets/_Project/Scenes/";
        public const string BasePath = Dir + "Main/HorizonVR_Base.unity";
        public const string KitchenPath = Dir + "Scenarios/Kitchen.unity";
        public const string PCAssemblyPath = Dir + "Scenarios/PCAssembly.unity";

        [MenuItem("HorizonVR/Scenes/Open Base + Kitchen")]
        public static void OpenKitchen() => Open(KitchenPath);

        [MenuItem("HorizonVR/Scenes/Open Base + PC Assembly")]
        public static void OpenPCAssembly() => Open(PCAssemblyPath);

        [MenuItem("HorizonVR/Scenes/Open Base + Kitchen + PC Assembly (layout view)")]
        public static void OpenAll() => Open(KitchenPath, PCAssemblyPath);

        [MenuItem("HorizonVR/Scenes/Open Base only")]
        public static void OpenBase() => Open();

        public static void Open(params string[] scenarioPaths)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                return;

            var baseScene = EditorSceneManager.OpenScene(BasePath, OpenSceneMode.Single);
            foreach (var path in scenarioPaths)
                EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);

            EditorSceneManager.SetActiveScene(baseScene);
        }
    }
}
