using System;
using HorizonVR.Core;
using UnityEngine;

namespace HorizonVR.Scenarios
{
    /// <summary>A fact about the world that must hold, e.g. "KT01, KC01, KL01 are in KB01_Bowl".</summary>
    [Serializable]
    public sealed class StepCondition
    {
        public ConditionKind kind;
        public string[] objectIds = new string[0];

        [Tooltip("ObjectsInZone only")]
        public string zoneId;

        [Tooltip("ObjectsHaveFlag / ObjectsLackFlag only")]
        public string flag;

        public static StepCondition InZone(string zone, params string[] objects) =>
            new StepCondition { kind = ConditionKind.ObjectsInZone, zoneId = zone, objectIds = objects };

        public static StepCondition HaveFlag(string flagName, params string[] objects) =>
            new StepCondition { kind = ConditionKind.ObjectsHaveFlag, flag = flagName, objectIds = objects };

        public static StepCondition LackFlag(string flagName, params string[] objects) =>
            new StepCondition { kind = ConditionKind.ObjectsLackFlag, flag = flagName, objectIds = objects };

        public bool Evaluate(IWorldState world)
        {
            if (objectIds == null || objectIds.Length == 0) return false;
            foreach (var id in objectIds)
            {
                if (!world.HasObject(id) || !Holds(id, world)) return false;
            }

            return true;
        }

        bool Holds(string id, IWorldState world)
        {
            switch (kind)
            {
                case ConditionKind.ObjectsInZone: return world.LocationOf(id) == zoneId;
                case ConditionKind.ObjectsHaveFlag: return world.HasFlag(id, flag);
                case ConditionKind.ObjectsLackFlag: return !world.HasFlag(id, flag);
                default: return false;
            }
        }

        public override string ToString()
        {
            var ids = string.Join(", ", objectIds ?? new string[0]);
            switch (kind)
            {
                case ConditionKind.ObjectsInZone: return $"{ids} in {zoneId}";
                case ConditionKind.ObjectsHaveFlag: return $"{ids} {flag}";
                default: return $"{ids} not {flag}";
            }
        }
    }
}
