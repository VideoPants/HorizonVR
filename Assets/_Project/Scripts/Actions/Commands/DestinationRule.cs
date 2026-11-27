namespace HorizonVR.Actions
{
    public enum DestinationRule
    {
        /// <summary>The action takes no destination.</summary>
        None,

        /// <summary>The destination must be an available zone (surface, sink, container).</summary>
        Zone,

        /// <summary>The destination may be any object or zone (e.g. a tool applied to a bowl).</summary>
        ObjectOrZone,
    }
}
