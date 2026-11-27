using System;
using System.Collections.Generic;
using System.Threading;
using HorizonVR.Actions;
using HorizonVR.Backend;
using HorizonVR.Backend.Contracts;
using HorizonVR.Core;
using HorizonVR.Interaction;
using HorizonVR.Scenarios;
using HorizonVR.Speech;
using HorizonVR.Telemetry;
using UnityEngine;

namespace HorizonVR.Assistant
{
    /// <summary>
    /// One assistant turn: (speech → transcribe) → propose with the live scene → Unity validates and executes →
    /// cues + avatar → synthesize → play → telemetry event with stage timings. The backend only proposes.
    /// </summary>
    public sealed class AssistantTurnController : MonoBehaviour
    {
        const string Offline = "I can't reach my assistant service right now. You can keep going by hand.";

        [SerializeField] ScenarioRuntime runtime;
        [SerializeField] SpeechPlayer player;
        [SerializeField] PointingProvider pointing;
        [SerializeField] GazeProvider gaze;
        [SerializeField, Tooltip("Optional: any IAvatarView (chef, FabRobot)")] MonoBehaviour avatar;
        [SerializeField] InputCondition condition = InputCondition.M;
        [SerializeField] string backendUrl = "http://127.0.0.1:8000";
        [SerializeField, Range(3, 30)] int timeoutSeconds = 10;
        [SerializeField] bool speakReplies = true;

        readonly List<ActionOutcomeRecord> _sinceLastTurn = new List<ActionOutcomeRecord>();
        readonly List<string> _history = new List<string>();
        string _sessionId = Guid.NewGuid().ToString("N");
        ReplyApplier _applier;
        AvatarFeedback _avatar;
        SpeechPlayer _ownPlayer;
        CancellationTokenSource _scenarioCts;

        /// <summary>Swap in a stub (tests, offline demo). Defaults to HTTP on first use.</summary>
        public IAssistantBackend Backend { get; set; }
        public bool Busy { get; private set; }
        public string Status { get; private set; } = "Hold V to talk, or type below.";
        public TurnRecord LastTurn { get; private set; }
        public event Action<TurnRecord> TurnCompleted;

        /// <summary>The scenario this assistant currently serves (null in the hub).</summary>
        public ScenarioRuntime Runtime => runtime;

        void Awake()
        {
            // Lives in the base scene: the rig is next to it, the scenario (runtime, avatar) comes and goes.
            if (pointing == null) pointing = FindAnyObjectByType<PointingProvider>();
            if (gaze == null) gaze = FindAnyObjectByType<GazeProvider>();
            _ownPlayer = player != null ? player : GetComponentInChildren<SpeechPlayer>();
        }

        void OnEnable()
        {
            ScenarioRuntime.ActiveChanged += Bind;
            Bind(runtime != null ? runtime : ScenarioRuntime.Active != null ? ScenarioRuntime.Active : FindAnyObjectByType<ScenarioRuntime>());
        }

        void OnDisable()
        {
            ScenarioRuntime.ActiveChanged -= Bind;
            if (runtime != null) runtime.OutcomeProcessed -= Remember;
        }

        /// <summary>Serve another scenario: forget the old one's history, avatar and any turn still running.</summary>
        void Bind(ScenarioRuntime next)
        {
            if (runtime != null) runtime.OutcomeProcessed -= Remember;
            var changed = next != runtime;
            runtime = next;
            if (runtime != null) runtime.OutcomeProcessed += Remember;
            if (!changed && _applier != null) return;

            _scenarioCts?.Cancel();
            _scenarioCts?.Dispose();
            _scenarioCts = null;
            _sinceLastTurn.Clear();
            _history.Clear();
            _applier = null;
            _avatar = null;
            _sessionId = Guid.NewGuid().ToString("N");
            if (player != null && player != _ownPlayer) player.Stop();
            avatar = FindAvatar();
            player = avatar is ChefAvatarController chef && chef.Voice != null ? chef.Voice : _ownPlayer; // the chef speaks
            Busy = false;
            Status = runtime == null ? "Pick a scenario from the menu." : "Hold V to talk, or type below.";
        }

        static MonoBehaviour FindAvatar()
        {
            MonoBehaviour found = FindAnyObjectByType<ChefAvatarController>();
            if (found == null) found = FindAnyObjectByType<HorizonAvatarController>();
            return found;
        }

        void Remember(ActionOutcomeRecord outcome)
        {
            _sinceLastTurn.Add(outcome);
            if (_sinceLastTurn.Count > 6) _sinceLastTurn.RemoveAt(0);
        }

        public void SetStatus(string status) => Status = status;
        public void ShowListening() { Status = "Listening… (release V to send)"; Feedback.Listening(); }

        public Awaitable<TurnRecord> SubmitTextAsync(string text) => RunTurn("text", text, null);

