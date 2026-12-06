using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR;

namespace HorizonVR.Platform
{
    /// <summary>
    /// The app's own input actions (Resources/HorizonVR/HorizonVRControls.inputactions): each action has keyboard and XR
    /// controller bindings, so desktop and headset share one code path. Edit the asset to rebind; components may also take
    /// an <see cref="InputActionReference"/> that wins over the default.
    /// </summary>
    public static class HorizonControls
    {
        public const string ResourcePath = "HorizonVR/HorizonVRControls";
        public const string PushToTalk = "HorizonVR/PushToTalk";
        public const string Back = "HorizonVR/Back";

        static InputActionAsset _asset;

        public static InputActionAsset Asset
        {
            get
            {
                if (_asset != null) return _asset;
                _asset = Resources.Load<InputActionAsset>(ResourcePath);
                if (_asset == null) Debug.LogError($"[HorizonVR] Missing Resources/{ResourcePath}.inputactions");
                else _asset.Enable();
                return _asset;
            }
        }

        /// <summary>The reference's action if set, else the default action at <paramref name="path"/> (enabled).</summary>
        public static InputAction Resolve(InputActionReference reference, string path)
        {
            var action = reference != null && reference.action != null ? reference.action : Asset != null ? Asset.FindAction(path) : null;
            if (action != null && !action.enabled) action.Enable();
            return action;
        }

        /// <summary>True when the control that drove the action this frame is a keyboard key.</summary>
        public static bool FromKeyboard(InputAction action) => action?.activeControl?.device is Keyboard;

        /// <summary>A headset is running (show controller hints instead of keys).</summary>
        public static bool InHeadset => XRSettings.isDeviceActive;

        /// <summary>Human hint for an action's first binding: "B" / "Y" on Quest controllers, "V" / "Esc" on the keyboard.</summary>
        public static string Hint(string path)
        {
            var action = Asset != null ? Asset.FindAction(path) : null;
            if (action == null) return "?";
            var group = InHeadset ? "XR" : "Keyboard";
            foreach (var b in action.bindings)
                if (b.groups != null && b.groups.Contains(group)) return InHeadset ? QuestName(b.effectivePath) : KeyName(action, b);
            return action.GetBindingDisplayString();
        }

        static string KeyName(InputAction action, InputBinding binding)
        {
            var key = binding.effectivePath.Substring(binding.effectivePath.LastIndexOf('/') + 1);
            if (key == "escape") return "Esc";

            for (var i = 0; i < action.bindings.Count; i++)
            {
                if (action.bindings[i].id != binding.id) continue;
                var text = action.GetBindingDisplayString(i);
                if (!string.IsNullOrWhiteSpace(text) && !char.IsControl(text[0])) return text;
            }

            return key.ToUpperInvariant();
        }

        /// <summary>Quest Touch / Touch Pro names for the common OpenXR paths.</summary>
        public static string QuestName(string path)
        {
            var right = path.Contains("RightHand");
            if (path.EndsWith("secondaryButton")) return right ? "B" : "Y";
            if (path.EndsWith("primaryButton")) return right ? "A" : "X";
            if (path.EndsWith("menu")) return "Menu";
            if (path.Contains("Primary2DAxisClick")) return (right ? "right" : "left") + " stick press";
            if (path.EndsWith("trigger") || path.EndsWith("triggerPressed")) return "trigger";
            if (path.EndsWith("grip") || path.EndsWith("gripPressed")) return "grip";
            return path;
        }
    }
}
