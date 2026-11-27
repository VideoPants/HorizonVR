using System;
using System.Collections.Generic;
using System.Linq;

namespace HorizonVR.Core
{
    /// <summary>
    /// Authoritative task state (objects, zones, flags, version). Plain C#, so validation and step logic
    /// can be unit-tested without a scene; <see cref="SceneRegistry"/> mirrors it onto GameObjects.
    /// </summary>
    public sealed class WorldModel : IWorldState
    {
        readonly Dictionary<string, ObjectRecord> _objects = new Dictionary<string, ObjectRecord>();
        readonly Dictionary<string, ZoneRecord> _zones = new Dictionary<string, ZoneRecord>();

        public event Action<WorldChange> Changed;

        public int Version { get; private set; }
        public IReadOnlyCollection<ObjectRecord> Objects => _objects.Values;
        public IReadOnlyCollection<ZoneRecord> Zones => _zones.Values;

        public ObjectRecord AddObject(string id, string type, string location = null)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Object id is required", nameof(id));
            var record = new ObjectRecord(id, type, location);
            _objects[id] = record;
            Raise(new WorldChange(WorldChangeKind.ObjectAdded, id));
            return record;
        }

        public ZoneRecord AddZone(string id, int capacity = 0, bool enabled = true)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Zone id is required", nameof(id));
            var zone = new ZoneRecord(id, capacity, enabled);
            _zones[id] = zone;
            return zone;
        }

        public ObjectRecord GetObject(string id) =>
            id != null && _objects.TryGetValue(id, out var o) ? o : null;

        public ZoneRecord GetZone(string id) => id != null && _zones.TryGetValue(id, out var z) ? z : null;

        public bool HasObject(string id) => GetObject(id) != null;
        public bool HasZone(string id) => GetZone(id) != null;
        public bool HasFlag(string objectId, string flag) => GetObject(objectId)?.Has(flag) ?? false;
        public string LocationOf(string objectId) => GetObject(objectId)?.Location;
        public int CountIn(string zoneId) => _objects.Values.Count(o => o.Location == zoneId);

        public bool IsZoneAvailable(string zoneId)
        {
            var zone = GetZone(zoneId);
            return zone != null && zone.Enabled && (zone.Capacity == 0 || CountIn(zoneId) < zone.Capacity);
        }

        public void Move(string objectId, string zoneId)
        {
            var o = Require(objectId);
            if (o.Location == zoneId) return;
            o.Location = zoneId;
            Raise(new WorldChange(WorldChangeKind.ObjectMoved, objectId, zoneId));
        }

        public void SetFlag(string objectId, string flag, bool on = true)
        {
            var o = Require(objectId);
            var changed = on ? o.flags.Add(flag) : o.flags.Remove(flag);
            if (changed)
                Raise(new WorldChange(on ? WorldChangeKind.FlagSet : WorldChangeKind.FlagCleared, objectId, flag));
        }

        /// <summary>Clears a flag on every object (e.g. only one object can be held or selected).</summary>
        public void ClearFlagEverywhere(string flag)
        {
            foreach (var o in _objects.Values.Where(o => o.Has(flag)).ToList()) SetFlag(o.Id, flag, false);
        }

        public void SetValue(string objectId, string key, string value)
        {
            Require(objectId).values[key] = value;
            Raise(new WorldChange(WorldChangeKind.ValueSet, objectId, key));
        }

        public void SetZoneEnabled(string zoneId, bool enabled)
        {
            var zone = GetZone(zoneId) ?? throw new KeyNotFoundException($"Unknown zone '{zoneId}'");
            zone.Enabled = enabled;
        }

        public void BumpVersion()
        {
            Version++;
            Raise(new WorldChange(WorldChangeKind.VersionBumped));
        }

        ObjectRecord Require(string id) =>
            GetObject(id) ?? throw new KeyNotFoundException($"Unknown object '{id}'");

        void Raise(WorldChange change) => Changed?.Invoke(change);
    }
}
