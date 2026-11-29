using System.Collections.Generic;
using HorizonVR.Scenarios;
using HorizonVR.Platform;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HorizonVR.UI
{
    /// <summary>
    /// Scenario selector ("level select"). In the hub: a world-space menu built from the <see cref="ScenarioCatalog"/>
    /// (click / controller ray, or keys 1–9). In a scenario: a small "Menu" button that follows the view
    /// (or the Back action: Esc, Y, left Menu) returns to the hub. Lives in the base scene next to the <see cref="ScenarioLoader"/>.
    /// </summary>
    public sealed class ScenarioMenu : MonoBehaviour
    {
        [SerializeField] ScenarioCatalog catalog;
        [SerializeField, Tooltip("Hub menu position relative to this transform")] Vector3 menuOffset = new Vector3(0f, 1.45f, 1.4f);
        [SerializeField, Tooltip("Optional: another action; empty = HorizonVR/Back (Esc, Y, left Menu button)")]
        InputActionReference backAction;

        InputAction _back;

        static string HubHint => HorizonControls.InHeadset ? "Point with a controller and pull the trigger." : "Point and click, or press 1–9.";

        readonly List<ScenarioDefinition> _entries = new List<ScenarioDefinition>();
        RectTransform _menu, _exit;
        Text _status;

        public bool MenuVisible => _menu != null && _menu.gameObject.activeSelf;
        public bool ExitVisible => _exit != null && _exit.gameObject.activeSelf;
        public IReadOnlyList<ScenarioDefinition> Entries => _entries;

        void Awake()
        {
            WorldPanel.EnsureEventSystem(transform);
            if (catalog == null) catalog = ScenarioLoader.Catalog;
            BuildMenu();
            BuildExitButton();
            Show(ScenarioLoader.CurrentScenario);
        }

        void OnEnable() => ScenarioLoader.ScenarioChanged += Show;
        void OnDisable() => ScenarioLoader.ScenarioChanged -= Show;

        void BuildMenu()
        {
            _menu = WorldPanel.Create("ScenarioMenu_Canvas", transform, new Vector2(900, 620));
            _menu.localPosition = menuOffset;
            WorldPanel.Label(_menu, "Choose a scenario", 46, FontStyle.Bold);
            if (catalog != null)
                foreach (var s in catalog.Playable) _entries.Add(s);
            for (var i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                var text = $"{i + 1}.  {entry.Title}" + (string.IsNullOrEmpty(entry.description) ? "" : $"\n<size=22>{entry.description}</size>");
                WorldPanel.Button(_menu, text, 104, () => Enter(entry));
            }

            if (_entries.Count == 0) WorldPanel.Label(_menu, "No scenarios in the catalog.", 28);
            _status = WorldPanel.Label(_menu, HubHint, 24);
        }

        void BuildExitButton()
        {
            _exit = WorldPanel.Create("ExitToMenu_Canvas", transform, new Vector2(300, 120));
            WorldPanel.Button(_exit, $"☰  Menu ({HorizonControls.Hint(HorizonControls.Back)})", 72, Exit);
            _exit.gameObject.SetActive(false);
        }

        public void Enter(ScenarioDefinition scenario)
        {
            if (scenario == null || ScenarioLoader.IsLoading) return;
            if (_status != null) _status.text = $"Loading {scenario.Title}…";
            _ = ScenarioLoader.LoadScenarioAsync(scenario.sceneName);
        }

        public void Exit() => _ = ScenarioLoader.ExitToHubAsync();

        void Show(string scenario)
        {
            if (_menu == null) return;
            var inHub = string.IsNullOrEmpty(scenario);
            _menu.gameObject.SetActive(inHub);
            _exit.gameObject.SetActive(!inHub);
            if (inHub && _status != null) _status.text = HubHint;
            if (inHub) FaceMenuToPlayer();
        }

        void FaceMenuToPlayer()
        {
            var cam = Camera.main;
            if (cam == null) return;
            var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < 0.01f) forward = Vector3.forward;
            _menu.position = cam.transform.position + forward * menuOffset.z + Vector3.up * (menuOffset.y - cam.transform.position.y);
            _menu.rotation = Quaternion.LookRotation(forward, Vector3.up);
            _menu.GetComponent<Canvas>().worldCamera = cam;
        }

        void Update()
        {
            _back ??= HorizonControls.Resolve(backAction, HorizonControls.Back);
            var typing = GUIUtility.keyboardControl != 0; // typing in the assistant box
            if (_back != null && _back.WasPressedThisFrame() && ExitVisible && !(typing && HorizonControls.FromKeyboard(_back))) Exit();
            var keyboard = Keyboard.current;
            if (keyboard == null || typing || !MenuVisible) return;
            for (var i = 0; i < _entries.Count && i < 9; i++)
                if (keyboard[Key.Digit1 + i].wasPressedThisFrame || keyboard[Key.Numpad1 + i].wasPressedThisFrame)
                    Enter(_entries[i]);
        }

        void LateUpdate()
        {
            if (!ExitVisible) return;
            var cam = Camera.main;
            if (cam == null) return;
            var t = cam.transform;
            var forward = Vector3.ProjectOnPlane(t.forward, Vector3.up).normalized;
            var target = t.position + forward * 0.9f - Vector3.Cross(Vector3.up, forward) * 0.5f + Vector3.up * 0.12f;
            _exit.position = Vector3.Lerp(_exit.position, target, 1f - Mathf.Exp(-4f * Time.deltaTime)); // lazy follow
            _exit.rotation = Quaternion.LookRotation(_exit.position - t.position, Vector3.up);
            _exit.GetComponent<Canvas>().worldCamera = cam;
        }
    }
}
