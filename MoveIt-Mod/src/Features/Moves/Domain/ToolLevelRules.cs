using KydlCore.Core;
using MoveIt.Core;

namespace MoveIt.Features.Moves.Domain
{
    /// <summary>
    /// D-014 / D-025: the Move Tool's quality level decides what it may move. Level 1: trees, rocks, ores (also without a network object), small world
    /// buildings and player-built pieces. Level 2: also traders and Plains villages. Level 3: everything the mod can move. Dungeons: never (ExclusionRules).
    /// </summary>
    internal static class ToolLevelRules
    {
        internal const int MinLevel = 1, MaxLevel = 3;
        internal const string Allowed = "tool level is high enough", TooLow = "the Move Tool needs level {0} for this", NeverMovable = "dungeons are never moved";

        /// <summary>The lowest tool level that may move this kind (0 = never, for dungeon entrances).</summary>
        internal static int RequiredLevel(MoveKind kind, LocationTier tier)
        {
            int level;
            switch (kind)
            {
                case MoveKind.Piece:
                case MoveKind.NetVegetation:
                case MoveKind.StaticVegetation:
                    level = 1; break;
                case MoveKind.Location:
                    level = tier == LocationTier.Small ? 1 : tier == LocationTier.TraderOrVillage ? 2 : 3; break;
                case MoveKind.DungeonEntrance:
                case MoveKind.WorldSpawn:
                    level = 0; break;
                default:
                    level = 3; break;              // creatures, items, carts, ships
            }
            if (RuleLog.IsOn()) RuleLog.Verbose($"ToolLevelRules.RequiredLevel(kind={kind}, tier={tier}): returns {level}");
            return level;
        }

        /// Expected outcome: Success(required level) when the tool's level reaches it; Rejected (with the level needed) otherwise or for never-movable kinds.
        internal static OperationResponse<int> Decide(int toolLevel, MoveKind kind, LocationTier tier)
        {
            int required = RequiredLevel(kind, tier);
            OperationResponse<int> result =
                required == 0 ? OperationResponse<int>.Rejected(NeverMovable)
                : toolLevel >= required ? OperationResponse<int>.Success(required, Allowed)
                : OperationResponse<int>.Rejected(string.Format(TooLow, required));
            if (RuleLog.IsOn()) RuleLog.Verbose($"ToolLevelRules.Decide(toolLevel={toolLevel}, kind={kind}, tier={tier}): returns {RuleLog.Shown(result)}");
            return result;
        }
    }
}
