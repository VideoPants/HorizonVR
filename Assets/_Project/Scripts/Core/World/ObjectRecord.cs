using System.Collections.Generic;

namespace HorizonVR.Core
{
    /// <summary>One task object in the world model. Change it only through <see cref="WorldModel"/>.</summary>
    public sealed class ObjectRecord
    {
        internal readonly HashSet<string> flags = new HashSet<string>();
        internal readonly Dictionary<string, string> values = new Dictionary<string, string>();

        public ObjectRecord(string id, string type, string location)
        {
            Id = id;
            Type = type;
            Location = location;
        }

        /// <summary>Stable scene ID, e.g. KB01_Bowl.</summary>
        public string Id { get; }

        /// <summary>Object kind used by the action catalogue, e.g. bowl, spoon, vegetable.</summary>
        public string Type { get; }

        /// <summary>ID of the zone (or container object) the object is in; null when loose.</summary>
        public string Location { get; internal set; }

        public IEnumerable<string> Flags => flags;
        public IReadOnlyDictionary<string, string> Values => values;

        public bool Has(string flag) => flags.Contains(flag);
    }
}
