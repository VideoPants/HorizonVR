using System;
using System.Collections.Generic;
using HorizonVR.Core;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace HorizonVR.Interaction
{
    /// <summary>
    /// Condition M input: the task object either controller's XRI ray points at (near-far, ray or simulated ray
    /// interactors; hovered interactables first, then a physics ray along the interactor's cast origin, so
    /// non-grabbable objects such as the sink count too). Keeps a short <see cref="TargetHistory"/> so a turn
    /// resolves "this/that" against what was pointed at while the user spoke.
    /// </summary>
    public sealed class PointingProvider : MonoBehaviour
    {
        [SerializeField, Tooltip("Ray interactors to read; every near-far / ray interactor in the scene is added too (both hands)")]
        List<XRBaseInteractor> interactors = new List<XRBaseInteractor>();

        [SerializeField, HideInInspector, Tooltip("Pre-list field (the rig prefab's right hand); merged into the list")]
        XRBaseInteractor interactor;

        [SerializeField, Tooltip("Show a reticle + name label on what is pointed at")] bool showCue = true;
        [SerializeField] float maxDistance = 10f;
        [SerializeField, Tooltip("Samples per second kept for utterance-window resolution")] float sampleRate = 20f;

        readonly TargetHistory _history = new TargetHistory();
        string _simulatedId;
        float _simulatedUntil;
        float _nextSample;
        Vector3 _hit;
        XRBaseInteractor _by;
        float _nextScan;

        /// <summary>What is pointed at right now (null = nothing).</summary>
        public string PointedObjectId { get; private set; }

        /// <summary>World point the pointing ray hits on <see cref="PointedObjectId"/>.</summary>
        public Vector3 PointedHit { get; private set; }

        /// <summary>The interactor currently pointing (for a cue at its ray end).</summary>
        public XRBaseInteractor PointingInteractor { get; private set; }

        /// <summary>Raised when the pointed object changes (null = pointing at nothing).</summary>
        public event Action<string> PointedChanged;

        public TargetHistory History => _history;

        /// <summary>Debug/tests: report <paramref name="id"/> as pointed at for <paramref name="seconds"/> (recorded in the history now).</summary>
        public void Simulate(string id, float seconds)
        {
            _simulatedId = id;
            _simulatedUntil = Time.unscaledTime + seconds;
            PointedObjectId = id;
            foreach (var o in FindObjectsByType<TaskObject>(FindObjectsSortMode.None))
                if (o.Id == id) PointedHit = o.transform.position;
            _history.Record(Time.unscaledTime, id);
        }

        public void SetInteractor(XRBaseInteractor value)
        {
            interactors.Clear();
            if (value != null) interactors.Add(value);
        }

        public void AddInteractor(XRBaseInteractor value)
        {
            if (value != null && !interactors.Contains(value)) interactors.Add(value);
        }

        /// <summary>The object pointed at during an utterance (see <see cref="TargetHistory.Resolve"/>).</summary>
        public string TargetDuring(float start, float end) => _history.Resolve(start, end) ?? PointedObjectId;

        void Awake()
        {
            AddInteractor(interactor);
            if (showCue && GetComponent<PointingCue>() == null) gameObject.AddComponent<PointingCue>();
        }

        void Update()
        {
            if (Time.unscaledTime >= _nextScan) { _nextScan = Time.unscaledTime + 2f; ScanForInteractors(); }
            var simulated = Time.unscaledTime < _simulatedUntil;
            var id = simulated ? _simulatedId : Sample(out _hit, out _by);
            var hit = simulated ? PointedHit : _hit;
            var by = simulated ? null : _by;
            PointedHit = hit;
            PointingInteractor = by;
            if (id != PointedObjectId)
            {
                PointedObjectId = id;
                PointedChanged?.Invoke(id);
            }

            if (Time.unscaledTime >= _nextSample)
            {
                _nextSample = Time.unscaledTime + 1f / Mathf.Max(1f, sampleRate);
                _history.Record(Time.unscaledTime, id);
            }
        }

        void ScanForInteractors()
        {
            interactors.RemoveAll(i => i == null); // both hands: add any ray-capable interactor not listed yet
            foreach (var i in FindObjectsByType<NearFarInteractor>(FindObjectsSortMode.None)) AddInteractor(i);
            foreach (var i in FindObjectsByType<XRRayInteractor>(FindObjectsSortMode.None)) AddInteractor(i);
        }

        /// <summary>The first active interactor (either hand) that targets a task object.</summary>
        string Sample(out Vector3 hitPoint, out XRBaseInteractor by)
        {
            hitPoint = default;
            by = null;
            foreach (var interactor in interactors)
            {
                if (interactor == null || !interactor.isActiveAndEnabled) continue;
                var id = Targeted(interactor, out hitPoint);
                if (id == null) continue;
                by = interactor;
                return id;
            }

            return null;
        }

        string Targeted(XRBaseInteractor interactor, out Vector3 hitPoint)
        {
            hitPoint = default;
            foreach (var hovered in interactor.interactablesHovered)
            {
                var id = IdOf(hovered.transform);
                if (id == null) continue;
                hitPoint = hovered.transform.position;
                return id;
            }

            if (interactor is XRRayInteractor ray && ray.TryGetCurrent3DRaycastHit(out var rayHit))
            {
                hitPoint = rayHit.point;
                return IdOf(rayHit.transform);
            }

            var origin = interactor is NearFarInteractor nf && nf.farInteractionCaster != null
                ? nf.farInteractionCaster.effectiveCastOrigin
                : interactor is XRRayInteractor r && r.rayOriginTransform != null ? r.rayOriginTransform : interactor.transform;
            if (origin == null || !Physics.Raycast(origin.position, origin.forward, out var hit, maxDistance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                return null;
            hitPoint = hit.point;
            return IdOf(hit.collider.transform);
        }

        static string IdOf(Transform t)
        {
            var taskObject = t != null ? t.GetComponentInParent<TaskObject>() : null;
            return taskObject != null ? taskObject.Id : null;
        }
    }
}
