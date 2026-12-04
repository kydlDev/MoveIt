using MoveIt.Features.Moves.Domain;
using NUnit.Framework;

namespace MoveIt.Tests.Unit
{
    [TestFixture]
    public sealed class GroundShapeRulesTests
    {
        [Test]
        public void Source_offset_without_a_turn_is_the_same_offset()
        {
            GroundShapeRules.SourceOffset(3f, -2f, 0f, out float sx, out float sz);
            Assert.That(sx, Is.EqualTo(3f).Within(0.001f));
            Assert.That(sz, Is.EqualTo(-2f).Within(0.001f));
        }

        [Test]
        public void Source_offset_undoes_the_turn_of_the_move()
        {
            // an object turned 90 degrees (Unity Y rotation): a point that was at +z (north) is now at +x (east), so east of the new centre takes its ground from north of the old one
            GroundShapeRules.SourceOffset(5f, 0f, 90f, out float sx, out float sz);
            Assert.That(sx, Is.EqualTo(0f).Within(0.001f));
            Assert.That(sz, Is.EqualTo(5f).Within(0.001f));
        }

        [Test]
        public void Weight_is_one_inside_and_zero_at_the_edge_of_the_square()
        {
            Assert.That(GroundShapeRules.Weight(0f, 0f, 20f, 4f), Is.EqualTo(1f));
            Assert.That(GroundShapeRules.Weight(16f, 3f, 20f, 4f), Is.EqualTo(1f));
            Assert.That(GroundShapeRules.Weight(20f, 0f, 20f, 4f), Is.EqualTo(0f));
            Assert.That(GroundShapeRules.Weight(18f, 18f, 20f, 4f), Is.EqualTo(0.5f).Within(0.001f));
        }

        [Test]
        public void Weight_outside_the_square_is_zero() => Assert.That(GroundShapeRules.Weight(25f, 0f, 20f, 4f), Is.EqualTo(0f));

        [Test]
        public void An_edit_is_the_weighted_height_difference_and_is_not_limited_to_eight_metres()
        {
            Assert.That(GroundShapeRules.Edit(2f, 1f, 1f), Is.EqualTo(3f));
            Assert.That(GroundShapeRules.Edit(2f, 1f, 0.5f), Is.EqualTo(1.5f));
            Assert.That(GroundShapeRules.Edit(-211f, 190f, 1f), Is.EqualTo(-21f), "a 21 m deep edit (StoneTowerRuins05 on a flat spot) must stay 21 m");
        }

        [Test]
        public void The_ground_keeps_its_height_relative_to_the_object_at_the_new_ground_level()
        {
            // old ground 5 m below the old object (y 100); new natural ground 40, object dropped at y 40: the new ground must be at 35 = 5 m below the object, so the edit is -5
            float a = (95f - 100f) - 40f;
            Assert.That(GroundShapeRules.Edit(a, 40f, 1f), Is.EqualTo(-5f).Within(0.001f));
        }

        [Test]
        public void Only_edits_beyond_the_game_limit_are_wide()
        {
            Assert.That(GroundShapeRules.IsWideEdit(8f), Is.False);
            Assert.That(GroundShapeRules.IsWideEdit(-8f), Is.False);
            Assert.That(GroundShapeRules.IsWideEdit(8.01f), Is.True);
            Assert.That(GroundShapeRules.IsWideEdit(-21f), Is.True);
        }

        [Test]
        public void A_location_away_from_its_original_spot_has_its_own_terrain_modifiers_off()
        {
            Assert.That(GroundShapeRules.OwnModifiersOff(1), Is.True);
            Assert.That(GroundShapeRules.OwnModifiersOff(5), Is.True);
        }

        [Test]
        public void A_location_back_at_its_original_spot_has_its_own_terrain_modifiers_on_again()
        {
            Assert.That(GroundShapeRules.OwnModifiersOff(0), Is.False);
        }
    }
}
