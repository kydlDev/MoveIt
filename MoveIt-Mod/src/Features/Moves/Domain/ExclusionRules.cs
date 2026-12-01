using KydlCore.Core;
using MoveIt.Core;

namespace MoveIt.Features.Moves.Domain
{
    /// <summary>
    /// D-020..D-022: dungeons and dungeon entrances are never moved; a building AROUND an entrance may be (Winding Tunnels `thehole01`: the building
    /// moves, the entrance stays in the open). The game adapter marks an object as a dungeon part when it is (or holds) the teleport into a dungeon
    /// or stands in a dungeon interior.
    /// </summary>
    internal static class ExclusionRules
    {
        internal const string Movable = "movable", DungeonPart = "dungeons and dungeon entrances are never moved", InInterior = "nothing inside a dungeon is moved";

        /// Expected outcome: Success when the object may be moved at all; Rejected for a dungeon entrance or anything inside a dungeon interior.
        internal static OperationResponse<bool> Decide(MoveKind kind, bool isDungeonEntrancePart, bool standsInDungeonInterior)
        {
            OperationResponse<bool> result =
                kind == MoveKind.DungeonEntrance || isDungeonEntrancePart ? OperationResponse<bool>.Rejected(DungeonPart)
                : standsInDungeonInterior ? OperationResponse<bool>.Rejected(InInterior)
                : OperationResponse<bool>.Success(true, Movable);
            if (RuleLog.IsOn()) RuleLog.Verbose($"ExclusionRules.Decide(kind={kind}, entrancePart={isDungeonEntrancePart}, inInterior={standsInDungeonInterior}): returns {RuleLog.Shown(result)}");
            return result;
        }

        /// <summary>
        /// Which parts of a location move with it (D-021): every networked part except dungeon-entrance parts. Returns true when the part moves.
        /// </summary>
        internal static bool PartMovesWithLocation(bool partIsDungeonEntrance)
        {
            bool moves = !partIsDungeonEntrance;
            if (RuleLog.IsOn()) RuleLog.Verbose($"ExclusionRules.PartMovesWithLocation(entrance={partIsDungeonEntrance}): returns {moves}");
            return moves;
        }
    }
}
