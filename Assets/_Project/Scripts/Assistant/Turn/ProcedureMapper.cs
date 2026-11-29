using System;
using System.Collections.Generic;
using HorizonVR.Backend.Contracts;
using HorizonVR.Scenarios;
using Wire = HorizonVR.Backend.Contracts;

namespace HorizonVR.Assistant
{
    /// <summary>
    /// The running recipe's rules (steps, gates, effects) as the wire <see cref="ProcedureSpec"/>, so the backend
    /// agent can check its plan exactly like <c>RecipeRules</c> will and add prerequisite steps itself.
    /// </summary>
    public static class ProcedureMapper
    {
        public static ProcedureSpec ToSpec(RecipeDefinition recipe)
        {
            if (recipe == null) return null;
            var spec = new ProcedureSpec { Id = recipe.id, Steps = new List<StepSpec>(), Effects = new List<EffectSpec>() };
            foreach (var s in recipe.steps)
            {
                if (s == null) continue;
                var step = new StepSpec
                {
                    Id = s.id,
                    Instruction = s.instruction,
                    Requires = new List<string>(s.requiresStepIds),
                    CompleteWhen = new List<ConditionSpec>(),
                    Gates = new List<GateSpec>(),
                };
                foreach (var c in s.completeWhen) if (c != null) step.CompleteWhen.Add(Condition(c));
                foreach (var g in s.gates)
                {
                    var pattern = g != null ? Pattern(g.pattern) : null;
                    if (pattern == null) continue;
                    step.Gates.Add(new GateSpec
                    {
                        Pattern = pattern,
                        RequiredTargetFlag = Empty(g.requiredTargetFlag),
                        FailMessage = Empty(g.failMessage),
                    });
                }

                spec.Steps.Add(step);
            }

            foreach (var e in recipe.effects)
            {
                var pattern = e != null ? Pattern(e.pattern) : null;
                if (pattern == null || string.IsNullOrEmpty(e.flag)) continue;
                spec.Effects.Add(new EffectSpec
                {
                    Pattern = pattern,
                    Flag = e.flag,
                    Subject = e.subject == Scenarios.EffectSubject.Destination
                        ? Wire.EffectSubject.Destination
                        : Wire.EffectSubject.Target,
                });
            }

            return spec;
        }

        static ActionPatternSpec Pattern(ActionPattern p)
        {
            if (p == null || !Enum.TryParse(p.verb.ToString(), out ActionType type)) return null;
            return new ActionPatternSpec
            {
                Action = type,
                TargetIds = p.targetIds != null ? new List<string>(p.targetIds) : new List<string>(),
                DestinationId = Empty(p.destinationId),
            };
        }

        static ConditionSpec Condition(StepCondition c) => new ConditionSpec
        {
            Kind = c.kind switch
            {
                Scenarios.ConditionKind.ObjectsInZone => Wire.ConditionKind.InZone,
                Scenarios.ConditionKind.ObjectsHaveFlag => Wire.ConditionKind.HasFlag,
                _ => Wire.ConditionKind.LacksFlag,
            },
            ObjectIds = c.objectIds != null ? new List<string>(c.objectIds) : new List<string>(),
            ZoneId = Empty(c.zoneId),
            Flag = Empty(c.flag),
        };

        static string Empty(string s) => string.IsNullOrEmpty(s) ? null : s;
    }
}
