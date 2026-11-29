using System;
using System.Collections.Generic;
using System.Threading;
using HorizonVR.Assistant;
using HorizonVR.Backend;
using HorizonVR.Backend.Contracts;
using HorizonVR.Speech;
using UnityEngine;

namespace HorizonVR.Tests.PlayMode
{
    /// <summary>In-memory backend: canned transcript, scripted replies, short silent WAV, recorded telemetry.</summary>
    public sealed class StubAssistantBackend : IAssistantBackend
    {
        public string Transcript = "select the tomato";
        public Func<AssistantRequest, AssistantReply> Reply;
        public bool Offline;
        public readonly List<AssistantRequest> Requests = new List<AssistantRequest>();
        public readonly List<string> Spoken = new List<string>();
        public readonly List<string> Voices = new List<string>();
        public readonly List<(string type, object payload)> Events = new List<(string, object)>();

        public async Awaitable<string> TranscribeAsync(byte[] wav, CancellationToken ct)
        {
            await Awaitable.NextFrameAsync(ct);
            ThrowIfOffline();
            return Transcript;
        }

        public async Awaitable<AssistantReply> ProposeAsync(AssistantRequest request, CancellationToken ct)
        {
            await Awaitable.NextFrameAsync(ct);
            ThrowIfOffline();
            Requests.Add(request);
            var reply = Reply(request);
            reply.RequestId = request.RequestId ?? Guid.NewGuid();
            reply.SceneVersion = request.Scene.SceneVersion;
            return reply;
        }

        public async Awaitable<byte[]> SynthesizeAsync(string text, string voice, CancellationToken ct)
        {
            await Awaitable.NextFrameAsync(ct);
            ThrowIfOffline();
            Spoken.Add(text);
            Voices.Add(voice);
            return WavCodec.Encode(new float[2400], 24000);
        }

        public async Awaitable LogEventAsync(string type, Guid requestId, string sessionId, object payload,
            CancellationToken ct)
        {
            await Awaitable.NextFrameAsync(ct);
            Events.Add((type, payload));
        }

        void ThrowIfOffline()
        {
            if (Offline) throw new BackendException("Cannot connect to destination host");
        }

        public static AssistantReply Action(string speech, ActionType type, string target, string destination = null) =>
            new AssistantReply
            {
                Kind = ReplyKind.Action,
                Speech = speech,
                Actions = new List<ActionElement> { new ActionElement { Action = type, TargetId = target, DestinationId = destination } },
                HighlightIds = new List<string> { target },
                Gesture = Gesture.Point,
            };
    }
}
