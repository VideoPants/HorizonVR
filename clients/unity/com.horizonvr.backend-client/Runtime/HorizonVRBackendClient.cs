using System;
using System.Text;
using System.Threading;
using HorizonVR.Backend.Contracts;
using UnityEngine;
using UnityEngine.Networking;

namespace HorizonVR.Backend
{
    /// <summary>
    /// Thin async client for the HorizonVR backend (POST /v1/assistant/propose, /v1/telemetry/events).
    /// Runs off the render loop via Awaitable, so VR keeps rendering while the model thinks (NFR3).
    /// The reply is only a PROPOSAL: run it through the Unity action validator before executing (FR3/NFR1),
    /// and discard it if reply.SceneVersion no longer matches the live scene.
    /// </summary>
    public sealed class HorizonVRBackendClient
    {
        readonly string _baseUrl;
        readonly int _timeoutSeconds;

        public HorizonVRBackendClient(string baseUrl = "http://localhost:8000", int timeoutSeconds = 10)
        {
            _baseUrl = baseUrl.TrimEnd('/');
            _timeoutSeconds = timeoutSeconds;
        }

        public async Awaitable<AssistantReply> ProposeAsync(AssistantRequest request, CancellationToken ct = default)
        {
            var json = await PostAsync("/v1/assistant/propose", request.ToJson(), ct);
            return AssistantReply.FromJson(json);
        }

        public async Awaitable LogEventAsync(string type, Guid? requestId, object payload, CancellationToken ct = default)
        {
            var body = Newtonsoft.Json.JsonConvert.SerializeObject(new { type, request_id = requestId, payload });
            await PostAsync("/v1/telemetry/events", body, ct);
        }

        async Awaitable<string> PostAsync(string path, string body, CancellationToken ct)
        {
            using var req = new UnityWebRequest(_baseUrl + path, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = _timeoutSeconds,
            };
            req.SetRequestHeader("Content-Type", "application/json");
            using (ct.Register(req.Abort))
            {
                await req.SendWebRequest();
            }
            ct.ThrowIfCancellationRequested();
            if (req.result != UnityWebRequest.Result.Success)
                throw new BackendException($"{req.responseCode} {req.error}");
            return req.downloadHandler.text;
        }
    }

    public sealed class BackendException : Exception
    {
        public BackendException(string message) : base(message) { }
    }
}
