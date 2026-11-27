using HorizonVR.Actions;
using HorizonVR.Core;
using HorizonVR.Scenarios.Cooking;
using NUnit.Framework;
using static HorizonVR.Scenarios.Cooking.CookingIds;

namespace HorizonVR.Tests.EditMode
{
    /// <summary>Generic validation pipeline without scenario rules: each reason code has one test.</summary>
    public class ActionValidatorTests
    {
        WorldModel _world;
        ActionValidator _validator;
        ActionExecutor _executor;

        [SetUp]
        public void SetUp()
        {
            _world = VegetableBowlRecipe.BuildStartWorld();
            var catalog = ActionCatalog.CreateDefault();
            _validator = new ActionValidator(catalog, CommandSet.CreateDefault());
            _executor = new ActionExecutor(catalog, CommandSet.CreateDefault());
        }

        ValidationReason Reason(ActionRequest request) => _validator.Validate(request, _world).Reason;

        [Test]
        public void ValidMoveIsAccepted() =>
            Assert.AreEqual(ValidationReason.None, Reason(new ActionRequest(ActionVerb.Move, Bowl, PreparationArea)));

        [Test]
        public void UnknownTargetIsRejected() =>
            Assert.AreEqual(ValidationReason.UnknownTarget,
                Reason(new ActionRequest(ActionVerb.Move, "XX99_Ghost", PreparationArea)));

        [Test]
        public void DisabledVerbIsUnknownAction()
        {
            var catalog = ActionCatalog.CreateDefault();
            catalog.Find(ActionVerb.Rotate).enabled = false;
            var validator = new ActionValidator(catalog, CommandSet.CreateDefault());
            Assert.AreEqual(ValidationReason.UnknownAction,
                validator.Validate(new ActionRequest(ActionVerb.Rotate, Bowl), _world).Reason);
        }

        [Test]
        public void UseOnlyAllowedForTools() =>
            Assert.AreEqual(ValidationReason.NotAllowedForTarget,
                Reason(new ActionRequest(ActionVerb.Use, Tomato, Bowl)));

        [Test]
        public void MoveWithoutDestinationIsRejected() =>
            Assert.AreEqual(ValidationReason.MissingDestination, Reason(new ActionRequest(ActionVerb.Move, Bowl)));

        [Test]
        public void MoveToUnknownZoneIsRejected() =>
            Assert.AreEqual(ValidationReason.UnknownDestination,
                Reason(new ActionRequest(ActionVerb.Move, Bowl, "KZ99_Nowhere")));

        [Test]
        public void MoveIntoItselfIsRejected() =>
            Assert.AreEqual(ValidationReason.DestinationUnavailable, Reason(new ActionRequest(ActionVerb.Move, Bowl, Bowl)));

        [Test]
        public void FullOrDisabledZoneIsUnavailable()
        {
            _world.AddZone("KZ02_Small", capacity: 1);
            _world.Move(Cheese, "KZ02_Small");
            Assert.AreEqual(ValidationReason.DestinationUnavailable,
                Reason(new ActionRequest(ActionVerb.Move, Eggs, "KZ02_Small")));
            _world.SetZoneEnabled(PreparationArea, false);
            Assert.AreEqual(ValidationReason.DestinationUnavailable,
                Reason(new ActionRequest(ActionVerb.Move, Bowl, PreparationArea)));
        }

        [Test]
        public void StaleSceneVersionIsRejected()
        {
            var request = new ActionRequest(ActionVerb.Highlight, Tomato) { ExpectedSceneVersion = _world.Version + 1 };
            Assert.AreEqual(ValidationReason.StaleSceneVersion, Reason(request));
        }

        [Test]
        public void ExecutorAppliesOnlyValidActionsAndBumpsVersion()
        {
            var ok = _executor.Execute(new ActionRequest(ActionVerb.Move, Bowl, PreparationArea), _world);
            var bad = _executor.Execute(new ActionRequest(ActionVerb.Move, "XX99_Ghost", PreparationArea), _world);
            Assert.IsTrue(ok.Accepted);
            Assert.IsFalse(bad.Accepted);
            Assert.AreEqual(PreparationArea, _world.LocationOf(Bowl));
            Assert.AreEqual(1, _world.Version);
        }

        [Test]
        public void ReplyStaleCheckHappensOncePerReply()
        {
            var reply = new[]
            {
                new ActionRequest(ActionVerb.Highlight, Tomato),
                new ActionRequest(ActionVerb.Move, Bowl, PreparationArea),
            };
            var outcomes = _executor.ExecuteReply(reply, _world.Version, _world);
            Assert.IsTrue(outcomes.TrueForAll(o => o.Accepted), string.Join("; ", outcomes));

            var stale = _executor.ExecuteReply(new[] { new ActionRequest(ActionVerb.Highlight, Lettuce) }, 0, _world);
            Assert.AreEqual(ValidationReason.StaleSceneVersion, stale[0].Result.Reason);
            Assert.IsFalse(_world.HasFlag(Lettuce, ObjectFlags.Highlighted));
        }

        [Test]
        public void HoldAndSelectAreExclusive()
        {
            _executor.Execute(new ActionRequest(ActionVerb.Hold, Spoon1), _world);
            _executor.Execute(new ActionRequest(ActionVerb.Hold, Spoon2), _world);
            Assert.IsFalse(_world.HasFlag(Spoon1, ObjectFlags.Held));
            Assert.IsTrue(_world.HasFlag(Spoon2, ObjectFlags.Held));
        }

        [Test]
        public void RotateRejectsNonNumericAngle()
        {
            var request = new ActionRequest(ActionVerb.Rotate, Bowl);
            request.Parameters[RotateCommand.DegreesKey] = "lots";
            Assert.AreEqual(ValidationReason.NotAllowedForTarget, Reason(request));
        }

        [Test]
        public void WireNamesMatchContract()
        {
            Assert.AreEqual("use", ActionVerb.Use.ToWire());
            Assert.IsTrue(ActionVerbs.TryParse("Demonstrate", out var verb) && verb == ActionVerb.Demonstrate);
            Assert.IsFalse(ActionVerbs.TryParse("explode", out _));
            Assert.AreEqual("stale_scene_version", ValidationReason.StaleSceneVersion.ToWire());
        }
    }
}
