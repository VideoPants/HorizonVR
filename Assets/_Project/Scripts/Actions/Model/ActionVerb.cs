using System;

namespace HorizonVR.Actions
{
    /// <summary>Shared action catalogue (D3 Table 16, 5.1) plus <c>use</c>. Wire names are lower-case.</summary>
    public enum ActionVerb
    {
        Select,
        Highlight,
        Move,
        Rotate,
        Inspect,
        Hold,
        Demonstrate,
        Confirm,
        Use,
    }

    public static class ActionVerbs
    {
        public static string ToWire(this ActionVerb verb) => verb.ToString().ToLowerInvariant();

        public static bool TryParse(string wire, out ActionVerb verb) =>
            Enum.TryParse(wire?.Trim(), true, out verb) && Enum.IsDefined(typeof(ActionVerb), verb);
    }
}
