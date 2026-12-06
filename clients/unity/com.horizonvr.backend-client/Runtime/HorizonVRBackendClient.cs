using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using HorizonVR.Backend.Contracts;
using Newtonsoft.Json;
using UnityEngine;
using UnityEngine.Networking;

namespace HorizonVR.Backend
{
    /// <summary>
    /// Thin async client for the HorizonVR backend: propose, speech (transcribe/synthesize) and telemetry.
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
            using var req = JsonPost("/v1/assistant/propose", request.ToJson());
            return AssistantReply.FromJson(await SendAsync(req, ct));
        }

        /// <summary>POST /v1/speech/transcribe (multipart field "audio", a WAV file).</summary>
        public async Awaitable<TranscriptResult> TranscribeAsync(byte[] wav, CancellationToken ct = default)
        {
            var form = new List<IMultipartFormSection> { new MultipartFormFileSection("audio", wav, "turn.wav", "audio/wav") };
            using var req = UnityWebRequest.Post(_baseUrl + "/v1/speech/transcribe", form);
            req.timeout = _timeoutSeconds;
            return JsonConvert.DeserializeObject<TranscriptResult>(await SendAsync(req, ct));
        }

        /// <summary>POST /v1/speech/synthesize; returns 24 kHz mono WAV bytes.</summary>
        public async Awaitable<byte[]> SynthesizeAsync(string text, string voice = null, CancellationToken ct = default)
        {
            using var req = JsonPost("/v1/speech/synthesize", JsonConvert.SerializeObject(new { text, voice }));
            await SendAsync(req, ct);
            return req.downloadHandler.data;
        }

        public async Awaitable LogEventAsync(string type, Guid? requestId, object payload, CancellationToken ct = default,
            string sessionId = null)
        {
            var body = JsonConvert.SerializeObject(new { type, request_id = requestId, session_id = sessionId, payload });
            using var req = JsonPost("/v1/telemetry/events", body);
            await SendAsync(req, ct);
        }

        UnityWebRequest JsonPost(string path, string body)
        {
            var req = new UnityWebRequest(_baseUrl + path, UnityWebRequest.kHttpVerbPOST)
            {
                uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body)),
                downloadHandler = new DownloadHandlerBuffer(),
                timeout = _timeoutSeconds,
            };
            req.SetRequestHeader("Content-Type", "application/json");
            return req;
        }

        static async Awaitable<string> SendAsync(UnityWebRequest req, CancellationToken ct)
        {
            using (ct.Register(req.Abort))
            {
                await req.SendWebRequest();
            }

            ct.ThrowIfCancellationRequested();
            if (req.result != UnityWebRequest.Result.Success)
                throw new BackendException($"{req.responseCode} {req.error}", req.responseCode);
            return req.downloadHandler.text;
        }
    }

    /// <summary>Reply of /v1/speech/transcribe.</summary>
    public sealed class TranscriptResult
    {
        [JsonProperty("text")] public string Text { get; set; }
        [JsonProperty("language")] public string Language { get; set; }
        [JsonProperty("avg_logprob")] public double? AvgLogprob { get; set; }
    }

    public sealed class BackendException : Exception
    {
        public BackendException(string message, long statusCode = 0) : base(message) => StatusCode = statusCode;

        /// <summary>HTTP status (0 = no response: backend down, timeout, aborted).</summary>
        public long StatusCode { get; }
    }
}
