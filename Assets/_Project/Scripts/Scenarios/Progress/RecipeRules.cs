using HorizonVR.Actions;
using HorizonVR.Core;

namespace HorizonVR.Scenarios
{
    /// <summary>Applies a recipe's step gates (before) and action effects (after) through the generic executor.</summary>
    public sealed class RecipeRules : IActionRules
    {
        readonly RecipeDefinition _recipe;

        public RecipeRules(RecipeDefinition recipe)
        {
            _recipe = recipe;
        }

        public ValidationResult Check(ActionRequest request, IWorldState world)
        {
            StepProgress progress = null;
            foreach (var step in _recipe.steps)
            {
                if (step == null) continue;
                foreach (var gate in step.gates)
                {
                    if (!gate.pattern.Matches(request)) continue;
                    progress = progress ?? StepEvaluator.Evaluate(_recipe, world);

                    if (!StepEvaluator.RequirementsMet(step, progress))
                        return ValidationResult.Fail(ValidationReason.WrongStep, FirstDo(progress));

                    if (!string.IsNullOrEmpty(gate.requiredTargetFlag) &&
                        !world.HasFlag(request.TargetId, gate.requiredTargetFlag))
                        return ValidationResult.Fail(ValidationReason.PreconditionFailed,
                            string.IsNullOrEmpty(gate.failMessage)
                                ? $"{request.TargetId} must be {gate.requiredTargetFlag} first."
                                : gate.failMessage);
                }
            }

            return ValidationResult.Ok;
        }

        public void Apply(ActionRequest request, WorldModel world)
        {
            foreach (var effect in _recipe.effects)
            {
                if (!effect.pattern.Matches(request)) continue;
                var subject = effect.subject == EffectSubject.Target ? request.TargetId : request.DestinationId;
                if (world.HasObject(subject)) world.SetFlag(subject, effect.flag);
            }
        }

        static string FirstDo(StepProgress progress) =>
            progress.Current == null ? "That step is not needed now." : $"First: {progress.Current.instruction}";
    }
}
