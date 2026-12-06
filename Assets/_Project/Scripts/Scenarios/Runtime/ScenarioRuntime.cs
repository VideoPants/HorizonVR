using System;
using HorizonVR.Actions;
using HorizonVR.Core;
using HorizonVR.Interaction;
using UnityEngine;

namespace HorizonVR.Scenarios
{
    /// <summary>
    /// Per-scenario composition root: builds the world from the scene, wires catalogue + commands + recipe rules
    /// into one <see cref="ActionExecutor"/>, routes the user's own drops through it and tracks step progress.
    /// </summary>
    [RequireComponent(typeof(SceneRegistry))]
    public sealed class ScenarioRuntime : MonoBehaviour
    {
        [SerializeField] ScenarioDefinition scenario;
        [SerializeField, Tooltip("Empty = the scenario's default recipe")] string recipeId;
        [SerializeField] bool logOutcomes = true;

        SceneRegistry _registry;
        string _currentStepId;

        /// <summary>The runtime of the loaded scenario (one scenario at a time), or null in the hub.</summary>
        public static ScenarioRuntime Active { get; private set; }

        /// <summary>Raised when a scenario runtime starts or goes away (argument null = no scenario).</summary>
        public static event Action<ScenarioRuntime> ActiveChanged;

        public event Action<StepProgress> ProgressChanged;

        /// <summary>Every executed or refused request (assistant or user): feedback, telemetry.</summary>
        public event Action<ActionOutcomeRecord> OutcomeProcessed;

        /// <summary>Raised once the world and executor exist (listeners can then read World/Progress).</summary>
        public event Action<ScenarioRuntime> Initialised;

        public bool IsInitialised => Executor != null;

        public ScenarioDefinition Definition => scenario;
        public RecipeDefinition Recipe { get; private set; }
        public ActionExecutor Executor { get; private set; }
        public StepProgress Progress { get; private set; }
        public WorldModel World => _registry.World;

        void Awake() => _registry = GetComponent<SceneRegistry>();

        void OnEnable()
        {
            UserInteractionEvents.DropRequested += OnUserDrop;
            UserInteractionEvents.GrabStarted += OnUserGrab;
            UserInteractionEvents.ConfirmRequested += OnUserConfirm;
        }

        void OnDisable()
        {
            UserInteractionEvents.DropRequested -= OnUserDrop;
            UserInteractionEvents.GrabStarted -= OnUserGrab;
            UserInteractionEvents.ConfirmRequested -= OnUserConfirm;
            if (_registry != null && _registry.World != null) _registry.World.Changed -= OnWorldChanged;
        }

        void Start()
        {
            if (!IsInitialised) Initialise();
        }

        public void Initialise()
        {
            if (Executor != null) Executor.Processed -= OnProcessed;
            if (_registry.World != null) _registry.World.Changed -= OnWorldChanged;
            _registry.Rebuild();
            Recipe = scenario == null ? null :
                string.IsNullOrEmpty(recipeId) ? scenario.defaultRecipe : scenario.FindRecipe(recipeId);
            var catalog = scenario != null && scenario.catalog != null ? scenario.catalog : ActionCatalog.CreateDefault();
            IActionRules rules = Recipe != null ? new RecipeRules(Recipe) : NoActionRules.Instance;

            Executor = new ActionExecutor(catalog, CommandSet.CreateDefault(), rules);
            Executor.Processed += OnProcessed;
            _registry.World.Changed += OnWorldChanged;
            Refresh(force: true);
            Initialised?.Invoke(this);
            if (Active != this)
            {
                Active = this;
                ActiveChanged?.Invoke(this);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() // Domain Reload is off: statics survive between play sessions
        {
            Active = null;
            ActiveChanged = null;
        }

        void OnDestroy()
        {
            if (Active != this) return;
            Active = null;
            ActiveChanged?.Invoke(null);
        }

        void OnUserDrop(string objectId, string zoneId)
        {
            if (Executor == null || !World.HasObject(objectId)) return;
            if (zoneId == null || zoneId == World.LocationOf(objectId))
            {
                World.SetFlag(objectId, ObjectFlags.Held, false);
                _registry.Restore(objectId); // put back where it was; nothing to validate
                return;
            }

            var request = new ActionRequest(ActionVerb.Move, objectId, zoneId, ActionSource.User);
            if (_registry.TryGetObject(objectId, out var taskObject) &&
                taskObject.TryGetComponent<IDropIntent>(out var intent) &&
                intent.TryCreateRequest(objectId, zoneId, out var custom))
                request = custom;

            var outcome = Executor.Execute(request, World);
            if (!outcome.Accepted || request.Verb != ActionVerb.Move) _registry.Restore(objectId);
        }

        void OnUserGrab(string objectId)
        {
            if (Executor != null && World.HasObject(objectId))
                Executor.Execute(new ActionRequest(ActionVerb.Hold, objectId, null, ActionSource.User), World);
        }

        void OnUserConfirm(string targetId)
        {
            if (Executor != null)
                Executor.Execute(new ActionRequest(ActionVerb.Confirm, targetId, null, ActionSource.User), World);
        }

        void OnWorldChanged(WorldChange change)
        {
            if (change.Kind == WorldChangeKind.VersionBumped) Refresh(force: false);
        }

        void Refresh(bool force)
        {
            if (Recipe == null) return;
            Progress = StepEvaluator.Evaluate(Recipe, World);
            var stepId = Progress.Current != null ? Progress.Current.id : null;
            if (!force && stepId == _currentStepId) return;
            _currentStepId = stepId;
            ProgressChanged?.Invoke(Progress);
        }

        void OnProcessed(ActionOutcomeRecord outcome)
        {
            if (logOutcomes) Debug.Log($"[ScenarioRuntime] {outcome.Request.Source}: {outcome}", this);
            OutcomeProcessed?.Invoke(outcome);
        }
    }
}
