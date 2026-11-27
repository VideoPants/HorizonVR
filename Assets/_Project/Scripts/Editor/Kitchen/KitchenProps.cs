using HorizonVR.Scenarios.Cooking;
using UnityEditor;
using UnityEngine;
using static HorizonVR.Scenarios.Cooking.CookingIds;

namespace HorizonVR.Editor
{
    /// <summary>Kitchen CC0 props: the Quaternius cucumber, the Grab3D lettuce, a second spoon and a real-size bowl.</summary>
    public static class KitchenProps
    {
        const string Models = "Assets/_Project/Art/Models/Kitchen";

        public static void Build(Transform taskObjects)
        {
            var cucumberMat = PropUtility.EnsureLitMaterial($"{Models}/cucumber/Cucumber.mat", Color.white,
                $"{Models}/cucumber/cucumber_atlas.png");
            var cucumber = Root(taskObjects, Cucumber, new Vector3(-1.84f, 0.91f, 2.33f));
            PropUtility.AddFittedVisual(cucumber, $"{Models}/cucumber/cucumber.fbx", 0.17f, cucumberMat);

            var lettuce = taskObjects.Find(Lettuce);
            if (lettuce != null && lettuce.Find("Visual") == null)
            {
                var lettuceMat = PropUtility.EnsureLitMaterial($"{Models}/lettuce/Lettuce.mat", Color.white,
                    $"{Models}/lettuce/lettuce_body_basecolor.jpg", $"{Models}/lettuce/lettuce_body_normal.jpg");
                PropUtility.RemoveRootMesh(lettuce.gameObject);
                PropUtility.AddFittedVisual(lettuce, $"{Models}/lettuce/lettuce.obj", 0.14f, lettuceMat);
            }

            var spoon = taskObjects.Find(Spoon1);
            if (spoon != null && taskObjects.Find(Spoon2) == null)
            {
                var copy = Object.Instantiate(spoon.gameObject, taskObjects);
                Undo.RegisterCreatedObjectUndo(copy, "Add KS02");
                copy.name = Spoon2;
                copy.transform.position = new Vector3(-2.02f, spoon.position.y, 2.36f);
            }

            var bowl = taskObjects.Find(CookingIds.Bowl);
            if (bowl != null) PropUtility.ScaleToWidth(bowl, 0.18f);
        }

        static Transform Root(Transform parent, string name, Vector3 position)
        {
            var existing = parent.Find(name);
            if (existing != null) return existing;
            var root = SceneWiringUtility.Child(parent, name);
            root.position = position;
            return root;
        }
    }
}
