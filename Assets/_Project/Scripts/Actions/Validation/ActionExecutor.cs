using System;
using System.Collections.Generic;
using HorizonVR.Core;

namespace HorizonVR.Actions
{
    /// <summary>Runs only validated requests, applies scenario effects, bumps the scene version.</summary>
    public sealed class ActionExecutor
    {
        readonly ActionValidator _validator;
        readonly CommandSet _commands;
        readonly IActionRules _rules;

        public ActionExecutor(ActionCatalog catalog, CommandSet commands, IActionRules rules = null)
        {
            _commands = commands;
            _rules = rules ?? NoActionRules.Instance;
            _validator = new ActionValidator(catalog, commands, _rules);
        }

        /// <summary>Raised after every request, accepted or not (telemetry, avatar feedback).</summary>
        public event Action<ActionOutcomeRecord> Processed;

        public ActionValidator Validator => _validator;

        public ActionOutcomeRecord Execute(ActionRequest request, WorldModel world)
        {
            var result = _validator.Validate(request, world);
            if (result.IsValid)
            {
                _commands.TryGet(request.Verb, out var command);
                command.Execute(request, world);
                _rules.Apply(request, world);
                world.BumpVersion();
            }

            var outcome = new ActionOutcomeRecord(request, result, world.Version);
            Processed?.Invoke(outcome);
            return outcome;
        }

        /// <summary>
        /// Executes one assistant reply. Staleness is checked once against the reply's scene version, because
        /// each executed action bumps the version; later actions are then validated against the live state.
        /// </summary>
        public List<ActionOutcomeRecord> ExecuteReply(IReadOnlyList<ActionRequest> requests, int replySceneVersion,
            WorldModel world)
        {
            var outcomes = new List<ActionOutcomeRecord>(requests.Count);
            var stale = replySceneVersion != world.Version;
            foreach (var request in requests)
            {
                if (stale)
                {
                    var result = ValidationResult.Fail(ValidationReason.StaleSceneVersion,
                        "The scene changed since that suggestion.");
                    var outcome = new ActionOutcomeRecord(request, result, world.Version);
                    Processed?.Invoke(outcome);
                    outcomes.Add(outcome);
                    continue;
                }

                request.ExpectedSceneVersion = null;
                outcomes.Add(Execute(request, world));
            }

            return outcomes;
        }
    }
}
