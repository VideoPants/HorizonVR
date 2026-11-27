using HorizonVR.Scenarios;
using NUnit.Framework;
using UnityEditor;

namespace HorizonVR.Tests.EditMode
{
    /// <summary>The kitchen data assets exist, are wired together and match the D3 vegetable-bowl recipe.</summary>
    public class KitchenAssetsTests
    {
        const string KitchenPath = "Assets/_Project/ScriptableObjects/Scenarios/Kitchen/Kitchen.asset";

        [Test]
        public void KitchenScenarioIsWired()
        {
            var kitchen = AssetDatabase.LoadAssetAtPath<ScenarioDefinition>(KitchenPath);
            Assert.IsNotNull(kitchen, "Run HorizonVR > Scenarios > Create Kitchen Assets");
            Assert.AreEqual("cooking", kitchen.scenarioKey);
            Assert.IsNotNull(kitchen.catalog);
            Assert.IsNotNull(kitchen.defaultRecipe);
            Assert.AreEqual(3, kitchen.recipes.Count);

            var bowl = kitchen.defaultRecipe;
            Assert.IsTrue(bowl.playable);
            Assert.AreEqual(6, bowl.steps.Count);
            foreach (var step in bowl.steps) Assert.IsNotNull(step, "missing step reference");
            CollectionAssert.AreEqual(
                new[] { "identify", "rinse", "bowl_ready", "add_ingredients", "combine", "confirm" },
                bowl.steps.ConvertAll(s => s.id));
        }

        [Test]
        public void OnlyTheVegetableBowlIsPlayable()
        {
            var kitchen = AssetDatabase.LoadAssetAtPath<ScenarioDefinition>(KitchenPath);
            Assert.IsNotNull(kitchen);
            foreach (var recipe in kitchen.recipes)
                Assert.AreEqual(recipe == kitchen.defaultRecipe, recipe.playable, recipe.id);
        }
    }
}
