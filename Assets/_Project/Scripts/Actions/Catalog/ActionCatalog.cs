using System;
using System.Collections.Generic;
using UnityEngine;

namespace HorizonVR.Actions
{
    /// <summary>Which shared actions a scenario allows and on which object types (data, not code).</summary>
    [CreateAssetMenu(menuName = "HorizonVR/Action Catalog", fileName = "ActionCatalog")]
    public sealed class ActionCatalog : ScriptableObject
    {
        [SerializeField] List<CatalogEntry> entries = new List<CatalogEntry>();

        public IReadOnlyList<CatalogEntry> Entries => entries;

        public CatalogEntry Find(ActionVerb verb) => entries.Find(e => e.verb == verb);
        public bool IsEnabled(ActionVerb verb) => Find(verb)?.enabled ?? false;
        public bool Allows(ActionVerb verb, string objectType) => Find(verb)?.Allows(objectType) ?? false;

        public CatalogEntry Add(ActionVerb verb, params string[] allowedTypes)
        {
            entries.RemoveAll(e => e.verb == verb);
            var entry = new CatalogEntry { verb = verb, allowedTargetTypes = allowedTypes ?? new string[0] };
            entries.Add(entry);
            return entry;
        }

        /// <summary>All verbs enabled for any type; <c>use</c> only for tools. Good default for new scenarios.</summary>
        public static ActionCatalog CreateDefault()
        {
            var catalog = CreateInstance<ActionCatalog>();
            foreach (ActionVerb verb in Enum.GetValues(typeof(ActionVerb)))
                catalog.Add(verb);
            catalog.Add(ActionVerb.Use, "spoon", "tool");
            return catalog;
        }
    }
}
