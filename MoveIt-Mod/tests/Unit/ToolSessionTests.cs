using MoveIt.Features.Moves.Domain;
using NUnit.Framework;

namespace MoveIt.Tests.Unit
{
    [TestFixture]
    public sealed class ToolSessionTests
    {
        [Test]
        public void Pick_StartsFollowing_AndResetsLevelToDefault()
        {
            ToolSession s = new ToolSession(true);
            Assert.That(s.Apply(ToolAction.Pick), Is.EqualTo(ToolEffect.Selected));
            using (Assert.EnterMultipleScope())
            {
                Assert.That(s.Phase, Is.EqualTo(ToolPhase.Following));
                Assert.That(s.LevelGround, Is.True);
            }
        }

        [Test]
        public void Nudge_FreezesGhost_AndRightClickReturnsToAim()
        {
            ToolSession s = new ToolSession(false);
            s.Apply(ToolAction.Pick);
            Assert.That(s.Apply(ToolAction.Nudge), Is.EqualTo(ToolEffect.PoseChanged));
            Assert.That(s.Phase, Is.EqualTo(ToolPhase.Frozen));
            Assert.That(s.Apply(ToolAction.Cancel), Is.EqualTo(ToolEffect.BackToAim));
            Assert.That(s.Phase, Is.EqualTo(ToolPhase.Following));
        }

        [Test]
        public void Cancel_WhileFollowing_Deselects()
        {
            ToolSession s = new ToolSession(false);
            s.Apply(ToolAction.Pick);
            Assert.That(s.Apply(ToolAction.Cancel), Is.EqualTo(ToolEffect.Deselected));
            Assert.That(s.Phase, Is.EqualTo(ToolPhase.Idle));
        }

        [Test]
        public void Place_SendsMove_AndKeepsSelectionForUndoReset()
        {
            ToolSession s = new ToolSession(false);
            s.Apply(ToolAction.Pick);
            Assert.That(s.Apply(ToolAction.Place), Is.EqualTo(ToolEffect.SendMove));
            Assert.That(s.Apply(ToolAction.Undo), Is.EqualTo(ToolEffect.SendUndo));
            Assert.That(s.Apply(ToolAction.Reset), Is.EqualTo(ToolEffect.SendReset));
        }

        [Test]
        public void UndoResetPlaceRotateNudge_DoNothing_WhenNothingSelected()
        {
            ToolSession s = new ToolSession(false);
            using (Assert.EnterMultipleScope())
            {
                Assert.That(s.Apply(ToolAction.Undo), Is.EqualTo(ToolEffect.None));
                Assert.That(s.Apply(ToolAction.Reset), Is.EqualTo(ToolEffect.None));
                Assert.That(s.Apply(ToolAction.Place), Is.EqualTo(ToolEffect.None));
                Assert.That(s.Apply(ToolAction.Rotate), Is.EqualTo(ToolEffect.None));
                Assert.That(s.Apply(ToolAction.Nudge), Is.EqualTo(ToolEffect.None));
                Assert.That(s.Apply(ToolAction.ToggleLevel), Is.EqualTo(ToolEffect.None));
            }
        }

        [Test]
        public void UndoReset_DoNothing_WhileGhostIsShown()
        {
            ToolSession s = new ToolSession(false);
            s.Apply(ToolAction.Pick);
            Assert.That(s.Apply(ToolAction.Undo), Is.EqualTo(ToolEffect.None));
            Assert.That(s.Apply(ToolAction.Reset), Is.EqualTo(ToolEffect.None));
        }

        [Test]
        public void Pick_WhileGhostShown_IsIgnored()
        {
            ToolSession s = new ToolSession(false);
            s.Apply(ToolAction.Pick);
            Assert.That(s.Apply(ToolAction.Pick), Is.EqualTo(ToolEffect.None));
        }

        [Test]
        public void ToggleLevel_FlipsPerMove_AndNextPickStartsAtDefault()
        {
            ToolSession s = new ToolSession(true);
            s.Apply(ToolAction.Pick);
            Assert.That(s.Apply(ToolAction.ToggleLevel), Is.EqualTo(ToolEffect.LevelToggled));
            Assert.That(s.LevelGround, Is.False);
            s.Apply(ToolAction.Place);
            s.Apply(ToolAction.Pick);
            Assert.That(s.LevelGround, Is.True);
        }

        [Test]
        public void Rotate_KeepsFollowing()
        {
            ToolSession s = new ToolSession(false);
            s.Apply(ToolAction.Pick);
            Assert.That(s.Apply(ToolAction.Rotate), Is.EqualTo(ToolEffect.PoseChanged));
            Assert.That(s.Phase, Is.EqualTo(ToolPhase.Following));
        }
    }
}
