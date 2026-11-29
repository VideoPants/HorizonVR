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
            StepBoardBuilder.Build(station, runtime, new Vector3(-1.87f, 1.55f, 2.95f), Quaternion.identity);
            StepBoardBuilder.DoneButton(station, DoneButton, Bowl, new Vector3(-1.52f, 0.91f, 2.72f));
            BuildSplash(furniture.Find(Sink), runtime);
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
