using MoveIt.Core;

namespace MoveIt.Features.Moves.Domain
{
    /// <summary>Why the ghost is green or red (D-006).</summary>
    public enum PlacementVerdict { Ok, NotAllowed, NoTarget, InvalidPose, TooFar, Blocked }

    /// <summary>What the game side measured about the ghost's spot this frame; no Unity types.</summary>
    internal readonly struct PlacementFacts
    {
        internal PlacementFacts(bool allowed, bool hasTarget, Pose requested, float playerDistance, bool blocked)
        {
            if (RuleLog.IsOn()) RuleLog.Every("PlacementFacts.PlacementFacts", 2d, $"PlacementFacts.PlacementFacts(allowed={allowed}, hasTarget={hasTarget}, requested={requested}, playerDistance={playerDistance}, blocked={blocked})");
            Allowed = allowed; HasTarget = hasTarget; Requested = requested; PlayerDistance = playerDistance; Blocked = blocked;
        }

        internal bool Allowed { get; }
        internal bool HasTarget { get; }
        internal Pose Requested { get; }
        /// <summary>Distance from the player to the requested spot, in metres.</summary>
        internal float PlayerDistance { get; }
        /// <summary>The spot overlaps something that cannot share it.</summary>
        internal bool Blocked { get; }
    }

    /// <summary>
    /// Decides the ghost colour: green only when the move is allowed, there is a target, the pose is finite, the spot is within the player's reach and
    /// not blocked. The first failing check wins, so the key hint can say why the ghost is red.
    /// </summary>
    internal static class PlacementRules
    {
        internal static PlacementVerdict Check(PlacementFacts facts, float maxReachMetres)
        {
            PlacementVerdict verdict;
            if (!facts.Allowed) verdict = PlacementVerdict.NotAllowed;
            else if (!facts.HasTarget) verdict = PlacementVerdict.NoTarget;
            else if (!facts.Requested.IsFinite) verdict = PlacementVerdict.InvalidPose;
            else if (float.IsNaN(facts.PlayerDistance) || facts.PlayerDistance > maxReachMetres) verdict = PlacementVerdict.TooFar;
            else if (facts.Blocked) verdict = PlacementVerdict.Blocked;
            else verdict = PlacementVerdict.Ok;
            if (RuleLog.IsOn()) RuleLog.Verbose($"PlacementRules.Check(dist={facts.PlayerDistance:0.#}m, reach={maxReachMetres:0.#}m, blocked={facts.Blocked}): returns {verdict}");
            return verdict;
        }
    }
}
