using HorizonVR.Core;

namespace HorizonVR.Actions
{
    /// <summary>Shared destination checks; subclasses add verb-specific checks and the effect.</summary>
    public abstract class CommandBase : IActionCommand
    {
        public abstract ActionVerb Verb { get; }
        protected virtual DestinationRule Destination => DestinationRule.None;

        public ValidationResult Validate(ActionRequest request, IWorldState world)
        {
            var destination = ValidateDestination(request, world);
            return destination.IsValid ? ValidateSpecific(request, world) : destination;
        }

        public abstract void Execute(ActionRequest request, WorldModel world);

        protected virtual ValidationResult ValidateSpecific(ActionRequest request, IWorldState world) =>
            ValidationResult.Ok;

        ValidationResult ValidateDestination(ActionRequest request, IWorldState world)
        {
            if (Destination == DestinationRule.None) return ValidationResult.Ok;

            var id = request.DestinationId;
            if (id == null)
                return ValidationResult.Fail(ValidationReason.MissingDestination,
                    $"Where should the {request.TargetId} go?");
            if (id == request.TargetId)
                return ValidationResult.Fail(ValidationReason.DestinationUnavailable,
                    "An object can't go into itself.");

            var isZone = world.HasZone(id);
            var isObject = world.HasObject(id);
            if (Destination == DestinationRule.Zone ? !isZone : !(isZone || isObject))
                return ValidationResult.Fail(ValidationReason.UnknownDestination, $"I can't find '{id}'.");

            if (Destination == DestinationRule.Zone)
            {
                if (world.LocationOf(request.TargetId) == id)
                    return ValidationResult.Fail(ValidationReason.DestinationUnavailable, "It is already there.");
                if (!world.IsZoneAvailable(id))
                    return ValidationResult.Fail(ValidationReason.DestinationUnavailable, $"{id} is not available.");
            }

            return ValidationResult.Ok;
        }
    }
}