        public Awaitable<TurnRecord> SubmitSpeechAsync(float[] samples, int sampleRate) =>
            RunTurn("speech", null, WavCodec.Encode(samples, sampleRate));

        AvatarFeedback Feedback => _avatar ??= new AvatarFeedback(avatar as IAvatarView, runtime != null ? runtime.GetComponent<SceneRegistry>() : null);

        async Awaitable<TurnRecord> RunTurn(string mode, string text, byte[] wav)
        {
            if (Busy || runtime == null || !runtime.IsInitialised) return null;
            Busy = true;
            Backend ??= new HttpAssistantBackend(backendUrl, timeoutSeconds);
            _applier ??= new ReplyApplier(runtime);
            var rec = new TurnRecord { InputMode = mode, Condition = condition.ToString(), Transcript = text };
            _scenarioCts ??= CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            var ct = _scenarioCts.Token;
            var served = runtime;
            try
            {
                Feedback.Thinking();
                if (wav != null)
                {
                    Status = "Transcribing…";
                    rec.Timer.Begin();
                    rec.Transcript = (await Backend.TranscribeAsync(wav, ct))?.Trim();
                    rec.Timer.End("stt");
                }

                if (string.IsNullOrWhiteSpace(rec.Transcript))
                    await Speak(rec, "Sorry, I didn't catch that. Hold V and try again.", ct);
                else
                    await ProposeAndApply(rec, ct);
            }
            catch (Exception e) when (e is not OperationCanceledException)
            {
                rec.Error = e is BackendException ? $"backend_unavailable: {e.Message}" : $"turn_failed: {e.Message}";
                rec.ReplyKind ??= "error";
                Debug.LogWarning($"[Assistant] {rec.Error}", this);
                await Speak(rec, Offline, ct, synthesize: false);
            }
            catch (OperationCanceledException) { return null; }
            finally { if (served == runtime) Busy = false; }

            if (served != runtime) return null; // scenario switched mid-turn

            LastTurn = rec;
            Debug.Log($"[Assistant] {rec.Summary()}", this);
            TurnCompleted?.Invoke(rec);
            _ = Log(rec);
            return rec;
        }

        async Awaitable ProposeAndApply(TurnRecord rec, CancellationToken ct)
        {
            Status = $"You: \"{rec.Transcript}\" — thinking…";
            rec.StepBefore = runtime.Progress?.Current?.id;
            var request = SceneStateBuilder.Build(runtime, rec.Transcript, condition,
                pointing != null ? pointing.PointedObjectId : null, gaze != null ? gaze.GazedObjectId : null,
                _sinceLastTurn, _history);
            request.RequestId = rec.RequestId;
            rec.Timer.Begin();
            var reply = await Backend.ProposeAsync(request, ct);
            rec.Timer.End("llm");
            _sinceLastTurn.Clear();

            rec.Timer.Begin();
            var applied = _applier.Apply(reply);
            rec.Timer.End("validate");
            rec.ReplyKind = reply.Kind.ToString().ToLowerInvariant();
            rec.Error = reply.Error;
            rec.Profile = reply.Profile;
            rec.Model = reply.Model;
            rec.BackendLatencyMs = reply.LatencyMs;
            rec.Proposals.AddRange(applied.Proposals);
            foreach (var o in applied.Outcomes) rec.Outcomes.Add(o.ToString());
            rec.StepAfter = runtime.Progress?.Current?.id;
            Feedback.Reply(reply, applied);
            AddHistory(rec.Transcript, applied.Speech);
            await Speak(rec, applied.Speech, ct);
        }

        async Awaitable Speak(TurnRecord rec, string speech, CancellationToken ct, bool synthesize = true)
        {
            rec.Speech = speech;
            Status = $"You: \"{rec.Transcript}\"\nAssistant: {speech}";
            if (speakReplies && synthesize && player != null && !string.IsNullOrEmpty(speech))
            {
                rec.Timer.Begin();
                try
                {
                    var audio = await Backend.SynthesizeAsync(speech, ct);
                    rec.Timer.End("tts");
                    player.Play(audio);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    rec.Timer.End("tts");
                    rec.Error ??= $"tts_unavailable: {e.Message}";
                }
            }

            rec.Timer.Finish();
        }

        void AddHistory(string transcript, string speech)
        {
            _history.Add($"user: {transcript}");
            _history.Add($"assistant: {speech}");
            while (_history.Count > 6) _history.RemoveAt(0);
        }

        async Awaitable Log(TurnRecord rec)
        {
            try { await Backend.LogEventAsync(TurnRecord.EventType, rec.RequestId, _sessionId, rec.ToPayload(), default); }
            catch (Exception e) { Debug.LogWarning($"[Assistant] telemetry not sent: {e.Message}", this); }
        }
    }
}
