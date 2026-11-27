using HorizonVR.Interaction;
using HorizonVR.Scenarios;
using HorizonVR.Scenarios.Cooking;
using HorizonVR.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using static HorizonVR.Scenarios.Cooking.CookingIds;
using W = HorizonVR.Editor.SceneWiringUtility;

namespace HorizonVR.Editor
{
    /// <summary>Kitchen feedback objects: step board, Done button and the rinse splash at the sink.</summary>
    public static class KitchenFeedback
    {
        const string Materials = "Assets/_Project/Art/Materials";

        public static void Build(Transform furniture, Transform taskObjects, ScenarioRuntime runtime)
        {
            var station = taskObjects.parent;
            BuildBoard(station, runtime);
            BuildDoneButton(station);
            BuildSplash(furniture.Find(Sink), runtime);
        }

        static void BuildBoard(Transform station, ScenarioRuntime runtime)
        {
            var board = W.Child(station, "StepBoard");
            board.SetPositionAndRotation(new Vector3(-1.87f, 1.55f, 2.95f), Quaternion.identity);
            var step = Text(board, "StepText", Vector3.zero, 0.005f, Color.white);
            var feedback = Text(board, "FeedbackText", new Vector3(0f, -0.16f, 0f), 0.0042f, Color.white);
            W.Ensure<StepInstructionBoard>(board.gameObject).Configure(runtime, step, feedback);
            EditorUtility.SetDirty(board.GetComponent<StepInstructionBoard>());
        }

        static TextMesh Text(Transform parent, string name, Vector3 localPosition, float size, Color color)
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

        static void BuildDoneButton(Transform station)
        {
            var root = W.Child(station, DoneButton);
            root.SetPositionAndRotation(new Vector3(-1.52f, 0.91f, 2.72f), Quaternion.identity);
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
                PropUtility.EnsureLitMaterial($"{Materials}/Objects/Obj_DoneButton.mat", new Color(0.2f, 0.75f, 0.3f));

            var label = Text(root, "Label", new Vector3(0f, 0.07f, 0f), 0.004f, Color.white);
            label.text = "DONE";
            W.Ensure<XRSimpleInteractable>(root.gameObject);
            W.Ensure<ConfirmButton>(root.gameObject).Configure(Bowl, cap);
            EditorUtility.SetDirty(root.GetComponent<ConfirmButton>());
        }

        static void BuildSplash(Transform sink, ScenarioRuntime runtime)
        {
            var zone = sink.GetComponent<Core.Zone>();
            var splashT = W.Child(sink, "RinseSplash");
            splashT.SetPositionAndRotation(zone.Anchor.position + zone.Anchor.right * 0.09f + Vector3.up * 0.25f,
                Quaternion.Euler(90f, 0f, 0f));
            var ps = W.Ensure<ParticleSystem>(splashT.gameObject);
            var main = ps.main;
            main.duration = 0.8f;
            main.loop = false;
            main.playOnAwake = false;
            main.startLifetime = 0.5f;
            main.startSpeed = 1.2f;
            main.startSize = 0.015f;
            main.gravityModifier = 0.6f;
            main.startColor = new Color(0.65f, 0.85f, 1f);
            var emission = ps.emission;
            emission.rateOverTime = 60f;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Cone;
            shape.angle = 8f;
            shape.radius = 0.01f;
            var renderer = splashT.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = SplashMaterial();
            W.Ensure<SinkRinseFeedback>(splashT.gameObject).Configure(runtime, ps);
            EditorUtility.SetDirty(splashT.GetComponent<SinkRinseFeedback>());
        }

        static Material SplashMaterial()
        {
            var path = $"{Materials}/FX/Mat_WaterSplash.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            material.SetColor("_BaseColor", new Color(0.7f, 0.88f, 1f));
            W.EnsureFolder($"{Materials}/FX");
            AssetDatabase.CreateAsset(material, path);
            return material;
        }
    }
}
