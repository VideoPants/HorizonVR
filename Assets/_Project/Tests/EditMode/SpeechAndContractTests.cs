using System.Collections.Generic;
using HorizonVR.Actions;
using HorizonVR.Assistant;
using HorizonVR.Backend.Contracts;
using HorizonVR.Speech;
using NUnit.Framework;
using Wire = HorizonVR.Backend.Contracts;

namespace HorizonVR.Tests.EditMode
{
    public class SpeechAndContractTests
    {
        [Test]
        public void Wav_RoundTrips16BitPcm()
        {
            var samples = new[] { 0f, 0.5f, -0.5f, 1f, -1f };
            var decoded = WavCodec.Decode(WavCodec.Encode(samples, 16000), out var rate, out var channels);
            Assert.AreEqual(16000, rate);
            Assert.AreEqual(1, channels);
            Assert.AreEqual(samples.Length, decoded.Length);
            for (var i = 0; i < samples.Length; i++) Assert.AreEqual(samples[i], decoded[i], 0.001f);
        }

        [Test]
        public void ProposedAction_MapsToAssistantRequest_WithParameters()
        {
            var request = ContractMapper.ToRequest(new ActionElement
            {
                Action = ActionType.Rotate,
                TargetId = "KB01_Bowl",
                Parameters = new Dictionary<string, object> { ["degrees"] = 45.5 },
            });
            Assert.AreEqual(ActionVerb.Rotate, request.Verb);
            Assert.AreEqual(ActionSource.Assistant, request.Source);
            Assert.AreEqual("45.5", request.Parameters["degrees"]);
        }

        [Test]
        public void RefusedOutcome_MapsReasonToWire()
        {
            var record = new ActionOutcomeRecord(new ActionRequest(ActionVerb.Move, "KT01_Tomato", "KB01_Bowl"),
                ValidationResult.Fail(Actions.ValidationReason.WrongStep, "Not yet."), 3);
            var outcome = ContractMapper.ToOutcome(record);
            Assert.IsFalse(outcome.Accepted);
            Assert.AreEqual(Wire.ValidationReason.WrongStep, outcome.Reason);
            Assert.AreEqual(ActionType.Move, outcome.Action.Action);
            Assert.AreEqual("KB01_Bowl", outcome.Action.DestinationId);
        }
    }
}
