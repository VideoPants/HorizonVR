using HorizonVR.Backend.Contracts;
using HorizonVR.Core;
using UnityEngine;

namespace HorizonVR.Assistant
{
    /// <summary>Maps turn stages and reply gestures onto the (optional) avatar. Null avatar = no-op.</summary>
    public sealed class AvatarFeedback
    {
        readonly IAvatarView _avatar;
        readonly SceneRegistry _registry;

        public AvatarFeedback(IAvatarView avatar, SceneRegistry registry)
        {
            _avatar = avatar;
            _registry = registry;
        }

        public void Listening() => Set(AvatarState.Listening, null);
        public void Thinking() => Set(AvatarState.Thinking, null);
        public void Idle() => Set(AvatarState.Idle, null);

        public void Reply(AssistantReply reply, AppliedReply applied)
        {
            var target = FirstTarget(applied);
            if (applied.AnyRejected || reply.Kind == ReplyKind.Error)
            {
                Set(AvatarState.Rejected, applied.Speech);
                Gesture(AvatarGesture.Shrug, null);
                return;
            }

            var gesture = reply.Gesture ?? Backend.Contracts.Gesture.None;
            var state = reply.Kind == ReplyKind.Clarification ? AvatarState.Clarifying
                : applied.Outcomes.Count > 0 || gesture == Backend.Contracts.Gesture.Demonstrate ? AvatarState.Acting
                : AvatarState.Talking;
            Set(state, applied.Speech);
            var body = gesture switch
            {
                Backend.Contracts.Gesture.Point => AvatarGesture.Point,
                Backend.Contracts.Gesture.Demonstrate => AvatarGesture.Demonstrate,
                Backend.Contracts.Gesture.Nod => AvatarGesture.Nod,
                _ => applied.Outcomes.Count > 0 ? GestureForDone(applied) : AvatarGesture.None, // show what was done
            };
            Gesture(body, body == AvatarGesture.Point || body == AvatarGesture.Demonstrate ? target : null);
        }

        /// <summary>The persona decides how to show a done action (point, demonstrate, nod).</summary>
        AvatarGesture GestureForDone(AppliedReply applied)
        {
            if (!(_avatar is AssistantAvatar persona) || persona == null) return AvatarGesture.Point;
            foreach (var o in applied.Outcomes)
                if (o.Accepted) return persona.GestureFor(o.Request.Verb);
            return AvatarGesture.Point;
        }

        Transform FirstTarget(AppliedReply applied)
        {
            if (_registry == null) return null;
            string id = applied.CuedIds.Count > 0 ? applied.CuedIds[0] : null;
            foreach (var o in applied.Outcomes)
                if (id == null && o.Accepted) id = o.Request.TargetId;
            return id != null && _registry.TryGetObject(id, out var t) ? t.transform : null;
        }

        void Set(AvatarState state, string text)
        {
            if (_avatar is Object unityObject && unityObject == null) return;
            _avatar?.SetState(state, text);
        }

        void Gesture(AvatarGesture gesture, Transform target)
        {
            if (_avatar is IAvatarGestures g && !(_avatar is Object o && o == null)) g.PlayGesture(gesture, target);
        }
    }
}
