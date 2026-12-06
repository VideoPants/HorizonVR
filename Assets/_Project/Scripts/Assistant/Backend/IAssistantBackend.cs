using System;
using System.Threading;
using HorizonVR.Backend.Contracts;
using UnityEngine;

namespace HorizonVR.Assistant
{
    /// <summary>
    /// Everything one assistant turn needs from the backend. The HTTP version talks to FastAPI;
    /// tests and offline demos plug in a stub. Failures throw <see cref="HorizonVR.Backend.BackendException"/>.
    /// </summary>
    public interface IAssistantBackend
    {
        Awaitable<string> TranscribeAsync(byte[] wav, CancellationToken ct);
        Awaitable<AssistantReply> ProposeAsync(AssistantRequest request, CancellationToken ct);
        /// <param name="voice">TTS voice id (the persona's); null = the backend default.</param>
        Awaitable<byte[]> SynthesizeAsync(string text, string voice, CancellationToken ct);
        Awaitable LogEventAsync(string type, Guid requestId, string sessionId, object payload, CancellationToken ct);
    }
}
