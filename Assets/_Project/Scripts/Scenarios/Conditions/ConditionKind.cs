namespace HorizonVR.Scenarios
{
    public enum ConditionKind
    {
        /// <summary>Every listed object is located in <c>zoneId</c> (a zone or a container object).</summary>
        ObjectsInZone,

        /// <summary>Every listed object has <c>flag</c>.</summary>
        ObjectsHaveFlag,

        /// <summary>No listed object has <c>flag</c>.</summary>
        ObjectsLackFlag,
    }
}
