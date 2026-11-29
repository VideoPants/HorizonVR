using System.IO;
using HorizonVR.Actions;
using HorizonVR.Scenarios;
using HorizonVR.Scenarios.Cooking;
using UnityEditor;
using UnityEngine;

namespace HorizonVR.Editor
{
    /// <summary>
    /// Writes the kitchen data assets (catalogue, scenario, vegetable bowl + steps, placeholder recipes) from
    /// <see cref="VegetableBowlRecipe"/>. Existing assets are left alone so hand edits are never overwritten.
    /// </summary>
    public static class KitchenScenarioAssetsMenu
    {
        const string Root = "Assets/_Project/ScriptableObjects/Scenarios/Kitchen";
        const string StepsFolder = Root + "/Steps";
        const string CatalogPath = "Assets/_Project/ScriptableObjects/Actions/ActionCatalog.asset";

        [MenuItem("HorizonVR/Scenarios/Create Kitchen Assets")]
        public static void CreateKitchenAssets()
        {
            SceneWiringUtility.EnsureFolder(StepsFolder);
            SceneWiringUtility.EnsureFolder(Path.GetDirectoryName(CatalogPath)?.Replace('\\', '/'));

            var catalog = ScenarioAssetWriter.LoadOrCreate(CatalogPath, ActionCatalog.CreateDefault);
            var bowl = ScenarioAssetWriter.WriteProcedure(VegetableBowlRecipe.Build(), Root, "VegetableBowl");
            var omelette = ScenarioAssetWriter.LoadOrCreate($"{Root}/Omelette.asset", PlaceholderRecipes.Omelette);
            var toast = ScenarioAssetWriter.LoadOrCreate($"{Root}/CheeseToast.asset", PlaceholderRecipes.CheeseToast);

            var scenario = ScenarioAssetWriter.LoadOrCreate($"{Root}/Kitchen.asset", () =>
            {
                var s = ScriptableObject.CreateInstance<ScenarioDefinition>();
                s.id = "kitchen";
                s.scenarioKey = "cooking";
                s.sceneName = ScenarioScenes.Kitchen;
                s.catalog = catalog;
                s.recipes.AddRange(new[] { bowl, omelette, toast });
                s.defaultRecipe = bowl;
                return s;
            });

            AssetDatabase.SaveAssets();
            Selection.activeObject = scenario;
            Debug.Log($"[HorizonVR] Kitchen assets ready in {Root}");
        }
    }
}
