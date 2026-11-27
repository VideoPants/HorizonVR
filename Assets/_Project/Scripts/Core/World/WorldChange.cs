namespace HorizonVR.Core
{
    public enum WorldChangeKind
    {
        ObjectAdded,
        ObjectMoved,
        FlagSet,
        FlagCleared,
        ValueSet,
        VersionBumped,
    }

    /// <summary>Notification raised by <see cref="WorldModel"/> after every change.</summary>
    public readonly struct WorldChange
    {
        public WorldChange(WorldChangeKind kind, string objectId = null, string key = null)
        {
            Kind = kind;
            ObjectId = objectId;
            Key = key;
        }

        public WorldChangeKind Kind { get; }
        public string ObjectId { get; }

        /// <summary>The flag/value name, or the new zone ID for <see cref="WorldChangeKind.ObjectMoved"/>.</summary>
        public string Key { get; }

        public override string ToString() => $"{Kind} {ObjectId} {Key}";
    }
}
