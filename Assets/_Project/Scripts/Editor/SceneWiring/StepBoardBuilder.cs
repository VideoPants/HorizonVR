using HorizonVR.Interaction;
using HorizonVR.Scenarios;
using HorizonVR.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using W = HorizonVR.Editor.SceneWiringUtility;

namespace HorizonVR.Editor
{
    /// <summary>Scenario feedback for any scenario: world-space step board (step + feedback) and a DONE button.</summary>
    public static class StepBoardBuilder
    {
        public static StepInstructionBoard Build(Transform station, ScenarioRuntime runtime, Vector3 position, Quaternion rotation)
        {
            var board = W.Child(station, "StepBoard");
            board.SetPositionAndRotation(position, rotation);
            var step = Text(board, "StepText", Vector3.zero, 0.005f, Color.white);
            var feedback = Text(board, "FeedbackText", new Vector3(0f, -0.16f, 0f), 0.0042f, Color.white);
            W.Ensure<StepInstructionBoard>(board.gameObject).Configure(runtime, step, feedback);
            EditorUtility.SetDirty(board.GetComponent<StepInstructionBoard>());
            return board.GetComponent<StepInstructionBoard>();
        }

        public static TextMesh Text(Transform parent, string name, Vector3 localPosition, float size, Color color)
        {
            var t = W.Child(parent, name);
            t.localPosition = localPosition;
            var text = W.Ensure<TextMesh>(t.gameObject);
            text.anchor = TextAnchor.UpperCenter;
            text.alignment = TextAlignment.Center;
            text.characterSize = size;
            text.fontSize = 64;
            text.richText = true;
            text.color = color;
            if (text.font == null) text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            var renderer = t.GetComponent<MeshRenderer>();
            if (renderer.sharedMaterial == null) renderer.sharedMaterial = text.font.material;
            return text;
        }

        public static ConfirmButton DoneButton(Transform station, string id, string confirmTargetId, Vector3 position)
        {
            var root = W.Child(station, id);
            root.SetPositionAndRotation(position, Quaternion.identity);
            var box = W.Ensure<BoxCollider>(root.gameObject);
            box.center = new Vector3(0f, 0.015f, 0f);
            box.size = new Vector3(0.07f, 0.03f, 0.07f);

            var cap = root.Find("Cap");
            if (cap == null)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Undo.RegisterCreatedObjectUndo(go, "Done cap");
                Object.DestroyImmediate(go.GetComponent<Collider>());
                go.name = "Cap";
                cap = go.transform;
                cap.SetParent(root, false);
            }

            cap.localPosition = new Vector3(0f, 0.01f, 0f);
            cap.localScale = new Vector3(0.06f, 0.01f, 0.06f);
            cap.GetComponent<MeshRenderer>().sharedMaterial =
                PropUtility.EnsureLitMaterial("Assets/_Project/Art/Materials/Objects/Obj_DoneButton.mat", new Color(0.2f, 0.75f, 0.3f));

            var label = Text(root, "Label", new Vector3(0f, 0.07f, 0f), 0.004f, Color.white);
            label.text = "DONE";
            W.Ensure<XRSimpleInteractable>(root.gameObject);
            W.Ensure<ConfirmButton>(root.gameObject).Configure(confirmTargetId, cap);
            EditorUtility.SetDirty(root.GetComponent<ConfirmButton>());
            return root.GetComponent<ConfirmButton>();
        }
    }
}
