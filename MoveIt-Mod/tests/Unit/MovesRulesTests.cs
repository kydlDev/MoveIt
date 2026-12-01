using KydlCore.Core;
using MoveIt.Features.Moves.Domain;

namespace MoveIt.Tests.Unit
{
    /// The pure rules of the Moves feature (D-004, D-009, D-014, D-020..D-026): every branch, in priority order.
    public class MovesRulesTests
    {
        // ---- PermissionRules (D-004) ----
        [TestCase(true, false, PermissionRules.Solo)]
        [TestCase(true, true, PermissionRules.Solo)]
        [TestCase(false, true, PermissionRules.Admin)]
        public void Permission_HostOrAdmin_MayMove(bool hosts, bool admin, string reason)
        {
            var r = PermissionRules.Decide(hosts, admin);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(r.Status, Is.EqualTo(ResponseStatus.Success));
                Assert.That(r.Reason, Is.EqualTo(reason));
            }
        }

        [Test]
        public void Permission_NonAdminOnServer_IsRejected()
        {
            var r = PermissionRules.Decide(false, false);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(r.Status, Is.EqualTo(ResponseStatus.Rejected));
                Assert.That(r.Reason, Is.EqualTo(PermissionRules.NotAdmin));
            }
        }

        // ---- ToolLevelRules (D-014, D-025) ----
        [TestCase(MoveKind.Piece, LocationTier.Other, 1)]
        [TestCase(MoveKind.NetVegetation, LocationTier.Other, 1)]
        [TestCase(MoveKind.StaticVegetation, LocationTier.Other, 1)]
        [TestCase(MoveKind.Location, LocationTier.Small, 1)]
        [TestCase(MoveKind.Location, LocationTier.TraderOrVillage, 2)]
        [TestCase(MoveKind.Location, LocationTier.Other, 3)]
        [TestCase(MoveKind.Creature, LocationTier.Small, 3)]
        [TestCase(MoveKind.Item, LocationTier.Small, 3)]
        [TestCase(MoveKind.Cart, LocationTier.Small, 3)]
        [TestCase(MoveKind.Ship, LocationTier.Small, 3)]
        [TestCase(MoveKind.DungeonEntrance, LocationTier.Small, 0)]
        public void ToolLevel_RequiredLevelPerKind(MoveKind kind, LocationTier tier, int expected)
        {
            Assert.That(ToolLevelRules.RequiredLevel(kind, tier), Is.EqualTo(expected));
        }

        [TestCase(1, MoveKind.Location, LocationTier.TraderOrVillage, "the Move Tool needs level 2 for this")]
        [TestCase(2, MoveKind.Ship, LocationTier.Other, "the Move Tool needs level 3 for this")]
        [TestCase(3, MoveKind.DungeonEntrance, LocationTier.Other, ToolLevelRules.NeverMovable)]
        public void ToolLevel_TooLowOrNever_IsRejectedWithTheReason(int level, MoveKind kind, LocationTier tier, string reason)
        {
            var r = ToolLevelRules.Decide(level, kind, tier);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(r.Status, Is.EqualTo(ResponseStatus.Rejected));
                Assert.That(r.Reason, Is.EqualTo(reason));
            }
        }

        [TestCase(1, MoveKind.Piece, LocationTier.Other, 1)]
        [TestCase(2, MoveKind.Location, LocationTier.TraderOrVillage, 2)]
        [TestCase(3, MoveKind.Location, LocationTier.TraderOrVillage, 2)]
        [TestCase(3, MoveKind.Creature, LocationTier.Other, 3)]
        public void ToolLevel_HighEnough_SucceedsWithTheRequiredLevel(int level, MoveKind kind, LocationTier tier, int required)
        {
            var r = ToolLevelRules.Decide(level, kind, tier);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(r.Status, Is.EqualTo(ResponseStatus.Success));
                Assert.That(r.Value, Is.EqualTo(required));
            }
        }

        // ---- ExclusionRules (D-020..D-022) ----
        [TestCase(MoveKind.DungeonEntrance, false, false, ExclusionRules.DungeonPart)]
        [TestCase(MoveKind.Location, true, false, ExclusionRules.DungeonPart)]
        [TestCase(MoveKind.Piece, false, true, ExclusionRules.InInterior)]
        [TestCase(MoveKind.Location, true, true, ExclusionRules.DungeonPart)]   // the entrance reason wins
        public void Exclusion_DungeonParts_AreRejected(MoveKind kind, bool entrance, bool interior, string reason)
        {
            var r = ExclusionRules.Decide(kind, entrance, interior);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(r.Status, Is.EqualTo(ResponseStatus.Rejected));
                Assert.That(r.Reason, Is.EqualTo(reason));
            }
        }

        [Test]
        public void Exclusion_BuildingAroundAnEntrance_IsMovable_EntranceStays()
        {
            // D-021 / D-022 (Winding Tunnels thehole01): the location moves, its entrance part does not
            using (Assert.EnterMultipleScope())
            {
                Assert.That(ExclusionRules.Decide(MoveKind.Location, false, false).IsSuccess, Is.True);
                Assert.That(ExclusionRules.PartMovesWithLocation(false), Is.True);
                Assert.That(ExclusionRules.PartMovesWithLocation(true), Is.False);
            }
        }

        // ---- NudgeRules (D-006, D-026) ----
        [TestCase(0f, NudgeDirection.Forward, 0f, 0f, 0.5f)]
        [TestCase(0f, NudgeDirection.Right, 0.5f, 0f, 0f)]
        [TestCase(0f, NudgeDirection.Left, -0.5f, 0f, 0f)]
        [TestCase(0f, NudgeDirection.Back, 0f, 0f, -0.5f)]
        [TestCase(90f, NudgeDirection.Forward, 0.5f, 0f, 0f)]       // camera looks along +X: forward = +X
        [TestCase(90f, NudgeDirection.Right, 0f, 0f, -0.5f)]
        [TestCase(0f, NudgeDirection.Up, 0f, 0.5f, 0f)]
        [TestCase(45f, NudgeDirection.Down, 0f, -0.5f, 0f)]
        public void Nudge_FollowsTheCameraHeading(float yaw, NudgeDirection dir, float dx, float dy, float dz)
        {
            var from = Pose.At(10f, 20f, 30f);
            var to = NudgeRules.Nudge(from, dir, 0.5f, yaw);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(to.X, Is.EqualTo(10f + dx).Within(1e-4f));
                Assert.That(to.Y, Is.EqualTo(20f + dy).Within(1e-4f));
                Assert.That(to.Z, Is.EqualTo(30f + dz).Within(1e-4f));
                Assert.That(to.Qw, Is.EqualTo(1f), "a nudge keeps the rotation");
            }
        }

        [TestCase(0f, NudgeRules.MinStep)]
        [TestCase(99f, NudgeRules.MaxStep)]
        [TestCase(float.NaN, NudgeRules.MinStep)]
        public void Nudge_StepIsClampedIntoRange(float step, float used)
        {
            var to = NudgeRules.Nudge(Pose.At(0f, 0f, 0f), NudgeDirection.Up, step, 0f);
            Assert.That(to.Y, Is.EqualTo(used).Within(1e-5f));
        }

        [Test]
        public void RotateYaw_90Degrees_TurnsForwardToRight_FourTimesIsFullCircle()
        {
            var p = Pose.At(1f, 2f, 3f);
            var turned = NudgeRules.RotateYaw(p, 90f);
            // quaternion of a 90 degree yaw: (0, sin 45, 0, cos 45)
            using (Assert.EnterMultipleScope())
            {
                Assert.That(turned.Qy, Is.EqualTo(0.70711f).Within(1e-4f));
                Assert.That(turned.Qw, Is.EqualTo(0.70711f).Within(1e-4f));
                Assert.That(turned.X, Is.EqualTo(1f), "rotation keeps the position");
            }
            var full = NudgeRules.RotateYaw(NudgeRules.RotateYaw(turned, 90f), 180f);
            Assert.That(full.Equals(p) || full.Equals(new Pose(1f, 2f, 3f, 0f, 0f, 0f, -1f)), Is.True, "q and -q are the same rotation: " + full);
        }

        // ---- HistoryRules (D-009, D-024) ----
        static readonly Pose A = Pose.At(0f, 0f, 0f), B = Pose.At(5f, 0f, 0f), C = Pose.At(5f, 0f, 7f);

        [Test]
        public void History_UndoStepsBackOneMoveAtATime_ThenNothingLeft()
        {
            var h = HistoryRules.Start(42, A);
            HistoryRules.Record(h, A, B);
            HistoryRules.Record(h, B, C);
            var u1 = HistoryRules.Undo(h);
            var u2 = HistoryRules.Undo(h);
            var u3 = HistoryRules.Undo(h);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(u1.Value, Is.EqualTo(B));
                Assert.That(u2.Value, Is.EqualTo(A));
                Assert.That(u3.Status, Is.EqualTo(ResponseStatus.Rejected));
                Assert.That(u3.Reason, Is.EqualTo(HistoryRules.NothingToUndo));
                Assert.That(h.Original, Is.EqualTo(A), "the original never changes");
            }
        }

        [Test]
        public void History_ResetReturnsToTheOriginal_EvenAfterManyMoves()
        {
            var h = HistoryRules.Start(7, A);
            HistoryRules.Record(h, A, B);
            HistoryRules.Record(h, B, C);
            var r = HistoryRules.Reset(h, C);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(r.Status, Is.EqualTo(ResponseStatus.Success));
                Assert.That(r.Value, Is.EqualTo(A));
                Assert.That(h.Steps, Is.Empty);
                Assert.That(HistoryRules.Reset(h, A).Reason, Is.EqualTo(HistoryRules.AlreadyOriginal));
            }
        }

        [Test]
        public void History_NeverMovedObject_HasNoUndoAndNoReset()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(HistoryRules.Undo(null).Reason, Is.EqualTo(HistoryRules.NotMoved));
                Assert.That(HistoryRules.Reset(null, A).Reason, Is.EqualTo(HistoryRules.NotMoved));
            }
        }

        [Test]
        public void History_SamePoseOrBadPose_IsNotRecorded()
        {
            var h = HistoryRules.Start(1, A);
            var same = HistoryRules.Record(h, A, Pose.At(0.0004f, 0f, 0f));
            var bad = HistoryRules.Record(h, A, Pose.At(float.NaN, 0f, 0f));
            using (Assert.EnterMultipleScope())
            {
                Assert.That(same.Status, Is.EqualTo(ResponseStatus.Ignored));
                Assert.That(bad.Status, Is.EqualTo(ResponseStatus.Rejected));
                Assert.That(h.Steps, Is.Empty);
            }
        }

        [Test]
        public void History_KeepsAtMostMaxSteps_DroppingTheOldest_OriginalStays()
        {
            var h = HistoryRules.Start(9, A);
            for (int i = 0; i < HistoryRules.MaxSteps + 5; i++) HistoryRules.Record(h, Pose.At(i, 0f, 0f), Pose.At(i + 1, 0f, 0f));
            using (Assert.EnterMultipleScope())
            {
                Assert.That(h.Steps, Has.Count.EqualTo(HistoryRules.MaxSteps));
                Assert.That(h.Steps[0].X, Is.EqualTo(5f), "the 5 oldest steps were dropped");
                Assert.That(h.Original, Is.EqualTo(A));
            }
        }

        // ---- Pose ----
        [Test]
        public void Pose_EqualityToleratesFloatNoise_DistanceIsEuclidean()
        {
            using (Assert.EnterMultipleScope())
            {
                Assert.That(Pose.At(1f, 1f, 1f).Equals(Pose.At(1.0005f, 1f, 1f)), Is.True);
                Assert.That(Pose.At(1f, 1f, 1f).Equals(Pose.At(1.01f, 1f, 1f)), Is.False);
                Assert.That(Pose.At(0f, 0f, 0f).DistanceTo(Pose.At(3f, 4f, 0f)), Is.EqualTo(5f).Within(1e-5f));
                Assert.That(Pose.At(float.PositiveInfinity, 0f, 0f).IsFinite, Is.False);
            }
        }

        // ---- SupportRules (building support after a move) ----
        [Test]
        public void Support_PieceThatMoved_NeedsRefresh()
        {
            Assert.That(SupportRules.NeedsRefresh(Pose.At(0f, 0f, 0f), Pose.At(0f, 1f, 0f)), Is.True);
        }

        [Test]
        public void Support_PieceThatStayed_NeedsNoRefresh()
        {
            Assert.That(SupportRules.NeedsRefresh(Pose.At(5f, 2f, 1f), Pose.At(5f, 2f, 1f)), Is.False);
        }

        [TestCase(0.5f, SupportRules.MinRadius)]
        [TestCase(4f, 5f)]
        [TestCase(100f, SupportRules.MaxRadius)]
        [TestCase(-3f, SupportRules.MinRadius)]
        [TestCase(float.NaN, SupportRules.MinRadius)]
        public void Support_ScanRadius_IsExtentPlusMarginClamped(float extent, float expected)
        {
            Assert.That(SupportRules.ScanRadius(extent), Is.EqualTo(expected).Within(1e-4f));
        }
    }
}
