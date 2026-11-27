using System;
using System.Collections.Generic;
using System.Globalization;
using HorizonVR.Actions;
using HorizonVR.Backend.Contracts;
using Wire = HorizonVR.Backend.Contracts;

namespace HorizonVR.Assistant
{
    /// <summary>Converts between wire contracts (backend JSON) and Unity action types.</summary>
    public static class ContractMapper
    {
        /// <summary>A proposed action as a Unity request; null when the verb is unknown to Unity.</summary>
        public static ActionRequest ToRequest(ActionElement action)
        {
            if (action == null || !ActionVerbs.TryParse(action.Action.ToString(), out var verb)) return null;
            var request = new ActionRequest(verb, action.TargetId, action.DestinationId, ActionSource.Assistant);
            if (action.Parameters != null)
                foreach (var kv in action.Parameters)
                    request.Parameters[kv.Key] = Convert.ToString(kv.Value, CultureInfo.InvariantCulture);
            return request;
        }

        public static ActionOutcome ToOutcome(ActionOutcomeRecord record)
        {
            Enum.TryParse(record.Request.Verb.ToString(), out ActionType type);
            Wire.ValidationReason? reason = null;
            if (!record.Accepted && Enum.TryParse(record.Result.Reason.ToString(), out Wire.ValidationReason parsed))
                reason = parsed;
            return new ActionOutcome
            {
                Accepted = record.Accepted,
                Action = new LastOutcomeAction
                {
                    Action = type,
                    TargetId = record.Request.TargetId,
                    DestinationId = record.Request.DestinationId,
                },
                Reason = reason,
                Message = record.Result.Message,
            };
        }

        public static List<ActionOutcome> ToOutcomes(IEnumerable<ActionOutcomeRecord> records)
        {
            var list = new List<ActionOutcome>();
            foreach (var r in records) list.Add(ToOutcome(r));
            return list;
        }

        public static Scenario ToScenario(string key) => key switch
        {
            "pc_assembly" => Scenario.PcAssembly,
            "basic_move" => Scenario.BasicMove,
            "cooking" => Scenario.Cooking,
            _ => Scenario.BasicMove, // new scenarios use the generic contract until the backend knows them
        };
    }
}
