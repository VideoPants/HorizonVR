using System;

namespace HorizonVR.Interaction
{
    /// <summary>
    /// What the user did with their own hands. The scenario runtime turns these into ActionRequests so manual
    /// moves pass the same validator as assistant proposals (one source of truth for task state).
    /// </summary>
    public static class UserInteractionEvents
    {
        /// <summary>objectId, zoneId (null when dropped outside any zone).</summary>
        public static event Action<string, string> DropRequested;

        public static event Action<string> GrabStarted;

        /// <summary>targetId: the user confirms a result (e.g. pressed the "Done" button next to the bowl).</summary>
        public static event Action<string> ConfirmRequested;

        public static void RaiseDrop(string objectId, string zoneId) => DropRequested?.Invoke(objectId, zoneId);
        public static void RaiseGrab(string objectId) => GrabStarted?.Invoke(objectId);
        public static void RaiseConfirm(string targetId) => ConfirmRequested?.Invoke(targetId);
    }
}
