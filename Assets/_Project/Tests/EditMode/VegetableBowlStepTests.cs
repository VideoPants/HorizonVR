using HorizonVR.Actions;
using HorizonVR.Core;
using HorizonVR.Scenarios;
using HorizonVR.Scenarios.Cooking;
using NUnit.Framework;
using static HorizonVR.Scenarios.Cooking.CookingIds;

namespace HorizonVR.Tests.EditMode
{
    /// <summary>Step derivation from world state and recipe gating (D3 UC-01, TC03).</summary>
    public class VegetableBowlStepTests
    {
        WorldModel _world;
        RecipeDefinition _recipe;
        ActionExecutor _executor;

        [SetUp]
        public void SetUp()
        {
            _world = VegetableBowlRecipe.BuildStartWorld();
            _recipe = VegetableBowlRecipe.Build();
            _executor = new ActionExecutor(ActionCatalog.CreateDefault(), CommandSet.CreateDefault(),
                new RecipeRules(_recipe));
        }

        ActionOutcomeRecord Do(ActionVerb verb, string target, string destination = null) =>
            _executor.Execute(new ActionRequest(verb, target, destination), _world);

        string CurrentStep => StepEvaluator.Evaluate(_recipe, _world).Current?.id;

        void Identify()
        {
            foreach (var veg in SaladVegetables) Assert.IsTrue(Do(ActionVerb.Highlight, veg).Accepted);
        }

        void Rinse()
        {
            foreach (var veg in SaladVegetables) Assert.IsTrue(Do(ActionVerb.Move, veg, Sink).Accepted);
        }

        void AddAll()
        {
            foreach (var veg in SaladVegetables) Assert.IsTrue(Do(ActionVerb.Move, veg, Bowl).Accepted);
        }

        [Test]
        public void StartsAtIdentify() => Assert.AreEqual("identify", CurrentStep);

        [Test]
        public void HappyPathReachesEndState()
        {
            Identify();
            Assert.AreEqual("rinse", CurrentStep);
            Rinse();
            Assert.AreEqual("bowl_ready", CurrentStep);
            Assert.IsTrue(Do(ActionVerb.Move, Bowl, PreparationArea).Accepted);
            Assert.AreEqual("add_ingredients", CurrentStep);
            AddAll();
            Assert.AreEqual("combine", CurrentStep);
            Assert.IsTrue(Do(ActionVerb.Use, Spoon2, Bowl).Accepted);
            Assert.AreEqual("confirm", CurrentStep);
            Assert.IsTrue(Do(ActionVerb.Confirm, Bowl).Accepted);

            var progress = StepEvaluator.Evaluate(_recipe, _world);
            Assert.IsTrue(progress.IsComplete);
            Assert.AreEqual(6, progress.CompletedIds.Count);
        }

        [Test]
        public void EarlyStepIsBlockedWithWrongStep()
        {
            var outcome = Do(ActionVerb.Use, Spoon1, Bowl);
            Assert.AreEqual(ValidationReason.WrongStep, outcome.Result.Reason);
            StringAssert.Contains("tomato", outcome.Result.Message);
            Assert.IsFalse(_world.HasFlag(Bowl, ObjectFlags.Mixed));
            Assert.AreEqual(0, _world.Version);
        }

        [Test]
        public void UnrinsedVegetableCannotGoInTheBowl()
        {
            Identify();
            Assert.IsTrue(Do(ActionVerb.Move, Bowl, PreparationArea).Accepted);
            var outcome = Do(ActionVerb.Move, Tomato, Bowl);
            Assert.AreEqual(ValidationReason.PreconditionFailed, outcome.Result.Reason);
            Assert.IsTrue(Do(ActionVerb.Move, Tomato, Sink).Accepted);
            Assert.IsTrue(Do(ActionVerb.Move, Tomato, Bowl).Accepted);
        }

        [Test]
        public void RemovingAnIngredientReopensTheStep()
        {
            Identify();
            Rinse();
            Do(ActionVerb.Move, Bowl, PreparationArea);
            AddAll();
            Assert.IsTrue(Do(ActionVerb.Use, Spoon1, Bowl).Accepted);
            Assert.AreEqual("confirm", CurrentStep);

            // TC03: user takes the tomato back out after a valid step, then tries to finish early.
            Assert.IsTrue(Do(ActionVerb.Move, Tomato, PreparationArea).Accepted);
            Assert.AreEqual("add_ingredients", CurrentStep);
            Assert.AreEqual(ValidationReason.WrongStep, Do(ActionVerb.Confirm, Bowl).Result.Reason);
            Assert.IsFalse(StepEvaluator.Evaluate(_recipe, _world).EndStateReached);

            Assert.IsTrue(Do(ActionVerb.Move, Tomato, Bowl).Accepted);
            Assert.AreEqual("confirm", CurrentStep);
        }

        [Test]
        public void BowlStepCanBeDoneFirst()
        {
            Assert.IsTrue(Do(ActionVerb.Move, Bowl, PreparationArea).Accepted);
            var progress = StepEvaluator.Evaluate(_recipe, _world);
            Assert.IsTrue(progress.IsDone("bowl_ready"));
            Assert.AreEqual("identify", progress.Current.id);
        }

        [Test]
        public void DistractorsDoNotAffectProgress()
        {
            Assert.IsTrue(Do(ActionVerb.Move, Cheese, Sink).Accepted);
            Assert.IsFalse(_world.HasFlag(Cheese, ObjectFlags.Rinsed));
            Assert.AreEqual("identify", CurrentStep);
        }

        [Test]
        public void PlaceholderRecipesAreNotPlayable()
        {
            Assert.IsFalse(PlaceholderRecipes.Omelette().playable);
            Assert.IsFalse(PlaceholderRecipes.CheeseToast().playable);
            Assert.IsTrue(_recipe.playable);
        }
    }
}
