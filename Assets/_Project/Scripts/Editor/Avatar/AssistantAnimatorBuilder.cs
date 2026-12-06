using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace HorizonVR.Editor
{
    /// <summary>
    /// One Animator Controller per Rocketbox animation set, shared by every persona that uses it: State (0 idle,
    /// 1 listen, 2 think, 3 talk), gesture triggers (Point, Demonstrate, Nod, Shrug) and the body states from
    /// <see cref="HumanoidLocomotionStates"/>. Rebuilt in place each time (idempotent).
    /// </summary>
    public static class AssistantAnimatorBuilder
    {
        static readonly (string state, string motion)[] Loops =
        {
            ("Idle", "idle_neutral_01"), ("Listen", "gestic_listen_neutral_01"),
            ("Think", "gestic_thoughtful_01"), ("Talk", "gestic_talk_neutral_01"),
        };

        static readonly (string trigger, string motion)[] Gestures =
        {
            ("Point", "gestic_presentation_right_01"), ("Demonstrate", "work_table"),
            ("Nod", "gestic_listen_accept_01"), ("Shrug", "gestic_shrug_01"),
        };

        public static string PathFor(AnimationSet set) => $"{RocketboxClips.Dir}Assistant{set}.controller";

        public static AnimatorController Build(AnimationSet set)
        {
            var ac = Reset(PathFor(set));
            ac.AddParameter("State", AnimatorControllerParameterType.Int);
            var layer = ac.layers;
            layer[0].iKPass = true; // look-at + pointing / reaching IK
            ac.layers = layer;
            var sm = ac.layers[0].stateMachine;
            var loops = new List<AnimatorState>();
            foreach (var (state, motion) in Loops)
            {
                var s = sm.AddState(state);
                s.motion = RocketboxClips.Get(set, motion);
                loops.Add(s);
            }

            // Loop states switch among themselves (not from Any State, so gestures can finish).
            for (var a = 0; a < loops.Count; a++)
            for (var b = 0; b < loops.Count; b++)
            {
                if (a == b) continue;
                var t = loops[a].AddTransition(loops[b]);
                t.AddCondition(AnimatorConditionMode.Equals, b, "State");
                t.hasExitTime = false;
                t.duration = 0.3f;
            }

            sm.defaultState = loops[0];
            foreach (var (trigger, motion) in Gestures)
            {
                ac.AddParameter(trigger, AnimatorControllerParameterType.Trigger);
                var s = sm.AddState(trigger);
                s.motion = RocketboxClips.Get(set, motion);
                var into = sm.AddAnyStateTransition(s);
                into.AddCondition(AnimatorConditionMode.If, 0, trigger);
                into.duration = 0.2f;
                var back = s.AddTransition(loops[0]);
                back.hasExitTime = true;
                back.exitTime = 0.85f;
                back.duration = 0.3f;
            }

            HumanoidLocomotionStates.Extend(ac, set);
            AssetDatabase.SaveAssets();
            return ac;
        }

        /// <summary>Empties an existing controller in place (its GUID, and so every prefab reference, survives).</summary>
        static AnimatorController Reset(string path)
        {
            var ac = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
            if (ac == null) return AnimatorController.CreateAnimatorControllerAtPath(path);
            while (ac.layers.Length > 0) ac.RemoveLayer(0);
            foreach (var p in ac.parameters) ac.RemoveParameter(p);
            ac.AddLayer("Base Layer");
            return ac;
        }
    }
}
