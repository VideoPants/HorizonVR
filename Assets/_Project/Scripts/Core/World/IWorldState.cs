using System.Collections.Generic;

namespace HorizonVR.Core
{
    /// <summary>Read-only view of the scene graph used by validators and step evaluation.</summary>
    public interface IWorldState
    {
        /// <summary>Monotonic scene version; lets Unity reject stale assistant proposals.</summary>
        int Version { get; }

        IReadOnlyCollection<ObjectRecord> Objects { get; }
        IReadOnlyCollection<ZoneRecord> Zones { get; }

        ObjectRecord GetObject(string id);
        ZoneRecord GetZone(string id);
        bool HasObject(string id);
        bool HasZone(string id);
        bool HasFlag(string objectId, string flag);
        string LocationOf(string objectId);
        int CountIn(string zoneId);
        bool IsZoneAvailable(string zoneId);
    }
}
