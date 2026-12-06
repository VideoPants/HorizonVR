using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

namespace HorizonVR.Interaction
{
    /// <summary>A pressable "Done" button (controller or simulated click) that confirms a target's result.</summary>
    [RequireComponent(typeof(XRSimpleInteractable))]
    public sealed class ConfirmButton : MonoBehaviour
    {
        [SerializeField, Tooltip("What is being confirmed, e.g. KB01_Bowl")]
        string targetId;

        [SerializeField, Tooltip("Optional: moves down briefly when pressed")]
        Transform cap;

        XRSimpleInteractable _interactable;
        Vector3 _capRest;

        public string TargetId => targetId;

        void Awake()
        {
            _interactable = GetComponent<XRSimpleInteractable>();
            if (cap != null) _capRest = cap.localPosition;
        }
        void OnEnable() => _interactable.selectEntered.AddListener(OnPressed);
        void OnDisable() => _interactable.selectEntered.RemoveListener(OnPressed);

        public void Configure(string target, Transform pressCap)
        {
            targetId = target;
            cap = pressCap;
        }

        public void Press()
        {
            if (cap != null) cap.localPosition = _capRest + new Vector3(0f, -0.004f, 0f);
            UserInteractionEvents.RaiseConfirm(targetId);
            CancelInvoke(nameof(Release));
            Invoke(nameof(Release), 0.2f);
        }

        void OnPressed(SelectEnterEventArgs args) => Press();

        void Release()
        {
            if (cap != null) cap.localPosition = _capRest;
        }
    }
}
