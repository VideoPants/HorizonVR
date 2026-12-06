namespace HorizonVR.Core
{
    /// <summary>A place objects can be moved to: a surface, the sink, or a container such as the bowl.</summary>
    public sealed class ZoneRecord
    {
        public ZoneRecord(string id, int capacity = 0, bool enabled = true)
        {
            Id = id;
            Capacity = capacity;
            Enabled = enabled;
        }

        public string Id { get; }

        /// <summary>Maximum number of objects; 0 means unlimited.</summary>
        public int Capacity { get; }

        public bool Enabled { get; internal set; }
    }
}
