using System;
using System.Collections;
using HorizonVR.Actions;
using HorizonVR.Assistant;
using HorizonVR.Backend.Contracts;
using HorizonVR.Core;
using HorizonVR.Interaction;
using HorizonVR.Speech;
using HorizonVR.Telemetry;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using static HorizonVR.Scenarios.PCAssembly.PCAssemblyIds;

namespace HorizonVR.Tests.PlayMode
{
    /// <summary>PC Assembly end to end in the real scene: its own helper, fitted install spots, the full build.</summary>
    public class PCAssemblyFlowTests : PCAssemblySceneFixture
    {
        GameObject _host;

        [UnitySetUp] public IEnumerator SetUp() => LoadScenario();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            Time.timeScale = 1f;
            if (_host != null) UnityEngine.Object.Destroy(_host);
            return UnloadScenario();
        }

        [UnityTest]
        public IEnumerator SceneHasItsOwnHelper_AndEveryPartOnTheBench()
        {
            var helper = SceneObject<AssistantAvatar>();
            Assert.IsInstanceOf<AssemblyHelperAvatar>(helper, "PC Assembly's assistant is the technician");
            Assert.AreEqual("pc_technician", helper.PersonaKey);
            Assert.AreEqual("am_michael", helper.VoiceId);
            Assert.IsTrue(helper.GetComponent<Animator>().isHuman);
            yield return null;
            Assert.IsTrue(helper.GetComponent<AvatarBodyActor>().CanWalk, "helper stands on the PC NavMesh");

            foreach (var (id, _) in Parts)
            {
                Assert.AreEqual(Workbench, World.LocationOf(id), id);
                Assert.IsNotNull(Obj(id).GetComponent<GrabbableTaskObject>(), id);
            }

            Assert.AreEqual("install_cpu", CurrentStep);
            Assert.IsTrue(World.HasFlag(Cpu, ObjectFlags.Highlighted), "step focus is highlighted");
        }

        [UnityTest]
        public IEnumerator AssistantInstallsCpu_HelperCarriesItToTheSocket()
        {
            var body = SceneObject<AvatarBodyActor>();
            yield return null;
            var cpu = Obj(Cpu);
            var start = body.transform.position;
            Assert.IsTrue(ZoneOf(Motherboard).TryGetFit(Cpu, "cpu", null, out var socket));

            var outcome = Runtime.Executor.Execute(new ActionRequest(ActionVerb.Move, Cpu, Motherboard, ActionSource.Assistant), World);
            Assert.IsTrue(outcome.Accepted, outcome.ToString());
            Assert.AreEqual(Motherboard, World.LocationOf(Cpu));
            Assert.AreEqual("install_ram", CurrentStep);
            Assert.IsTrue(body.IsBusy);

            Time.timeScale = 3f;
            var carried = false;
            var walked = 0f;
            var end = Time.realtimeSinceStartup + 25f;
            while (body.IsBusy && Time.realtimeSinceStartup < end)
            {
                carried |= body.CarryingId == Cpu;
                walked = Mathf.Max(walked, Vector3.Distance(start, body.transform.position));
                yield return null;
            }

            Assert.IsFalse(body.IsBusy, "finished");
            Assert.IsTrue(carried, "the CPU was in the helper's hand");
            Assert.Greater(walked, 0.3f, "the helper walked to the bench");
            Assert.Less(Vector3.Distance(cpu.position, socket.position), 0.02f, "seated in the socket");
            Assert.AreSame(socket, cpu.parent, "rides with the motherboard");
        }

