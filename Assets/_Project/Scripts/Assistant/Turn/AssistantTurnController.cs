using System;
using System.Collections.Generic;
using System.Threading;
using HorizonVR.Actions;
using HorizonVR.Backend;
using HorizonVR.Backend.Contracts;
using HorizonVR.Core;
using HorizonVR.Interaction;
using HorizonVR.Platform;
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
        [SerializeField, Tooltip("Optional: any IAvatarView (an AssistantAvatar persona, FabRobot)")] MonoBehaviour avatar;
        [SerializeField] InputCondition condition = InputCondition.M;
        [SerializeField, Tooltip("Optional; empty = BackendSettings (Resources/HorizonVR), launch argument or saved override")]
        string backendUrlOverride = "";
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

        /// <summary>The status line (caption in the headset, box on the desktop): the idle hint until something happens.</summary>
        public string Status
        {
            get => _showIdle ? IdleStatus : _status;
            private set { _status = value; _showIdle = false; }
        }

        string _status = "";
        bool _showIdle = true;
        HandsFreeVoice _voice;

        /// <summary>The avatar (or fallback player) is playing a reply right now.</summary>
        public bool IsSpeaking => player != null && player.IsPlaying;

        /// <summary>Listening without a button (see <see cref="HandsFreeVoice"/>).</summary>
        public bool HandsFree => _voice != null && _voice.isActiveAndEnabled && _voice.Active;

        /// <summary>The backend this assistant talks to (see <see cref="BackendSettings"/>).</summary>
        public string BackendUrl { get; private set; }
        public TurnRecord LastTurn { get; private set; }
        public event Action<TurnRecord> TurnCompleted;

        /// <summary>The scenario this assistant currently serves (null in the hub).</summary>
        public ScenarioRuntime Runtime => runtime;

        /// <summary>The scenario's persona avatar (voice, backend persona), or null (no avatar / FabRobot).</summary>
        public AssistantAvatar PersonaAvatar => avatar as AssistantAvatar;

        void Awake()
        {
            // Lives in the base scene: the rig is next to it, the scenario (runtime, avatar) comes and goes.
            if (pointing == null) pointing = FindAnyObjectByType<PointingProvider>();
            if (gaze == null) gaze = FindAnyObjectByType<GazeProvider>();
            _ownPlayer = player != null ? player : GetComponentInChildren<SpeechPlayer>();
            if (GetComponent<HeadsetStatusCaption>() == null) gameObject.AddComponent<HeadsetStatusCaption>(); // status in the headset
            _voice = GetComponent<HandsFreeVoice>();
            if (_voice == null) _voice = gameObject.AddComponent<HandsFreeVoice>(); // always listening (VAD), PTT stays a fallback
            if (GetComponent<RemoteCommandInbox>() == null) gameObject.AddComponent<RemoteCommandInbox>(); // adb debug turns
        }

        static string TalkKey => HorizonControls.Hint(HorizonControls.PushToTalk);
        static string TypeHint => HorizonControls.InHeadset ? "." : ", or type below.";

        /// <summary>"Just talk to Sam — I'm listening." (hands-free) or "Hold V to talk…" (push-to-talk only).</summary>
        string IdleStatus
        {
            get
            {
                if (runtime == null) return "Pick a scenario from the menu.";
                var who = PersonaAvatar != null ? PersonaAvatar.DisplayName : null;
                if (HandsFree)
                    return HorizonControls.InHeadset
                        ? $"Just talk to {who ?? "me"} — I'm listening."
                        : $"Just talk to {who ?? "me"} — I'm listening. (Or hold {TalkKey}, or type below.)";
                if (_voice != null && _voice.Enabled && runtime.IsInitialised) return "Starting the microphone…";
                return who != null ? $"Hold {TalkKey} to talk to {who}{TypeHint}" : $"Hold {TalkKey} to talk{TypeHint}";
            }
        }

        string RetryHint => HandsFree ? "Just say it again." : $"Hold {TalkKey} and try again.";

        void Start()
        {
            if (Backend != null) return; // a stub was injected (tests, offline demo)
            BackendUrl = BackendSettings.ResolveUrl(backendUrlOverride, out var source);
            Debug.Log($"[HorizonVR] Assistant backend: {BackendUrl} (from {source}); platform {Application.platform}, XR {HorizonControls.InHeadset}");
            _ = BackendSettings.ProbeAsync(BackendUrl);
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
            player = PersonaAvatar != null && PersonaAvatar.Voice != null ? PersonaAvatar.Voice : _ownPlayer; // the avatar speaks
            Busy = false;
            ShowIdle();
        }

        /// <summary>The persona avatar in the served scenario's scene (else any), else the old FabRobot.</summary>
        MonoBehaviour FindAvatar()
        {
            AssistantAvatar any = null;
            foreach (var a in FindObjectsByType<AssistantAvatar>(FindObjectsSortMode.None))
            {
                if (runtime != null && a.gameObject.scene == runtime.gameObject.scene) return a;
                any ??= a;
            }

            return any != null ? any : FindAnyObjectByType<HorizonAvatarController>();
        }

        void Remember(ActionOutcomeRecord outcome)
        {
            _sinceLastTurn.Add(outcome);
            if (_sinceLastTurn.Count > 6) _sinceLastTurn.RemoveAt(0);
        }

        public void SetStatus(string status) => Status = status;
        /// <summary>Back to the idle hint ("Just talk to Sam…").</summary>
        public void ShowIdle() => _showIdle = true;

        /// <summary>The user is talking: "Listening…" and the avatar's listen state.</summary>
        public void ShowListening(bool handsFree = true)
        {
            Status = handsFree ? "Listening…" : $"Listening… (release {TalkKey} to send)";
            Feedback.Listening();
        }

        /// <summary>Stop the reply that is playing (push-to-talk pressed, or barge-in).</summary>
        public void StopSpeaking()
        {
            if (player != null) player.Stop();
        }

        public Awaitable<TurnRecord> SubmitTextAsync(string text) => RunTurn("text", text, null, Time.unscaledTime);

        /// <param name="startedAt">When the user started speaking (Time.unscaledTime); default = now - duration.
        /// Pointing/gaze are resolved over the utterance window, so "bring that" uses what was pointed at while
        /// speaking even if the controller is lowered before transcription ends.</param>
        public Awaitable<TurnRecord> SubmitSpeechAsync(float[] samples, int sampleRate, float? startedAt = null) =>
            RunTurn("speech", null, WavCodec.Encode(samples, sampleRate),
                startedAt ?? Time.unscaledTime - samples.Length / (float)Mathf.Max(1, sampleRate));

        AvatarFeedback Feedback => _avatar ??= new AvatarFeedback(avatar as IAvatarView, runtime != null ? runtime.GetComponent<SceneRegistry>() : null);

        async Awaitable<TurnRecord> RunTurn(string mode, string text, byte[] wav, float startedAt)
        {
            if (Busy || runtime == null || !runtime.IsInitialised) return null;
            Busy = true;
            Backend ??= new HttpAssistantBackend(BackendUrl ?? BackendSettings.ResolveUrl(backendUrlOverride), timeoutSeconds);
            _applier ??= new ReplyApplier(runtime);
            var rec = new TurnRecord { InputMode = mode, Condition = condition.ToString(), Transcript = text };
            var now = Time.unscaledTime; // capture the deictic target now, before STT/LLM latency
            rec.PointedId = pointing != null ? pointing.TargetDuring(startedAt, now) : null;
            rec.GazedId = gaze != null ? gaze.TargetDuring(startedAt, now) : null;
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

                if (wav != null && HandsFree && TranscriptFilter.IsNoise(rec.Transcript))
                {
                    rec.ReplyKind = "ignored"; // hands-free noise / echo / STT hallucination: stay quiet, keep listening
                    ShowIdle();
                }
                else if (string.IsNullOrWhiteSpace(rec.Transcript))
                    await Speak(rec, $"Sorry, I didn't catch that. {RetryHint}", ct);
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
                rec.PointedId, rec.GazedId,
                _sinceLastTurn, _history);
            request.RequestId = rec.RequestId;
            request.Persona = PersonaAvatar != null ? PersonaAvatar.PersonaKey : null; // null = the scenario's default persona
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
                    var audio = await Backend.SynthesizeAsync(speech, PersonaAvatar != null ? PersonaAvatar.VoiceId : null, ct);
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
