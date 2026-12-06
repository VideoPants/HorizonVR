using System;
using System.Collections;
using System.Collections.Generic;
using HorizonVR.Assistant;
using HorizonVR.Backend.Contracts;
using HorizonVR.Core;
using HorizonVR.Speech;
using HorizonVR.Telemetry;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static HorizonVR.Scenarios.Cooking.CookingIds;

namespace HorizonVR.Tests.PlayMode
{
    /// <summary>Assistant turns in the real Kitchen scene against a stub backend (no network, no models).</summary>
    public class AssistantTurnTests : KitchenSceneFixture
    {
        AssistantTurnController _turn;
        StubAssistantBackend _backend;
        GameObject _host;
        TurnRecord _record;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return LoadKitchen();
            _host = new GameObject("TestAssistant");
            _host.AddComponent<AudioSource>();
            _host.AddComponent<SpeechPlayer>();
            _turn = _host.AddComponent<AssistantTurnController>(); // finds the Kitchen runtime and the player
            _backend = new StubAssistantBackend();
            _turn.Backend = _backend;
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            UnityEngine.Object.Destroy(_host);
            yield return UnloadKitchen();
        }

        IEnumerator Run(Func<Awaitable<TurnRecord>> start)
        {
            var done = false;
            async void Go()
            {
                _record = await start();
                done = true;
            }

            Go();
            for (var frames = 0; !done && frames < 600; frames++) yield return null;
            Assert.IsTrue(done, "turn did not finish");
            Assert.IsNotNull(_record);
            yield return null; // telemetry is sent after the turn
            yield return null;
        }

        [UnityTest]
        public IEnumerator TypedTurn_SendsSceneState_AndExecutesValidatedAction()
        {
            _backend.Reply = _ => StubAssistantBackend.Action("That's the tomato.", ActionType.Select, Tomato);
            yield return Run(() => _turn.SubmitTextAsync("select the tomato"));

            var request = _backend.Requests[0];
            Assert.AreEqual("select the tomato", request.Input.Transcript);
            Assert.AreEqual("identify", request.Scene.CurrentStepId);
            Assert.AreEqual(Scenario.Cooking, request.Scene.Scenario);
            Assert.IsTrue(request.Scene.Objects.Exists(o => o.Id == Spoon2 && o.Type == "spoon"));
            Assert.Contains(Sink, request.Scene.Destinations);

            Assert.IsTrue(LastOutcome.Accepted, LastOutcome.ToString());
            Assert.IsTrue(World.HasFlag(Tomato, ObjectFlags.Identified));
            Assert.AreEqual("That's the tomato.", _record.Speech);
            CollectionAssert.AreEqual(new[] { "That's the tomato." }, _backend.Spoken);
            var playing = false;
            foreach (var p in UnityEngine.Object.FindObjectsByType<SpeechPlayer>(FindObjectsSortMode.None)) playing |= p.IsPlaying;
            Assert.IsTrue(playing, "reply audio plays (the chef's voice)");
            AssertTimings("llm", "validate", "tts", "total");
            Assert.AreEqual(TurnRecord.EventType, _backend.Events[0].type);
        }

        [UnityTest]
        public IEnumerator SpokenTurn_TranscribesThenProposes()
        {
            _backend.Transcript = "pick the lettuce";
            _backend.Reply = _ => StubAssistantBackend.Action("Here is the lettuce.", ActionType.Select, Lettuce);
            yield return Run(() => _turn.SubmitSpeechAsync(new float[16000], MicrophoneRecorder.SampleRate));

            Assert.AreEqual("pick the lettuce", _backend.Requests[0].Input.Transcript);
            Assert.AreEqual("speech", _record.InputMode);
            Assert.IsTrue(World.HasFlag(Lettuce, ObjectFlags.Identified));
            AssertTimings("stt", "llm", "validate", "tts", "total");
        }

        [UnityTest]
        public IEnumerator UserOutcomes_AreSentAsLastOutcomes()
        {
            UserInteractionEventsHelper.Drop(Tomato, Bowl); // wrong step: refused by the validator
            _backend.Reply = _ => new AssistantReply { Kind = ReplyKind.Guidance, Speech = "First find the vegetables." };
            yield return Run(() => _turn.SubmitTextAsync("what now"));

            var last = _backend.Requests[0].LastOutcomes;
            Assert.IsTrue(last.Exists(o => !o.Accepted && o.Action.TargetId == Tomato && o.Reason.HasValue));
        }

        [UnityTest]
        public IEnumerator Clarification_ExecutesNothing_HighlightsBothSpoons()
        {
            var version = World.Version;
            _backend.Reply = _ => new AssistantReply
            {
                Kind = ReplyKind.Clarification,
                Speech = "Which spoon do you mean, KS01 or KS02? You can point at it.",
                Clarification = new Clarification { Question = "Which spoon?", CandidateIds = new List<string>(Spoons) },
                HighlightIds = new List<string>(Spoons),
                Gesture = Gesture.Point,
            };
            yield return Run(() => _turn.SubmitTextAsync("hand me the spoon"));

            Assert.AreEqual(version, World.Version, "nothing executed");
            Assert.IsTrue(World.HasFlag(Spoon1, ObjectFlags.Highlighted) && World.HasFlag(Spoon2, ObjectFlags.Highlighted));
            Assert.AreEqual("clarification", _record.ReplyKind);
            StringAssert.StartsWith("Which spoon", _record.Speech);
        }

        [UnityTest]
        public IEnumerator InvalidProposal_IsRefused_AndExplained()
        {
            _backend.Reply = _ => StubAssistantBackend.Action("Putting it in the bowl.", ActionType.Move, Tomato, Bowl);
            yield return Run(() => _turn.SubmitTextAsync("put the tomato in the bowl"));

            Assert.IsFalse(LastOutcome.Accepted);
            Assert.AreEqual(Counter, World.LocationOf(Tomato));
            Assert.AreEqual(LastOutcome.Result.Message, _record.Speech, "the avatar explains the refusal");
            Assert.IsFalse(World.HasFlag(Tomato, ObjectFlags.Identified));
        }

        [UnityTest]
        public IEnumerator ErrorReply_SpeaksSafeMessage()
        {
            var version = World.Version;
            _backend.Reply = _ => new AssistantReply
            {
                Kind = ReplyKind.Error,
                Error = "llm_unavailable:credits",
                Speech = "My language model is out of credits right now. You can keep going by hand.",
            };
            yield return Run(() => _turn.SubmitTextAsync("rinse everything"));

            Assert.AreEqual(version, World.Version);
            Assert.AreEqual("llm_unavailable:credits", _record.Error);
            StringAssert.Contains("out of credits", _backend.Spoken[0]);
        }

        [UnityTest]
        public IEnumerator BackendDown_FallsBackWithoutThrowing()
        {
            _backend.Offline = true;
            yield return Run(() => _turn.SubmitTextAsync("select the tomato"));

            StringAssert.StartsWith("backend_unavailable", _record.Error);
            StringAssert.Contains("keep going by hand", _record.Speech);
            Assert.IsFalse(_turn.Busy);
        }

        void AssertTimings(params string[] stages)
        {
            foreach (var s in stages)
                Assert.IsTrue(_record.Timer.Stages.ContainsKey(s + "_ms"), $"missing {s}_ms");
        }
    }

    static class UserInteractionEventsHelper
    {
        public static void Drop(string id, string zone) => HorizonVR.Interaction.UserInteractionEvents.RaiseDrop(id, zone);
    }
}
