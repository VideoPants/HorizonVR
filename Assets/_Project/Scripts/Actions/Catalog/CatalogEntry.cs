using System;
using UnityEngine;

namespace HorizonVR.Actions
{
    [Serializable]
    public sealed class CatalogEntry
    {
        public ActionVerb verb;
        public bool enabled = true;

        [Tooltip("Object types this action may target. Empty = any type.")]
        public string[] allowedTargetTypes = new string[0];

        public bool Allows(string objectType) =>
            allowedTargetTypes == null || allowedTargetTypes.Length == 0 ||
            Array.IndexOf(allowedTargetTypes, objectType) >= 0;
    }
}
