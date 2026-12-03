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
        public void A_shape_inside_the_game_limit_fits_and_keeps_the_wanted_height_when_it_can()
        {
            // old ground 3 m below .. 2 m above the new natural ground: any height from -4.9 to 5.9 m of shift works
            bool fits = GroundShapeRules.TryFit(-3f, 2f, 1f, out float y);
            Assert.That(fits, Is.True);
            Assert.That(y, Is.EqualTo(1f));
        }

        [Test]
        public void The_height_is_pulled_into_the_range_that_fits()
        {
            bool fits = GroundShapeRules.TryFit(-3f, 2f, 40f, out float y);
            Assert.That(fits, Is.True);
            Assert.That(y, Is.EqualTo(GroundShapeRules.MaxEdit - 2f).Within(0.001f));
        }

        [Test]
        public void A_shape_wider_than_the_game_limit_does_not_fit() => Assert.That(GroundShapeRules.TryFit(-9f, 9f, 0f, out _), Is.False);

        [Test]
        public void An_edit_is_weighted_and_kept_inside_the_game_limit()
        {
            Assert.That(GroundShapeRules.Edit(2f, 1f, 1f), Is.EqualTo(3f));
            Assert.That(GroundShapeRules.Edit(2f, 1f, 0.5f), Is.EqualTo(1.5f));
            Assert.That(GroundShapeRules.Edit(20f, 0f, 1f), Is.EqualTo(GroundShapeRules.MaxEdit));
            Assert.That(GroundShapeRules.Edit(-20f, 0f, 1f), Is.EqualTo(-GroundShapeRules.MaxEdit));
        }
    }
}
