namespace HorizonVR.Actions
{
    /// <summary>What happened to one request: sent to telemetry and to the next assistant turn.</summary>
    public sealed class ActionOutcomeRecord
    {
        public ActionOutcomeRecord(ActionRequest request, ValidationResult result, int sceneVersionAfter)
        {
            Request = request;
            Result = result;
            SceneVersionAfter = sceneVersionAfter;
        }

        public ActionRequest Request { get; }
        public ValidationResult Result { get; }
        public bool Accepted => Result.IsValid;
        public int SceneVersionAfter { get; }

        public override string ToString() => $"{Request} => {Result}";
    }
}
