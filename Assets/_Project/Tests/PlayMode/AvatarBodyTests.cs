using System.Collections;
using HorizonVR.Actions;
using HorizonVR.Core;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static HorizonVR.Scenarios.Cooking.CookingIds;

namespace HorizonVR.Tests.PlayMode
{
    /// <summary>The chef's body layer: the logic is instant, the chef then walks over, carries and delivers.</summary>
    public class AvatarBodyTests : KitchenSceneFixture
    {
        [UnitySetUp] public IEnumerator SetUp() => LoadKitchen();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            return UnloadKitchen();
        }

        [UnityTest]
        public IEnumerator AssistantMove_LogicIsInstant_ChefWalksCarriesAndDelivers()
        {
            var body = Object.FindAnyObjectByType<AvatarBodyActor>();
            Assert.IsNotNull(body, "chef has the body layer");
            yield return null;
            Assert.IsTrue(body.CanWalk, "chef stands on the Kitchen NavMesh");

            foreach (var veg in SaladVegetables) // identify step done by hand
            {
                Runtime.Executor.Execute(new ActionRequest(ActionVerb.Hold, veg, null, ActionSource.User), World);
                World.SetFlag(veg, ObjectFlags.Held, false);
            }

            Assert.AreEqual("rinse", CurrentStep);
            var tomato = Obj(Tomato);
            var start = tomato.position;
            var chefStart = body.transform.position;
            var outcome = Runtime.Executor.Execute(new ActionRequest(ActionVerb.Move, Tomato, Sink, ActionSource.Assistant), World);
            Assert.IsTrue(outcome.Accepted, outcome.ToString());
            Assert.AreEqual(Sink, World.LocationOf(Tomato), "the world model changes at once");
            Assert.IsTrue(body.IsBusy);
            Assert.Less(Vector3.Distance(start, tomato.position), 0.01f, "shown where it was until the chef carries it");

            Time.timeScale = 3f;
            var carried = false;
            var walked = 0f;
            var end = Time.realtimeSinceStartup + 25f;
            while (body.IsBusy && Time.realtimeSinceStartup < end)
            {
                carried |= body.CarryingId == Tomato;
                walked = Mathf.Max(walked, Vector3.Distance(chefStart, body.transform.position));
                yield return null;
            }

            Assert.IsFalse(body.IsBusy, "finished");
            Assert.IsTrue(carried, "the tomato was in the chef's hand");
            Assert.Greater(walked, 0.3f, "the chef walked");
            Assert.Less(Vector3.Distance(tomato.position, ZoneAnchor(Sink).position), 0.25f, "delivered to the sink");
            Assert.IsTrue(World.HasFlag(Tomato, ObjectFlags.Rinsed) || World.LocationOf(Tomato) == Sink);
        }

        [UnityTest]
        public IEnumerator UserActions_DoNotMoveTheChef()
        {
            var body = Object.FindAnyObjectByType<AvatarBodyActor>();
            yield return null;
            Runtime.Executor.Execute(new ActionRequest(ActionVerb.Hold, Tomato, null, ActionSource.User), World);
            Assert.IsFalse(body.IsBusy);
        }
    }
}
