using System.Globalization;
using HorizonVR.Core;

namespace HorizonVR.Actions
{
    /// <summary>Rotates the target about its up axis. Optional parameter <c>degrees</c> (default 90).</summary>
    public sealed class RotateCommand : CommandBase
    {
        public const string DegreesKey = "degrees";
        public const string RotationValue = "rotation_deg";

        public override ActionVerb Verb => ActionVerb.Rotate;

        protected override ValidationResult ValidateSpecific(ActionRequest request, IWorldState world) =>
            !request.Parameters.TryGetValue(DegreesKey, out var raw) || TryParse(raw, out _)
                ? ValidationResult.Ok
                : ValidationResult.Fail(ValidationReason.NotAllowedForTarget, $"'{raw}' is not an angle.");

        public override void Execute(ActionRequest request, WorldModel world)
        {
            var delta = request.Parameters.TryGetValue(DegreesKey, out var raw) && TryParse(raw, out var d) ? d : 90f;
            var current = world.GetObject(request.TargetId).Values.TryGetValue(RotationValue, out var r) &&
                          TryParse(r, out var c) ? c : 0f;
            var next = ((current + delta) % 360f + 360f) % 360f;
            world.SetValue(request.TargetId, RotationValue, next.ToString(CultureInfo.InvariantCulture));
        }

        static bool TryParse(string raw, out float value) =>
            float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
    }
}
