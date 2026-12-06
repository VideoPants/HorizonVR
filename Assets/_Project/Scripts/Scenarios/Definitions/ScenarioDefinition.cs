using System.Collections.Generic;
using HorizonVR.Actions;
using UnityEngine;

namespace HorizonVR.Scenarios
{
    /// <summary>Everything a scenario adds as data: its scene, action catalogue and procedures.</summary>
    [CreateAssetMenu(menuName = "HorizonVR/Scenario", fileName = "Scenario")]
    public sealed class ScenarioDefinition : ScriptableObject
    {
        public string id;

        [Tooltip("Shown on the scenario menu")]
        public string displayName;

        [TextArea(2, 4), Tooltip("One or two lines shown under the name on the menu")]
        public string description;

        [Tooltip("Contract value: cooking | pc_assembly | basic_move (generic, use it for new scenarios)")]
        public string scenarioKey = "cooking";

        [Tooltip("Scene name, see ScenarioScenes")]
        public string sceneName;

        public ActionCatalog catalog;
        public List<RecipeDefinition> recipes = new List<RecipeDefinition>();
        public RecipeDefinition defaultRecipe;

        public string Title => string.IsNullOrEmpty(displayName) ? sceneName : displayName;

        public RecipeDefinition FindRecipe(string recipeId) => recipes.Find(r => r != null && r.id == recipeId);
    }
}
