using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HorizonVR.Editor
{
    /// <summary>
    /// Adds body states to any humanoid assistant's Animator Controller (Rocketbox MIT clips): Walk (in-place,
    /// speed-matched to the NavMeshAgent) and Crouch in/idle/out for low targets. Driven by AvatarBodyActor (Speed,
    /// WalkMul, Crouch, CrouchDown). Called by <see cref="AssistantAnimatorBuilder"/>.
    /// </summary>
    public static class HumanoidLocomotionStates
    {
        const string Walk = "walk_neutral_01", CrouchIn = "crouch_in", CrouchIdle = "crouch_idle", CrouchOut = "crouch_out";

        public static void Extend(AnimatorController ac, AnimationSet set)
        {
            var sm = ac.layers[0].stateMachine;
            var idle = sm.defaultState;
            ac.AddParameter("Speed", AnimatorControllerParameterType.Float);
            ac.AddParameter(new AnimatorControllerParameter { name = "WalkMul", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
            ac.AddParameter("Crouch", AnimatorControllerParameterType.Bool);
            ac.AddParameter("CrouchDown", AnimatorControllerParameterType.Trigger);

            var walk = State(sm, "Walk", RocketboxClips.Get(set, Walk));
            walk.speedParameter = "WalkMul";
            walk.speedParameterActive = true;
            var toWalk = sm.AddAnyStateTransition(walk);
            toWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            toWalk.canTransitionToSelf = false;
            toWalk.duration = 0.2f;
            Exit(walk, idle, false, 0f).AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");

            var down = State(sm, "CrouchIn", RocketboxClips.Get(set, CrouchIn));
            var hold = State(sm, "CrouchIdle", RocketboxClips.Get(set, CrouchIdle));
            var up = State(sm, "CrouchOut", RocketboxClips.Get(set, CrouchOut));
            var toDown = sm.AddAnyStateTransition(down);
            toDown.AddCondition(AnimatorConditionMode.If, 0f, "CrouchDown");
            toDown.canTransitionToSelf = false;
            toDown.duration = 0.2f;
            Exit(down, hold, true, 0.95f);
            Exit(down, up, false, 0f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Crouch");
            Exit(hold, up, false, 0f).AddCondition(AnimatorConditionMode.IfNot, 0f, "Crouch");
            Exit(up, idle, true, 0.9f);
        }

        static AnimatorState State(AnimatorStateMachine sm, string name, AnimationClip clip)
        {
            var s = sm.AddState(name);
            s.motion = clip;
            return s;
        }

        static AnimatorStateTransition Exit(AnimatorState from, AnimatorState to, bool exitTime, float at)
        {
            var t = from.AddTransition(to);
            t.hasExitTime = exitTime;
            t.exitTime = at;
            t.duration = 0.25f;
            return t;
        }
    }
}
