using HorizonVR.Core;

namespace HorizonVR.Actions
{
    /// <summary>Command pattern: one class per verb with its own checks and its own effect on the world.</summary>
    public interface IActionCommand
    {
        ActionVerb Verb { get; }
        ValidationResult Validate(ActionRequest request, IWorldState world);
        void Execute(ActionRequest request, WorldModel world);
    }
}
