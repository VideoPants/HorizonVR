using System.Collections;
using HorizonVR.Actions;
using HorizonVR.Core;
using UnityEngine;

namespace HorizonVR.Scenarios.Cooking
{
    /// <summary>Dropping this spoon on the bowl means "stir": <c>use spoon → bowl</c>, then a short wobble.</summary>
    [RequireComponent(typeof(TaskObject))]
    public sealed class StirWithSpoon : MonoBehaviour, IDropIntent
    {
        [SerializeField] string[] stirTargets = { CookingIds.Bowl };
        [SerializeField] float wobbleSeconds = 0.6f;

        ScenarioRuntime _runtime;

        public bool TryCreateRequest(string objectId, string zoneId, out ActionRequest request)
        {
            request = null;
            if (zoneId == null || System.Array.IndexOf(stirTargets, zoneId) < 0) return false;
            request = new ActionRequest(ActionVerb.Use, objectId, zoneId, ActionSource.User);
            return true;
        }

        void OnEnable()
        {
            _runtime = FindAnyObjectByType<ScenarioRuntime>();
            if (_runtime != null) _runtime.OutcomeProcessed += OnOutcome;
        }

        void OnDisable()
        {
            if (_runtime != null) _runtime.OutcomeProcessed -= OnOutcome;
        }

        void OnOutcome(ActionOutcomeRecord outcome)
        {
            var r = outcome.Request;
            if (!outcome.Accepted || r.Verb != ActionVerb.Use || r.TargetId != GetComponent<TaskObject>().Id) return;
            var registry = _runtime.GetComponent<SceneRegistry>();
            if (registry.TryGetObject(r.DestinationId, out var bowl)) StartCoroutine(Wobble(bowl.transform));
        }

        IEnumerator Wobble(Transform target)
        {
            var start = target.localRotation;
            for (var t = 0f; t < wobbleSeconds; t += Time.deltaTime)
            {
                target.localRotation = start * Quaternion.Euler(0f, Mathf.Sin(t * 40f) * 12f, 0f);
                yield return null;
            }

            target.localRotation = start;
        }
    }
}
