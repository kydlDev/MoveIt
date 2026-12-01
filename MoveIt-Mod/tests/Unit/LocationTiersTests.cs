using MoveIt.Features.Moves.Domain;
using NUnit.Framework;

namespace MoveIt.Tests.Unit
{
    [TestFixture]
    public sealed class LocationTiersTests
    {
        [TestCase("WoodHouse3", LocationTier.Small)]
        [TestCase("StoneTowerRuins04", LocationTier.Small)]
        [TestCase("Runestone_Meadows", LocationTier.Small)]
        [TestCase("Vendor_BlackForest", LocationTier.TraderOrVillage)]
        [TestCase("Hildir_camp", LocationTier.TraderOrVillage)]
        [TestCase("BogWitch_Camp", LocationTier.TraderOrVillage)]
        [TestCase("GoblinCamp2", LocationTier.TraderOrVillage)]
        [TestCase("Eikthyrnaltar", LocationTier.Other)]
        [TestCase("SomethingNew", LocationTier.Other)]
        [TestCase(null, LocationTier.Other)]
        public void Names_map_to_tiers(string name, LocationTier expected) => Assert.That(LocationTiers.Of(name), Is.EqualTo(expected));

        [Test]
        public void Tiers_need_the_matching_tool_level()
        {
            Assert.That(ToolLevelRules.RequiredLevel(MoveKind.Location, LocationTiers.Of("WoodHouse1")), Is.EqualTo(1));
            Assert.That(ToolLevelRules.RequiredLevel(MoveKind.Location, LocationTiers.Of("Vendor_BlackForest")), Is.EqualTo(2));
            Assert.That(ToolLevelRules.RequiredLevel(MoveKind.Location, LocationTiers.Of("Eikthyrnaltar")), Is.EqualTo(3));
        }
    }
}
