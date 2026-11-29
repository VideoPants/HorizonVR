using System;
using System.Threading;
using HorizonVR.Backend;
using HorizonVR.Backend.Contracts;
using UnityEngine;

namespace HorizonVR.Assistant
{
    /// <summary><see cref="IAssistantBackend"/> over the FastAPI endpoints (/v1/speech/*, /v1/assistant/propose).</summary>
    public sealed class HttpAssistantBackend : IAssistantBackend
    {
        readonly HorizonVRBackendClient _client;
        readonly string _voice;

        public HttpAssistantBackend(string baseUrl, int timeoutSeconds = 10, string voice = null)
        {
            _client = new HorizonVRBackendClient(baseUrl, timeoutSeconds);
            _voice = string.IsNullOrEmpty(voice) ? null : voice;
        }

        public async Awaitable<string> TranscribeAsync(byte[] wav, CancellationToken ct) =>
            (await _client.TranscribeAsync(wav, ct))?.Text ?? "";

        public Awaitable<AssistantReply> ProposeAsync(AssistantRequest request, CancellationToken ct) =>
            _client.ProposeAsync(request, ct);

        public Awaitable<byte[]> SynthesizeAsync(string text, string voice, CancellationToken ct) =>
            _client.SynthesizeAsync(text, string.IsNullOrEmpty(voice) ? _voice : voice, ct);

        public Awaitable LogEventAsync(string type, Guid requestId, string sessionId, object payload, CancellationToken ct) =>
            _client.LogEventAsync(type, requestId, payload, ct, sessionId);
    }
}
