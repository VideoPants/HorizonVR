using System.Collections.Generic;
using HorizonVR.Actions;
using HorizonVR.Backend.Contracts;
using HorizonVR.Core;
using HorizonVR.Scenarios;

namespace HorizonVR.Assistant
{
    /// <summary>Snapshot of the live scenario as the backend's <see cref="AssistantRequest"/> (D3 scene graph).</summary>
    public static class SceneStateBuilder
    {
        public static AssistantRequest Build(ScenarioRuntime runtime, string transcript, InputCondition condition,
            string pointedId = null, string gazedId = null, IEnumerable<ActionOutcomeRecord> lastOutcomes = null,
            IReadOnlyList<string> history = null)
        {
            var multimodal = condition == InputCondition.M;
            return new AssistantRequest
            {
                Input = new MultimodalInput
                {
                    Transcript = transcript,
                    PointedObjectId = multimodal ? pointedId : null,
                    GazedObjectId = multimodal ? gazedId : null,
                },
                Scene = BuildScene(runtime),
                LastOutcomes = lastOutcomes != null ? ContractMapper.ToOutcomes(lastOutcomes) : new List<ActionOutcome>(),
                History = history != null ? new List<string>(history) : new List<string>(),
                Condition = condition,
            };
        }

        public static SceneState BuildScene(ScenarioRuntime runtime)
        {
            var world = runtime.World;
            var progress = runtime.Progress;
            var scene = new SceneState
            {
                Scenario = ContractMapper.ToScenario(runtime.Definition != null ? runtime.Definition.scenarioKey : null),
                SceneVersion = world.Version,
                RecipeId = runtime.Recipe != null ? runtime.Recipe.id : null,
                CurrentStepId = progress?.Current?.id,
                StepInstruction = progress?.Current?.instruction,
                CompletedStepIds = progress != null ? new List<string>(progress.CompletedIds) : new List<string>(),
                Objects = new List<SceneObject>(),
                Destinations = new List<string>(),
                AvailableRecipes = Recipes(runtime.Definition),
                Procedure = ProcedureMapper.ToSpec(runtime.Recipe),
            };
            foreach (var o in world.Objects) scene.Objects.Add(ToSceneObject(o));
            foreach (var z in world.Zones)
                if (z.Enabled) scene.Destinations.Add(z.Id);
            return scene;
        }

        static SceneObject ToSceneObject(ObjectRecord o)
        {
            var state = new Dictionary<string, object>();
            foreach (var flag in o.Flags) state[flag] = true;
            foreach (var kv in o.Values) state[kv.Key] = kv.Value;
            return new SceneObject { Id = o.Id, Type = o.Type, Location = o.Location, State = state };
        }

        static List<RecipeSummary> Recipes(ScenarioDefinition definition)
        {
            var list = new List<RecipeSummary>();
            if (definition == null) return list;
            foreach (var r in definition.recipes)
            {
                if (r == null) continue;
                list.Add(new RecipeSummary
                {
                    Id = r.id,
                    Name = string.IsNullOrEmpty(r.displayName) ? r.id : r.displayName,
                    Ingredients = new List<string>(r.ingredientIds),
                    DietaryTags = new List<string>(r.dietaryTags),
                    Minutes = r.minutes,
                    Playable = r.playable,
                });
            }

            return list;
        }
    }
}
