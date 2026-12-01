using MoveIt.Features.Moves.Domain;
using NUnit.Framework;

namespace MoveIt.Tests.Unit
{
    [TestFixture]
    public sealed class PlacementRulesTests
    {
        private static readonly Pose Spot = Pose.At(1f, 2f, 3f);

        private static PlacementVerdict Check(bool allowed = true, bool target = true, float dist = 5f, bool blocked = false, float reach = 20f)
            => PlacementRules.Check(new PlacementFacts(allowed, target, Spot, dist, blocked), reach);

        [Test]
        public void AllGood_IsOk() => Assert.That(Check(), Is.EqualTo(PlacementVerdict.Ok));

        [Test]
        public void NotAllowed_WinsOverEverything() => Assert.That(Check(allowed: false, target: false, blocked: true), Is.EqualTo(PlacementVerdict.NotAllowed));

        [Test]
        public void NoTarget_IsReported() => Assert.That(Check(target: false), Is.EqualTo(PlacementVerdict.NoTarget));

        [Test]
        public void TooFar_IsReported_AndBoundaryIsOk()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(Check(dist: 20.01f), Is.EqualTo(PlacementVerdict.TooFar));
                Assert.That(Check(dist: 20f), Is.EqualTo(PlacementVerdict.Ok));
                Assert.That(Check(dist: float.NaN), Is.EqualTo(PlacementVerdict.TooFar));
            }
        }

        [Test]
        public void Blocked_IsReported() => Assert.That(Check(blocked: true), Is.EqualTo(PlacementVerdict.Blocked));

        [Test]
        public void NonFinitePose_IsInvalid()
        {
            PlacementFacts f = new PlacementFacts(true, true, Pose.At(float.NaN, 0f, 0f), 1f, false);
            Assert.That(PlacementRules.Check(f, 20f), Is.EqualTo(PlacementVerdict.InvalidPose));
        }
    }
}
