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
            EnsureFolder(StepsFolder);
            EnsureFolder(Path.GetDirectoryName(CatalogPath)?.Replace('\\', '/'));

            var catalog = LoadOrCreate(CatalogPath, ActionCatalog.CreateDefault);
            var bowl = CreateRecipe(VegetableBowlRecipe.Build(), "VegetableBowl");
            var omelette = LoadOrCreate($"{Root}/Omelette.asset", PlaceholderRecipes.Omelette);
            var toast = LoadOrCreate($"{Root}/CheeseToast.asset", PlaceholderRecipes.CheeseToast);

            var scenario = LoadOrCreate($"{Root}/Kitchen.asset", () =>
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

        static RecipeDefinition CreateRecipe(RecipeDefinition built, string fileName)
        {
            var path = $"{Root}/{fileName}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<RecipeDefinition>(path);
            if (existing != null) return existing;

            for (var i = 0; i < built.steps.Count; i++)
            {
                var step = built.steps[i];
                var stepPath = $"{StepsFolder}/{fileName}_{i + 1:00}_{step.id}.asset";
                var saved = AssetDatabase.LoadAssetAtPath<StepDefinition>(stepPath);
                if (saved == null)
                {
                    AssetDatabase.CreateAsset(step, stepPath);
                    saved = step;
                }

                built.steps[i] = saved;
            }

            AssetDatabase.CreateAsset(built, path);
            return built;
        }

        static T LoadOrCreate<T>(string path, System.Func<T> create) where T : ScriptableObject
        {
            var existing = AssetDatabase.LoadAssetAtPath<T>(path);
            if (existing != null) return existing;
            var asset = create();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        static void EnsureFolder(string folder)
        {
            if (string.IsNullOrEmpty(folder) || AssetDatabase.IsValidFolder(folder)) return;
            var parent = Path.GetDirectoryName(folder)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
