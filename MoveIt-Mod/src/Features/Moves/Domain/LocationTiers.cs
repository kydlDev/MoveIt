using System;
using MoveIt.Core;

namespace MoveIt.Features.Moves.Domain
{
    /// <summary>
    /// D-014 / D-025: which world location is which tier (= which Move Tool level may move it). Small buildings of the Meadows / Black Forest: level 1; traders and
    /// the Plains villages: level 2; every other location: level 3. A list of prefab names, kept here (pure) so a unit test can check it; the game adapter asks it
    /// with the location's prefab name.
    /// </summary>
    internal static class LocationTiers
    {
        static readonly string[] TraderOrVillageNames = { "Vendor_BlackForest", "Hildir_camp", "BogWitch_Camp", "GoblinCamp1", "GoblinCamp2" };
        static readonly string[] SmallPrefixes =
        {
            "StoneTowerRuins", "Ruin", "StoneHouse", "WoodHouse", "WoodFarm", "WoodVillage", "Runestone", "InfestedTree", "FireHole", "Waymarker", "DrakeNest"
        };

        /// <summary>The tier of the location with this prefab name. Unknown names are tier "Other" (level 3), the safe side.</summary>
        internal static LocationTier Of(string prefabName)
        {
            LocationTier tier = LocationTier.Other;
            string name = prefabName ?? "";
            foreach (string t in TraderOrVillageNames)
                if (string.Equals(name, t, StringComparison.OrdinalIgnoreCase)) tier = LocationTier.TraderOrVillage;
            if (tier == LocationTier.Other)
                foreach (string p in SmallPrefixes)
                    if (name.StartsWith(p, StringComparison.OrdinalIgnoreCase)) { tier = LocationTier.Small; break; }
            if (RuleLog.IsOn()) RuleLog.Verbose($"LocationTiers.Of(prefabName={name}): returns {tier}");
            return tier;
        }
    }
}
