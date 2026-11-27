namespace HorizonVR.Actions
{
    public readonly struct ValidationResult
    {
        ValidationResult(ValidationReason reason, string message)
        {
            Reason = reason;
            Message = message;
        }

        public static ValidationResult Ok => new ValidationResult(ValidationReason.None, null);

        public static ValidationResult Fail(ValidationReason reason, string message) =>
            new ValidationResult(reason, message);

        public bool IsValid => Reason == ValidationReason.None;
        public ValidationReason Reason { get; }

        /// <summary>Short explanation the avatar can say, e.g. "Rinse the tomato first."</summary>
        public string Message { get; }

        public override string ToString() => IsValid ? "ok" : $"{Reason.ToWire()}: {Message}";
    }
}
