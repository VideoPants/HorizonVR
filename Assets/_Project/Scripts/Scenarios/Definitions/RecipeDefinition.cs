using System.Collections.Generic;
using UnityEngine;

namespace HorizonVR.Scenarios
{
    /// <summary>A procedure (recipe, assembly): ordered steps, action effects and the expected end state.</summary>
    [CreateAssetMenu(menuName = "HorizonVR/Recipe", fileName = "Recipe")]
    public sealed class RecipeDefinition : ScriptableObject
    {
        public string id;
        public string displayName;
        public List<string> ingredientIds = new List<string>();
        public List<string> dietaryTags = new List<string>();
        [Min(0)] public int minutes;

        [Tooltip("False = the assistant may suggest it, but it cannot be played yet")]
        public bool playable = true;

        [Tooltip("In order; ordering constraints are in each step's requiresStepIds")]
        public List<StepDefinition> steps = new List<StepDefinition>();

        public List<ActionEffect> effects = new List<ActionEffect>();

        [Tooltip("Checked by Unity to confirm the result (D3 TC03)")]
        public List<StepCondition> expectedEndState = new List<StepCondition>();

        public StepDefinition FindStep(string stepId) => steps.Find(s => s != null && s.id == stepId);
    }
}
