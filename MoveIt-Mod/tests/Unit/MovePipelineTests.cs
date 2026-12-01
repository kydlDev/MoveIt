using KydlCore.Core;
using MoveIt.Features.Moves.Application;
using MoveIt.Features.Moves.Domain;

namespace MoveIt.Tests.Unit
{
    /// MovePipeline (Architecture.md step 3): the checks in priority order, then the history decides (D-024 / D-028).
    public class MovePipelineTests
    {
        static readonly Pose Here = Pose.At(0f, 30f, 0f), There = Pose.At(4f, 30f, 2f);

        static MoveFacts Facts(MoveOp op = MoveOp.Move, MoveKind kind = MoveKind.Piece, int level = 1, bool hosts = true, bool admin = false,
            bool entrance = false, bool interior = false, Pose? current = null, Pose? requested = null) =>
            new MoveFacts(op, kind, LocationTier.Other, level, hosts, admin, entrance, interior, current ?? Here, requested ?? There);

        [Test]
        public void ChecksRunInPriorityOrder_PermissionFirst_ThenDungeon_ThenLevel()
        {
            var h = HistoryRules.Start(1, Here);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(MovePipeline.Decide(Facts(hosts: false, entrance: true, level: 0), h).Reason, Is.EqualTo(PermissionRules.NotAdmin));
                Assert.That(MovePipeline.Decide(Facts(entrance: true, level: 0), h).Reason, Is.EqualTo(ExclusionRules.DungeonPart));
                Assert.That(MovePipeline.Decide(Facts(kind: MoveKind.Ship, level: 1), h).Reason, Is.EqualTo("the Move Tool needs level 3 for this"));
                Assert.That(MovePipeline.Decide(Facts(requested: Pose.At(float.NaN, 0f, 0f)), h).Reason, Is.EqualTo(HistoryRules.BadPose));
                Assert.That(h.Steps, Is.Empty, "a refused request changes no history");
            }
        }

        [Test]
        public void Move_ThenUndo_ThenReset_OnOneObject()
        {
            var h = HistoryRules.Start(7, Here);
            var moved = MovePipeline.Decide(Facts(), h);
            var undone = MovePipeline.Decide(Facts(op: MoveOp.Undo, current: There), h);
            MovePipeline.Decide(Facts(current: Here, requested: There), h);
            MovePipeline.Decide(Facts(current: There, requested: Pose.At(9f, 30f, 9f)), h);
            var reset = MovePipeline.Decide(Facts(op: MoveOp.Reset, current: Pose.At(9f, 30f, 9f)), h);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(moved.IsSuccess && moved.Value.To.Equals(There) && moved.Value.StepsLeft == 1, Is.True, moved.ToString());
                Assert.That(undone.IsSuccess && undone.Value.To.Equals(Here) && undone.Value.StepsLeft == 0, Is.True, undone.ToString());
                Assert.That(reset.IsSuccess && reset.Value.To.Equals(Here) && reset.Value.StepsLeft == 0, Is.True, reset.ToString());
                Assert.That(h.Steps, Is.Empty, "D-028: reset clears the undo steps");
            }
        }

        [Test]
        public void AdminOnServer_MayMove_NonHostNonAdmin_MayNot()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(MovePipeline.Decide(Facts(hosts: false, admin: true), HistoryRules.Start(2, Here)).IsSuccess, Is.True);
                Assert.That(MovePipeline.Decide(Facts(hosts: false, admin: false), HistoryRules.Start(3, Here)).Status, Is.EqualTo(ResponseStatus.Rejected));
            }
        }

        [Test]
        public void NoHistory_FailsInsteadOfThrowing_SamePose_IsIgnored()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(MovePipeline.Decide(Facts(), null).Status, Is.EqualTo(ResponseStatus.Failed));
                Assert.That(MovePipeline.Decide(Facts(requested: Here), HistoryRules.Start(4, Here)).Status, Is.EqualTo(ResponseStatus.Ignored));
                Assert.That(MovePipeline.Decide(Facts(op: MoveOp.Undo), HistoryRules.Start(5, Here)).Reason, Is.EqualTo(HistoryRules.NothingToUndo));
            }
        }
    }
}
