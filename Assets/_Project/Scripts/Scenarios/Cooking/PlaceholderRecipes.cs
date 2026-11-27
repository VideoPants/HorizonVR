using UnityEngine;
using static HorizonVR.Scenarios.Cooking.CookingIds;

namespace HorizonVR.Scenarios.Cooking
{
    /// <summary>D3 recipes the assistant may suggest but that are not playable in this build (no steps yet).</summary>
    public static class PlaceholderRecipes
    {
        public static RecipeDefinition Omelette() =>
            Make("omelette", "Omelette", 10, new[] { Eggs, Cheese, Bowl, Spoon1 }, "vegetarian", "gluten_free");

        public static RecipeDefinition CheeseToast() =>
            Make("cheese_toast", "Cheese toast", 8, new[] { Cheese }, "vegetarian");

        static RecipeDefinition Make(string id, string displayName, int minutes, string[] ingredients,
            params string[] tags)
        {
            var recipe = ScriptableObject.CreateInstance<RecipeDefinition>();
            recipe.id = id;
            recipe.name = displayName.Replace(" ", "");
            recipe.displayName = displayName;
            recipe.minutes = minutes;
            recipe.playable = false;
            recipe.ingredientIds.AddRange(ingredients);
            recipe.dietaryTags.AddRange(tags);
            return recipe;
        }
    }
}
