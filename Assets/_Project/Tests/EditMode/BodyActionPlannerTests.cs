using System.Linq;
using HorizonVR.Actions;
using NUnit.Framework;
using UnityEngine;

namespace HorizonVR.Tests.EditMode
{
    /// <summary>The avatar body plan: walk within reach, crouch only for low targets, grab then release for a move.</summary>
    public class BodyActionPlannerTests
    {
        static BodyStepKind[] Kinds(System.Collections.Generic.List<BodyStep> steps) => steps.Select(s => s.Kind).ToArray();

        [Test]
        public void MoveFromTableToFarCounter_WalksGrabsWalksReleases()
        {
            var steps = BodyActionPlanner.Plan(ActionVerb.Move, Vector3.zero, new Vector3(2f, 0.9f, 0f), new Vector3(-2f, 0.9f, 0f));
            CollectionAssert.AreEqual(new[]
            {
                BodyStepKind.WalkTo, BodyStepKind.Face, BodyStepKind.Reach, BodyStepKind.Grab,
                BodyStepKind.WalkTo, BodyStepKind.Face, BodyStepKind.Reach, BodyStepKind.Release,
            }, Kinds(steps));
        }

        [Test]
        public void PickFromTheFloor_Crouches()
        {
            var steps = BodyActionPlanner.Plan(ActionVerb.Move, Vector3.zero, new Vector3(0.3f, 0.05f, 0.3f), new Vector3(0.4f, 0.9f, 0.2f));
            var kinds = Kinds(steps);
            Assert.AreEqual(BodyStepKind.Crouch, kinds[System.Array.IndexOf(kinds, BodyStepKind.Reach) - 1]);
            Assert.Less(System.Array.IndexOf(kinds, BodyStepKind.Grab), System.Array.IndexOf(kinds, BodyStepKind.Stand));
            Assert.AreEqual(1, kinds.Count(k => k == BodyStepKind.Crouch), "the table drop needs no crouch");
            Assert.IsFalse(kinds.Contains(BodyStepKind.WalkTo), "both within reach");
        }

        [Test]
        public void StandPoint_IsWithinArmsReachOnTheAvatarsSide()
        {
            var target = new Vector3(3f, 0.9f, 1f);
            var spot = BodyActionPlanner.StandPoint(Vector3.zero, target);
            Assert.AreEqual(0f, spot.y, 1e-4f);
            var flat = new Vector3(target.x - spot.x, 0f, target.z - spot.z);
            Assert.AreEqual(BodyActionPlanner.ArmReach + 0.15f, flat.magnitude, 1e-3f);
            Assert.Less(spot.x, target.x);
        }

        [Test]
        public void SelectOnlyFacesAndPoints_NoWalking()
        {
            CollectionAssert.AreEqual(new[] { BodyStepKind.Face, BodyStepKind.Point },
                Kinds(BodyActionPlanner.Plan(ActionVerb.Select, Vector3.zero, new Vector3(4f, 1f, 0f))));
        }
    }
}