        [UnityTest]
        public IEnumerator AssistantInstallsBothRamSticksInOneReply_EachGetsItsOwnSlot()
        {
            var body = SceneObject<AvatarBodyActor>();
            yield return null;
            UserInteractionEvents.RaiseGrab(Cpu);
            UserInteractionEvents.RaiseDrop(Cpu, Motherboard);
            Assert.AreEqual("install_ram", CurrentStep);

            foreach (var ram in RamSticks) // two moves in one reply: the second is planned while the first is still carried
                Assert.IsTrue(Runtime.Executor.Execute(new ActionRequest(ActionVerb.Move, ram, Motherboard, ActionSource.Assistant), World).Accepted, ram);

            Time.timeScale = 3f;
            var end = Time.realtimeSinceStartup + 40f;
            while (body.IsBusy && Time.realtimeSinceStartup < end) yield return null;
            Assert.IsFalse(body.IsBusy, "finished");
            Assert.AreNotSame(Obj(Ram1).parent, Obj(Ram2).parent, "each stick in its own slot");
            StringAssert.StartsWith("RamSlot_", Obj(Ram1).parent.name);
            StringAssert.StartsWith("RamSlot_", Obj(Ram2).parent.name);
        }

        [UnityTest]
        public IEnumerator FullBuildByHand_IncludingWrongOrderRecovery()
        {
            void Drop(string id, string zone)
            {
                UserInteractionEvents.RaiseGrab(id);
                UserInteractionEvents.RaiseDrop(id, zone);
            }

            Drop(Ram1, Motherboard);
            Assert.AreEqual(HorizonVR.Actions.ValidationReason.WrongStep, LastOutcome.Result.Reason, "RAM before CPU");
            Assert.AreEqual(Workbench, World.LocationOf(Ram1));

            Drop(Cpu, Motherboard);
            Assert.IsTrue(LastOutcome.Accepted, LastOutcome.ToString());
            foreach (var ram in RamSticks) Drop(ram, Motherboard);
            Assert.AreNotSame(Obj(Ram1).parent, Obj(Ram2).parent, "each stick gets its own slot");
            Assert.AreEqual("mount_motherboard", CurrentStep);

            Drop(Motherboard, Case);
            Assert.IsTrue(LastOutcome.Accepted, LastOutcome.ToString());
            Assert.IsTrue(Obj(Cpu).IsChildOf(ZoneAnchor(Case).parent), "the board takes its parts into the case");
            foreach (var part in CaseParts) Drop(part, Case);
            foreach (var part in Cards) Drop(part, Motherboard);
            Assert.AreEqual("finish", CurrentStep);

            UserInteractionEvents.RaiseConfirm(Case);
            Assert.IsTrue(LastOutcome.Accepted, LastOutcome.ToString());
            Assert.IsTrue(Runtime.Progress.IsComplete);
            yield return null;
        }

        [UnityTest]
        public IEnumerator AssistantTurn_SendsTheTechnicianPersona_AndSpeaksWithHisVoice()
        {
            _host = new GameObject("TestAssistant");
            _host.AddComponent<AudioSource>();
            _host.AddComponent<SpeechPlayer>();
            var turn = _host.AddComponent<AssistantTurnController>();
            var backend = new StubAssistantBackend
            {
                Reply = _ => StubAssistantBackend.Action("Seating the CPU now.", ActionType.Move, Cpu, Motherboard),
            };
            turn.Backend = backend;

            TurnRecord record = null;
            async void Go() => record = await turn.SubmitTextAsync("install the CPU");
            Go();
            for (var frames = 0; record == null && frames < 600; frames++) yield return null;
            Assert.IsNotNull(record, "turn did not finish");

            var request = backend.Requests[0];
            Assert.AreEqual(Scenario.PcAssembly, request.Scene.Scenario);
            Assert.AreEqual("pc_technician", request.Persona);
            Assert.AreEqual("install_cpu", request.Scene.CurrentStepId);
            Assert.IsTrue(request.Scene.Objects.Exists(o => o.Id == Ram2 && o.Type == "ram"));
            CollectionAssert.AreEqual(new[] { "am_michael" }, backend.Voices);
            Assert.IsTrue(LastOutcome.Accepted, LastOutcome.ToString());
            Assert.AreEqual(Motherboard, World.LocationOf(Cpu));
            Assert.AreSame(SceneObject<AssistantAvatar>(), turn.PersonaAvatar);
        }
    }
}
