using System.Collections.Generic;
using HorizonVR.Actions;
using UnityEngine;

namespace HorizonVR
{
    public enum BodyStepKind { WalkTo, Face, Crouch, Reach, Grab, Release, Stand, Point, Demonstrate }

    /// <summary>One thing the avatar body does, at a world position.</summary>
    public readonly struct BodyStep
    {
        public BodyStep(BodyStepKind kind, Vector3 position) { Kind = kind; Position = position; }
        public BodyStepKind Kind { get; }
        public Vector3 Position { get; }
        public override string ToString() => $"{Kind}@{Position}";
    }

    /// <summary>
    /// Pure planning (no scene access, unit-testable): turns an accepted action into body steps — walk to a spot
    /// within arm's reach, face, crouch for low targets, reach, grab/release, stand up.
    /// </summary>
    public static class BodyActionPlanner
    {
        public const float ArmReach = 0.45f;      // shoulder-to-hand reach used for the stand point
        public const float CrouchBelow = 0.55f;   // targets lower than this (above the feet) need a crouch
        public const float WalkIfFartherThan = 0.75f;

        /// <summary>Spot on the floor <see cref="ArmReach"/>+0.15 m from the target, on the avatar's side of it.</summary>
        public static Vector3 StandPoint(Vector3 avatar, Vector3 target)
        {
            var away = avatar - target;
            away.y = 0f;
            if (away.sqrMagnitude < 1e-4f) away = Vector3.back;
            var spot = target + away.normalized * (ArmReach + 0.15f);
            spot.y = avatar.y;
            return spot;
        }

        public static bool NeedsCrouch(Vector3 avatarFeet, Vector3 target) => target.y - avatarFeet.y < CrouchBelow;

        /// <summary>Steps for <paramref name="verb"/>. <paramref name="to"/> is the drop point for Move, else null.</summary>
        public static List<BodyStep> Plan(ActionVerb verb, Vector3 avatarFeet, Vector3 target, Vector3? to = null)
        {
            var steps = new List<BodyStep>();
            switch (verb)
            {
                case ActionVerb.Move when to.HasValue:
                    var pickSpot = Approach(steps, avatarFeet, target);
                    Handle(steps, pickSpot, target, BodyStepKind.Grab);
                    var dropSpot = Approach(steps, pickSpot, to.Value);
                    Handle(steps, dropSpot, to.Value, BodyStepKind.Release);
                    break;
                case ActionVerb.Hold:
                case ActionVerb.Rotate:
                case ActionVerb.Inspect:
                case ActionVerb.Use:
                    var spot = Approach(steps, avatarFeet, target);
                    var low = NeedsCrouch(spot, target);
                    if (low) steps.Add(new BodyStep(BodyStepKind.Crouch, target));
                    steps.Add(new BodyStep(verb == ActionVerb.Use ? BodyStepKind.Demonstrate : BodyStepKind.Reach, target));
                    if (low) steps.Add(new BodyStep(BodyStepKind.Stand, target));
                    break;
                case ActionVerb.Demonstrate:
                    Approach(steps, avatarFeet, target);
                    steps.Add(new BodyStep(BodyStepKind.Demonstrate, target));
                    break;
                case ActionVerb.Select:
                case ActionVerb.Highlight:
                    steps.Add(new BodyStep(BodyStepKind.Face, target));
                    steps.Add(new BodyStep(BodyStepKind.Point, target));
                    break;
            }

            return steps;
        }

        static Vector3 Approach(List<BodyStep> steps, Vector3 from, Vector3 target)
        {
            var flat = target - from;
            flat.y = 0f;
            var spot = from;
            if (flat.magnitude > WalkIfFartherThan)
            {
                spot = StandPoint(from, target);
                steps.Add(new BodyStep(BodyStepKind.WalkTo, spot));
            }

            steps.Add(new BodyStep(BodyStepKind.Face, target));
            return spot;
        }

        static void Handle(List<BodyStep> steps, Vector3 feet, Vector3 target, BodyStepKind grabOrRelease)
        {
            var low = NeedsCrouch(feet, target);
            if (low) steps.Add(new BodyStep(BodyStepKind.Crouch, target));
            steps.Add(new BodyStep(BodyStepKind.Reach, target));
            steps.Add(new BodyStep(grabOrRelease, target));
            if (low) steps.Add(new BodyStep(BodyStepKind.Stand, target));
        }
    }
}
