using System.Collections;
using HorizonVR.Actions;
using HorizonVR.Core;
using HorizonVR.Interaction;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static HorizonVR.Scenarios.Cooking.CookingIds;

namespace HorizonVR.Tests.PlayMode
{
    /// <summary>The vegetable bowl played "by hand" in the real Kitchen scene (grab, drop, Done button).</summary>
    public class KitchenFlowTests : KitchenSceneFixture
    {
        [UnitySetUp] public IEnumerator SetUp() => LoadKitchen();
        [UnityTearDown] public IEnumerator TearDown() => UnloadKitchen();

        static void Grab(string id) => UserInteractionEvents.RaiseGrab(id);
        static void Drop(string id, string zone) => UserInteractionEvents.RaiseDrop(id, zone);

        [UnityTest]
        public IEnumerator SceneIsWiredForTheRecipe()
        {
            foreach (var id in new[] { Tomato, Cucumber, Lettuce, Eggs, Cheese, Bowl, Spoon1, Spoon2 })
            {
                Assert.AreEqual(Counter, World.LocationOf(id), id);
                Assert.IsNotNull(Obj(id).GetComponent<GrabbableTaskObject>(), id);
            }

            foreach (var zone in new[] { Counter, Sink, PreparationArea, Bowl })
                Assert.IsTrue(World.HasZone(zone), zone);
            Assert.AreEqual("identify", CurrentStep);
            Assert.IsTrue(World.HasFlag(Tomato, ObjectFlags.Highlighted), "step focus is highlighted");
            yield return null;
        }

        [UnityTest]
        public IEnumerator FullRecipeByHand_IncludingTC03Recovery()
        {
            foreach (var veg in SaladVegetables)
            {
                Grab(veg);
                Drop(veg, Counter); // put back where it was: no validation, back to its start pose
            }

            Assert.AreEqual("rinse", CurrentStep);
            foreach (var veg in SaladVegetables)
            {
                Grab(veg);
                Drop(veg, Sink);
                Assert.IsTrue(LastOutcome.Accepted, LastOutcome.ToString());
                Assert.Less(Vector3.Distance(Obj(veg).position, ZoneAnchor(Sink).position), 0.25f, veg);
            }

            Assert.AreEqual("bowl_ready", CurrentStep);
            Drop(Bowl, PreparationArea);
            Assert.AreEqual("add_ingredients", CurrentStep);

            foreach (var veg in SaladVegetables)
            {
                Drop(veg, Bowl);
                Assert.IsTrue(LastOutcome.Accepted, LastOutcome.ToString());
                Assert.AreSame(ZoneAnchor(Bowl), Obj(veg).parent, $"{veg} rides in the bowl");
            }

            // TC03: take the tomato back out, try to finish early, recover.
            Drop(Tomato, PreparationArea);
            Assert.AreEqual("add_ingredients", CurrentStep);
            UserInteractionEvents.RaiseConfirm(Bowl);
            Assert.AreEqual(ValidationReason.WrongStep, LastOutcome.Result.Reason);
            Drop(Tomato, Bowl);
            Assert.AreEqual("combine", CurrentStep);

            var spoonStart = Obj(Spoon2).position;
            Drop(Spoon2, Bowl); // StirWithSpoon turns this into "use spoon on bowl"
            Assert.AreEqual(ActionVerb.Use, LastOutcome.Request.Verb);
            Assert.IsTrue(World.HasFlag(Bowl, ObjectFlags.Mixed));
            Assert.AreEqual(Counter, World.LocationOf(Spoon2));
            Assert.Less(Vector3.Distance(spoonStart, Obj(Spoon2).position), 0.001f, "spoon goes back after stirring");

            Assert.AreEqual("confirm", CurrentStep);
            Object.FindAnyObjectByType<ConfirmButton>().Press();
            Assert.IsTrue(LastOutcome.Accepted, LastOutcome.ToString());
            Assert.IsTrue(Runtime.Progress.IsComplete);
            Assert.IsTrue(Runtime.Progress.EndStateReached);
            yield return null;
        }

        [UnityTest]
        public IEnumerator UnrinsedVegetableIsRefusedAndPutBack()
        {
            Drop(Bowl, PreparationArea);
            foreach (var veg in SaladVegetables) Grab(veg);
            var start = Obj(Tomato).position;

            Drop(Tomato, Bowl);
            Assert.IsFalse(LastOutcome.Accepted);
            Assert.AreEqual(Counter, World.LocationOf(Tomato));
            Assert.Less(Vector3.Distance(start, Obj(Tomato).position), 0.001f);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ZoneFinderPicksTheRightKitchenZone()
        {
            Assert.AreEqual(Sink, ZoneFinder.FindAt(ZoneAnchor(Sink).position + Vector3.up * 0.05f, 0.2f, null)?.Id);
            var bowl = Obj(Bowl);
            Assert.AreEqual(Bowl, ZoneFinder.FindAt(bowl.position + Vector3.up * 0.04f, 0.2f, Obj(Tomato))?.Id);
            Assert.AreEqual(PreparationArea,
                ZoneFinder.FindAt(ZoneAnchor(PreparationArea).position + Vector3.up * 0.03f, 0.2f, bowl)?.Id);
            Assert.AreEqual(Counter, ZoneFinder.FindAt(ZoneAnchor(Counter).position + Vector3.up * 0.03f, 0.2f, null)?.Id);
            Assert.IsNull(ZoneFinder.FindAt(new Vector3(0f, 2.5f, 0f), 0.2f, null));
            yield return null;
        }
    }
}
