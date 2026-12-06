using HorizonVR.Scenarios;
using HorizonVR.Scenarios.PCAssembly;
using UnityEditor;
using UnityEngine;

namespace HorizonVR.Editor
{
    /// <summary>Writes the PC build procedure + steps and links it to PCAssembly.asset (existing assets are kept).</summary>
    public static class PCAssemblyAssets
    {
        public const string Root = "Assets/_Project/ScriptableObjects/Scenarios/PCAssembly";
        public const string ScenarioAsset = Root + "/PCAssembly.asset";

        [MenuItem("HorizonVR/Scenarios/Create PC Assembly Assets")]
        public static ScenarioDefinition Create()
        {
            SceneWiringUtility.EnsureFolder(Root);
            var procedure = ScenarioAssetWriter.WriteProcedure(PCBuildProcedure.Build(), Root, "PCBuild");
            var scenario = AssetDatabase.LoadAssetAtPath<ScenarioDefinition>(ScenarioAsset);
            if (scenario == null)
            {
                Debug.LogError($"[HorizonVR] {ScenarioAsset} missing (run Set Up Levels first).");
                return null;
            }

            if (!scenario.recipes.Contains(procedure)) scenario.recipes.Add(procedure);
            if (scenario.defaultRecipe == null) scenario.defaultRecipe = procedure;
            scenario.scenarioKey = "pc_assembly";
            EditorUtility.SetDirty(scenario);
            AssetDatabase.SaveAssets();
            return scenario;
        }
    }
}
