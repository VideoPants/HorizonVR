using HorizonVR.Core;

namespace HorizonVR.Actions
{
    /// <summary>Scenario hook: task prerequisites before an action, and task effects after it.</summary>
    public interface IActionRules
    {
        ValidationResult Check(ActionRequest request, IWorldState world);
        void Apply(ActionRequest request, WorldModel world);
    }

    /// <summary>No scenario rules: only the generic catalogue and command checks apply.</summary>
    public sealed class NoActionRules : IActionRules
    {
        public static readonly NoActionRules Instance = new NoActionRules();
        public ValidationResult Check(ActionRequest request, IWorldState world) => ValidationResult.Ok;
        public void Apply(ActionRequest request, WorldModel world) { }
    }
}
