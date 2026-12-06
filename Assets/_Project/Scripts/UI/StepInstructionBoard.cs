using HorizonVR.Actions;
using HorizonVR.Scenarios;
using UnityEngine;

namespace HorizonVR.UI
{
    /// <summary>
    /// World-space board: the current step and why the user's own action was refused.
    /// Uses legacy TextMesh, so no extra font assets are needed.
    /// </summary>
    public sealed class StepInstructionBoard : MonoBehaviour
    {
        [SerializeField] ScenarioRuntime runtime;
        [SerializeField] TextMesh stepText;
        [SerializeField] TextMesh feedbackText;
        [SerializeField] Color refusedColor = new Color(1f, 0.55f, 0.35f);
        [SerializeField] Color doneColor = new Color(0.55f, 0.95f, 0.6f);

        public void Configure(ScenarioRuntime scenarioRuntime, TextMesh step, TextMesh feedback)
        {
            runtime = scenarioRuntime;
            stepText = step;
            feedbackText = feedback;
        }

        void OnEnable()
        {
            if (runtime == null) runtime = FindAnyObjectByType<ScenarioRuntime>();
            if (runtime == null) return;
            runtime.ProgressChanged += ShowStep;
            runtime.OutcomeProcessed += ShowOutcome;
            if (runtime.IsInitialised) ShowStep(runtime.Progress);
        }

        void OnDisable()
        {
            if (runtime == null) return;
            runtime.ProgressChanged -= ShowStep;
            runtime.OutcomeProcessed -= ShowOutcome;
        }

        void ShowStep(StepProgress progress)
        {
            if (stepText == null || runtime.Recipe == null || progress == null) return;
            var total = runtime.Recipe.steps.Count;
            stepText.text = progress.Current == null
                ? $"{runtime.Recipe.displayName}: done!"
                : $"Step {progress.CompletedIds.Count + 1}/{total}\n{progress.Current.instruction}" + Hint(progress.Current);
            if (progress.IsComplete) Say("Well done, the bowl is ready.", doneColor);
        }

        static string Hint(StepDefinition step) =>
            string.IsNullOrEmpty(step.hint) ? string.Empty : $"\n<i>{step.hint}</i>";

        void ShowOutcome(ActionOutcomeRecord outcome)
        {
            if (outcome.Accepted || outcome.Request.Source != ActionSource.User) return;
            if (outcome.Result.Reason == ValidationReason.DestinationUnavailable) return; // e.g. dropped where it already was
            Say(outcome.Result.Message, refusedColor);
        }

        void Say(string message, Color color)
        {
            if (feedbackText == null) return;
            feedbackText.text = message;
            feedbackText.color = color;
            CancelInvoke(nameof(Clear));
            Invoke(nameof(Clear), 6f);
        }

        void Clear()
        {
            if (feedbackText != null) feedbackText.text = string.Empty;
        }
    }
}
