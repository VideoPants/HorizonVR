using System.Collections.Generic;
using HorizonVR.Actions;
using HorizonVR.Assistant;
using HorizonVR.Backend.Contracts;
using HorizonVR.Interaction;
using HorizonVR.Scenarios.Cooking;
using NUnit.Framework;
using Wire = HorizonVR.Backend.Contracts;

namespace HorizonVR.Tests.EditMode
{
    /// <summary>Deictic pointing over the utterance window, hands-free noise filter, procedure on the wire, reply speech.</summary>
    public class PointingAndAgentTests
    {
        [Test]
        public void PointedDuringSpeech_Wins_EvenIfLoweredBeforeSubmit()
        {
            var h = new TargetHistory();
            for (var t = 0f; t < 1f; t += 0.05f) h.Record(t, null);
            for (var t = 1f; t < 2.5f; t += 0.05f) h.Record(t, "KT01_Tomato"); // pointing while speaking
            for (var t = 2.5f; t < 4f; t += 0.05f) h.Record(t, null); // controller lowered, STT still running
            Assert.AreEqual("KT01_Tomato", h.Resolve(1.2f, 3.0f));
        }

        [Test]
        public void LongestPointedTarget_Wins_AndPointThenSpeakIsSticky()
        {
            var h = new TargetHistory();
            for (var t = 0f; t < 0.3f; t += 0.05f) h.Record(t, "KC01_Cucumber"); // ray swept past
            for (var t = 0.3f; t < 2f; t += 0.05f) h.Record(t, "KT01_Tomato");
            Assert.AreEqual("KT01_Tomato", h.Resolve(0f, 2f));

            var sticky = new TargetHistory();
            sticky.Record(0f, "KB01_Bowl");
            for (var t = 0.1f; t < 5f; t += 0.05f) sticky.Record(t, null);
            Assert.AreEqual("KB01_Bowl", sticky.Resolve(3.5f, 5f), "pointed just before speaking");
            Assert.IsNull(sticky.Resolve(9.5f, 10f, sticky: 1f), "too long ago");
        }

        [TestCase("", true)]
        [TestCase("  Thank you. ", true)]
        [TestCase("you", true)]
        [TestCase("bring that to the sink", false)]
        [TestCase("yes", false)]
        public void HandsFreeNoise_IsDroppedSilently(string transcript, bool noise) =>
            Assert.AreEqual(noise, TranscriptFilter.IsNoise(transcript));

        [Test]
        public void Recipe_IsSentAsProcedure_WithGatesAndEffects()
        {
            var spec = ProcedureMapper.ToSpec(VegetableBowlRecipe.Build());
            Assert.AreEqual("vegetable_bowl", spec.Id);
            Assert.GreaterOrEqual(spec.Steps.Count, 5);
            var identify = spec.Steps[0];
            Assert.AreEqual(Wire.ConditionKind.HasFlag, identify.CompleteWhen[0].Kind);
            Assert.AreEqual("identified", identify.CompleteWhen[0].Flag);
            var rinse = spec.Steps.Find(s => s.Id == "rinse");
            Assert.AreEqual(ActionType.Move, rinse.Gates[0].Pattern.Action);
            Assert.AreEqual(CookingIds.Sink, rinse.Gates[0].Pattern.DestinationId);
            Assert.IsTrue(spec.Effects.Exists(e => e.Flag == "rinsed" && e.Subject == Wire.EffectSubject.Target));
            var json = Newtonsoft.Json.JsonConvert.SerializeObject(spec);
            StringAssert.Contains("\"complete_when\"", json);
        }

        [Test]
        public void ReplySpeech_KeepsOwnWords_WhenSomethingWasDone()
        {
            var reply = new AssistantReply { Kind = ReplyKind.Action, Speech = "Rinsing them now." };
            var applied = new AppliedReply();
            applied.Outcomes.Add(Outcome(true, null));
            applied.Outcomes.Add(Outcome(false, "Rinse it at the sink first."));
            Assert.AreEqual("Rinsing them now. Rinse it at the sink first.", ReplyApplier.ChooseSpeech(reply, applied));

            var nothing = new AppliedReply();
            nothing.Outcomes.Add(Outcome(false, "First: Find the tomato."));
            Assert.AreEqual("First: Find the tomato.", ReplyApplier.ChooseSpeech(reply, nothing));
        }

        static ActionOutcomeRecord Outcome(bool ok, string message) => new ActionOutcomeRecord(
            new ActionRequest(ActionVerb.Move, "KT01_Tomato", "KW01_Sink"),
            ok ? ValidationResult.Ok : ValidationResult.Fail(HorizonVR.Actions.ValidationReason.WrongStep, message), 1);
    }
}
