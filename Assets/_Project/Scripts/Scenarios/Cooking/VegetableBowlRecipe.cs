using HorizonVR.Actions;
using HorizonVR.Core;
using UnityEngine;
using static HorizonVR.Scenarios.Cooking.CookingIds;

namespace HorizonVR.Scenarios.Cooking
{
    /// <summary>
    /// Builds the D3 vegetable-bowl recipe (identify, rinse, bowl ready, add, combine, confirm). Used by the
    /// editor menu that writes the recipe assets and by tests; after that the assets are the source of truth.
    /// </summary>
    public static class VegetableBowlRecipe
    {
        public const string Id = "vegetable_bowl";

        public static RecipeDefinition Build()
        {
            var recipe = ScriptableObject.CreateInstance<RecipeDefinition>();
            recipe.id = Id;
            recipe.name = "VegetableBowl";
            recipe.displayName = "Vegetable bowl";
            recipe.ingredientIds.AddRange(SaladVegetables);
            recipe.dietaryTags.AddRange(new[] { "vegetarian", "vegan", "gluten_free" });
            recipe.minutes = 5;

            var identify = StepDefinition.Create("identify", "Find the tomato, cucumber and lettuce.");
            identify.hint = "Pick each one up to show you found it.";
            identify.completeWhen.Add(StepCondition.HaveFlag(ObjectFlags.Identified, SaladVegetables));
            identify.focusObjectIds.AddRange(SaladVegetables);
            identify.demonstration = ActionPattern.Of(ActionVerb.Highlight, null, Tomato);

            var rinse = StepDefinition.Create("rinse", "Rinse each vegetable at the sink.", "identify");
            rinse.hint = "Put each vegetable in the sink.";
            rinse.completeWhen.Add(StepCondition.HaveFlag(ObjectFlags.Rinsed, SaladVegetables));
            rinse.gates.Add(ActionGate.For(ActionPattern.Of(ActionVerb.Move, Sink, SaladVegetables)));
            rinse.focusObjectIds.Add(Sink);
            rinse.demonstration = ActionPattern.Of(ActionVerb.Move, Sink, Tomato);

            var bowlReady = StepDefinition.Create("bowl_ready", "Put the bowl on the preparation area.");
            bowlReady.completeWhen.Add(StepCondition.InZone(PreparationArea, Bowl));
            bowlReady.focusObjectIds.AddRange(new[] { Bowl, PreparationArea });
            bowlReady.demonstration = ActionPattern.Of(ActionVerb.Move, PreparationArea, Bowl);

            var add = StepDefinition.Create("add_ingredients", "Put the rinsed vegetables in the bowl.",
                "identify", "bowl_ready");
            add.completeWhen.Add(StepCondition.InZone(Bowl, SaladVegetables));
            add.gates.Add(ActionGate.For(ActionPattern.Of(ActionVerb.Move, Bowl, SaladVegetables),
                ObjectFlags.Rinsed, "Rinse it at the sink first."));
            add.focusObjectIds.Add(Bowl);
            add.demonstration = ActionPattern.Of(ActionVerb.Move, Bowl, Tomato);

            var combine = StepDefinition.Create("combine", "Stir the bowl with a spoon.", "add_ingredients");
            combine.completeWhen.Add(StepCondition.HaveFlag(ObjectFlags.Mixed, Bowl));
            combine.gates.Add(ActionGate.For(ActionPattern.Of(ActionVerb.Use, Bowl, Spoons)));
            combine.focusObjectIds.AddRange(Spoons);
            combine.hint = "Drop a spoon on the bowl to stir.";
            combine.demonstration = ActionPattern.Of(ActionVerb.Use, Bowl, Spoon1);

            var confirm = StepDefinition.Create("confirm", "Press Done (or tell me) when the bowl is ready.", "combine");
            confirm.completeWhen.Add(StepCondition.HaveFlag(ObjectFlags.Completed, Bowl));
            confirm.gates.Add(ActionGate.For(ActionPattern.Of(ActionVerb.Confirm, null, Bowl)));

            recipe.steps.AddRange(new[] { identify, rinse, bowlReady, add, combine, confirm });

            foreach (var verb in new[] { ActionVerb.Highlight, ActionVerb.Inspect, ActionVerb.Select, ActionVerb.Hold })
                recipe.effects.Add(ActionEffect.SetFlag(ActionPattern.Of(verb, null, SaladVegetables),
                    EffectSubject.Target, ObjectFlags.Identified));
            recipe.effects.Add(ActionEffect.SetFlag(ActionPattern.Of(ActionVerb.Move, Sink, SaladVegetables),
                EffectSubject.Target, ObjectFlags.Rinsed));
            recipe.effects.Add(ActionEffect.SetFlag(ActionPattern.Of(ActionVerb.Use, Bowl, Spoons),
                EffectSubject.Destination, ObjectFlags.Mixed));
            recipe.effects.Add(ActionEffect.SetFlag(ActionPattern.Of(ActionVerb.Confirm, null, Bowl),
                EffectSubject.Target, ObjectFlags.Completed));

            recipe.expectedEndState.Add(StepCondition.InZone(PreparationArea, Bowl));
            recipe.expectedEndState.Add(StepCondition.InZone(Bowl, SaladVegetables));
            recipe.expectedEndState.Add(StepCondition.HaveFlag(ObjectFlags.Rinsed, SaladVegetables));
            recipe.expectedEndState.Add(StepCondition.HaveFlag(ObjectFlags.Mixed, Bowl));
            return recipe;
        }

        /// <summary>D3 K0 start state as a plain world model (for tests and offline checks).</summary>
        public static WorldModel BuildStartWorld(string counterZone = Counter)
        {
            var world = new WorldModel();
            foreach (var zone in new[] { counterZone, Sink, PreparationArea }) world.AddZone(zone);
            world.AddZone(Bowl);
            world.AddObject(Tomato, "vegetable", counterZone);
            world.AddObject(Cucumber, "vegetable", counterZone);
            world.AddObject(Lettuce, "vegetable", counterZone);
            world.AddObject(Eggs, "ingredient", counterZone);
            world.AddObject(Cheese, "ingredient", counterZone);
            world.AddObject(Bowl, "bowl", counterZone);
            world.AddObject(Spoon1, "spoon", counterZone);
            world.AddObject(Spoon2, "spoon", counterZone);
            return world;
        }
    }
}
