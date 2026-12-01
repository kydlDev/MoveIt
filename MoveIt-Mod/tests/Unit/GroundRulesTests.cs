using MoveIt.Features.Moves.Domain;
using NUnit.Framework;

namespace MoveIt.Tests.Unit
{
    [TestFixture]
    public sealed class GroundRulesTests
    {
        [Test]
        public void Square_is_at_least_four_metres_bigger_than_the_object_on_every_side()
        {
            // a 6 x 6 m object (half 3 x 3) turned 45 degrees reaches 4.24 m from its centre; plus the 4 m margin
            int half = GroundRules.HalfSide(3f, 3f);
            Assert.That(half, Is.GreaterThanOrEqualTo(3f + 4f));
            Assert.That(half, Is.GreaterThanOrEqualTo(4.24f + 4f));
        }

        [Test]
        public void Tiny_objects_still_get_the_smallest_op() => Assert.That(GroundRules.HalfSide(0.1f, 0.1f), Is.EqualTo(GroundRules.MinHalfSide));

        [Test]
        public void Huge_objects_are_kept_inside_the_op_range() => Assert.That(GroundRules.HalfSide(200f, 200f), Is.EqualTo(GroundRules.MaxHalfSide));

        [Test]
        public void Op_name_carries_kind_and_size() => Assert.That(GroundRules.OpName("Level", 9), Is.EqualTo("MoveIt_Level_9"));
    }
}
