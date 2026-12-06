using System.Collections.Generic;
using HorizonVR.Core;

namespace HorizonVR.Scenarios
{
    /// <summary>
    /// Derives progress from the world instead of storing a step counter, so undoing an earlier result
    /// (e.g. taking an ingredient back out of the bowl) re-opens that step automatically (D3 TC03).
    /// A step is complete when its required steps are complete and all its conditions hold.
    /// </summary>
    public static class StepEvaluator
    {
        public static StepProgress Evaluate(RecipeDefinition recipe, IWorldState world)
        {
            var done = new HashSet<string>();
            var changed = true;
            while (changed)
            {
                changed = false;
                foreach (var step in recipe.steps)
                {
                    if (step == null || done.Contains(step.id)) continue;
                    if (RequirementsMet(step, done) && ConditionsHold(step, world))
                    {
                        done.Add(step.id);
                        changed = true;
                    }
                }
            }

            StepDefinition current = null;
            foreach (var step in recipe.steps)
            {
                if (step == null || done.Contains(step.id)) continue;
                if (current == null) current = step;
                if (RequirementsMet(step, done))
                {
                    current = step;
                    break;
                }
            }

            var ordered = new List<string>();
            foreach (var step in recipe.steps)
                if (step != null && done.Contains(step.id)) ordered.Add(step.id);

            return new StepProgress(ordered, current, AllHold(recipe.expectedEndState, world));
        }

        public static bool RequirementsMet(StepDefinition step, ICollection<string> done)
        {
            foreach (var required in step.requiresStepIds)
                if (!done.Contains(required)) return false;
            return true;
        }

        public static bool RequirementsMet(StepDefinition step, StepProgress progress)
        {
            foreach (var required in step.requiresStepIds)
                if (!progress.IsDone(required)) return false;
            return true;
        }

        static bool ConditionsHold(StepDefinition step, IWorldState world) =>
            step.completeWhen.Count > 0 && AllHold(step.completeWhen, world);

        static bool AllHold(List<StepCondition> conditions, IWorldState world)
        {
            foreach (var condition in conditions)
                if (!condition.Evaluate(world)) return false;
            return true;
        }
    }
}
