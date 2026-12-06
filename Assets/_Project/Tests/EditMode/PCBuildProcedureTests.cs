using HorizonVR.Actions;
using HorizonVR.Core;
using HorizonVR.Scenarios;
using HorizonVR.Scenarios.PCAssembly;
using NUnit.Framework;
using static HorizonVR.Scenarios.PCAssembly.PCAssemblyIds;

namespace HorizonVR.Tests.EditMode
{
    /// <summary>The PC build procedure: order of installs, gating, end state.</summary>
    public class PCBuildProcedureTests
    {
        WorldModel _world;
        RecipeDefinition _recipe;
        ActionExecutor _executor;

        [SetUp]
        public void SetUp()
        {
            _world = PCBuildProcedure.BuildStartWorld();
            _recipe = PCBuildProcedure.Build();
            _executor = new ActionExecutor(ActionCatalog.CreateDefault(), CommandSet.CreateDefault(), new RecipeRules(_recipe));
        }

        ActionOutcomeRecord Do(ActionVerb verb, string target, string destination = null) =>
            _executor.Execute(new ActionRequest(verb, target, destination), _world);

        string CurrentStep => StepEvaluator.Evaluate(_recipe, _world).Current?.id;

        [Test]
        public void StartsWithEveryPartOnTheWorkbench()
        {
            Assert.AreEqual("install_cpu", CurrentStep);
            foreach (var (id, _) in Parts) Assert.AreEqual(Workbench, _world.LocationOf(id), id);
        }

        [Test]
        public void RamBeforeCpu_IsRefusedAsWrongStep()
        {
            var outcome = Do(ActionVerb.Move, Ram1, Motherboard);
            Assert.IsFalse(outcome.Accepted);
            Assert.AreEqual(ValidationReason.WrongStep, outcome.Result.Reason);
            Assert.AreEqual(Workbench, _world.LocationOf(Ram1));
        }

        [Test]
        public void FinishingEarly_IsRefused()
        {
            Assert.IsTrue(Do(ActionVerb.Move, Cpu, Motherboard).Accepted);
            Assert.IsFalse(Do(ActionVerb.Confirm, Case).Accepted);
        }

        [Test]
        public void HappyPathReachesTheEndState()
        {
            Assert.IsTrue(Do(ActionVerb.Move, Cpu, Motherboard).Accepted);
            Assert.IsTrue(_world.HasFlag(Cpu, ObjectFlags.Installed));
            Assert.AreEqual("install_ram", CurrentStep);
            foreach (var ram in RamSticks) Assert.IsTrue(Do(ActionVerb.Move, ram, Motherboard).Accepted, ram);
            Assert.AreEqual("mount_motherboard", CurrentStep);
            Assert.IsTrue(Do(ActionVerb.Move, Motherboard, Case).Accepted);
            foreach (var part in CaseParts) Assert.IsTrue(Do(ActionVerb.Move, part, Case).Accepted, part);
            foreach (var part in Cards) Assert.IsTrue(Do(ActionVerb.Move, part, Motherboard).Accepted, part);
            Assert.AreEqual("finish", CurrentStep);
            Assert.IsTrue(Do(ActionVerb.Confirm, Case).Accepted);
            Assert.IsTrue(_world.HasFlag(Case, ObjectFlags.Completed));
            Assert.IsTrue(StepEvaluator.Evaluate(_recipe, _world).IsComplete);
            foreach (var condition in _recipe.expectedEndState) Assert.IsTrue(condition.Evaluate(_world), condition.ToString());
        }
    }
}
