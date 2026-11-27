namespace HorizonVR.Actions
{
    /// <summary>Why a proposal was refused. Mirrors horizonvr_contracts.ValidationReason (snake_case on the wire).</summary>
    public enum ValidationReason
    {
        None,
        UnknownAction,
        UnknownTarget,
        NotAllowedForTarget,
        MissingDestination,
        UnknownDestination,
        DestinationUnavailable,
        PreconditionFailed,
        WrongStep,
        StaleSceneVersion,
    }

    public static class ValidationReasons
    {
        public static string ToWire(this ValidationReason reason)
        {
            switch (reason)
            {
                case ValidationReason.None: return null;
                case ValidationReason.UnknownAction: return "unknown_action";
                case ValidationReason.UnknownTarget: return "unknown_target";
                case ValidationReason.NotAllowedForTarget: return "not_allowed_for_target";
                case ValidationReason.MissingDestination: return "missing_destination";
                case ValidationReason.UnknownDestination: return "unknown_destination";
                case ValidationReason.DestinationUnavailable: return "destination_unavailable";
                case ValidationReason.PreconditionFailed: return "precondition_failed";
                case ValidationReason.WrongStep: return "wrong_step";
                case ValidationReason.StaleSceneVersion: return "stale_scene_version";
                default: return reason.ToString();
            }
        }
    }
}
