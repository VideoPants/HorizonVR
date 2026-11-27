using HorizonVR.Core;

namespace HorizonVR.Actions
{
    /// <summary>
    /// The authoritative check (FR3, NFR1): staleness → catalogue → target → target type → command-specific
    /// checks (destination, parameters) → scenario rules. The first failure wins.
    /// </summary>
    public sealed class ActionValidator
    {
        readonly ActionCatalog _catalog;
        readonly CommandSet _commands;
        readonly IActionRules _rules;

        public ActionValidator(ActionCatalog catalog, CommandSet commands, IActionRules rules = null)
        {
            _catalog = catalog;
            _commands = commands;
            _rules = rules ?? NoActionRules.Instance;
        }

        public ValidationResult Validate(ActionRequest request, IWorldState world)
        {
            if (request.ExpectedSceneVersion.HasValue && request.ExpectedSceneVersion.Value != world.Version)
                return ValidationResult.Fail(ValidationReason.StaleSceneVersion,
                    "The scene changed since that suggestion.");

            if (!_catalog.IsEnabled(request.Verb) || !_commands.TryGet(request.Verb, out var command))
                return ValidationResult.Fail(ValidationReason.UnknownAction,
                    $"I can't '{request.Verb.ToWire()}' here.");

            var target = world.GetObject(request.TargetId);
            if (target == null)
                return ValidationResult.Fail(ValidationReason.UnknownTarget,
                    $"I can't find '{request.TargetId}'.");

            if (!_catalog.Allows(request.Verb, target.Type))
                return ValidationResult.Fail(ValidationReason.NotAllowedForTarget,
                    $"You can't {request.Verb.ToWire()} the {target.Type}.");

            var commandResult = command.Validate(request, world);
            return commandResult.IsValid ? _rules.Check(request, world) : commandResult;
        }
    }
}
