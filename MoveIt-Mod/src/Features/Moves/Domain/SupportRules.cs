using MoveIt.Core;

namespace MoveIt.Features.Moves.Domain
{
    /// <summary>
    /// Building support after a move (user 2026-12-01). The game caches, per piece, its collision bounds and the neighbours that carry it, and
    /// recalculates only when that cache is cleared. A moved piece therefore has to drop its own cache, and so does every piece that touched it at
    /// the OLD spot (it lost a support) or touches it at the NEW spot (it gained one). These rules decide whether that is needed and how far to look.
    /// </summary>
    internal static class SupportRules
    {
        /// <summary>Slack added around a piece so neighbours that only touch its edge are found too, in metres.</summary>
        internal const float Margin = 1.0f;
        /// <summary>Never scan less than this, in metres (a tiny piece still touches its neighbours).</summary>
        internal const float MinRadius = 2.0f;
        /// <summary>Never scan more than this, in metres (a huge piece must not make the scan cover the whole base).</summary>
        internal const float MaxRadius = 16.0f;

        /// <summary>How long a moved piece keeps unlimited support (no support wear) after its last move, in seconds (user 2026-12-03:
        /// "temporarily give the moved buildings infinite support while being moved"). Long enough for the levelled ground under it to be rebuilt.</summary>
        internal const float GraceSeconds = 5.0f;

        /// Expected outcome: the time the grace of a piece ends when it is moved at <paramref name="now"/>: a later end it already has is kept (one location move moves many pieces).
        internal static float GraceUntil(float now, float currentUntil)
        {
            float until = currentUntil > now + GraceSeconds ? currentUntil : now + GraceSeconds;
            if (RuleLog.IsOn()) RuleLog.Verbose($"SupportRules.GraceUntil(now={now}, currentUntil={currentUntil}): returns {until}");
            return until;
        }

        /// Expected outcome: true when the move changed the pose enough that support has to be recalculated.
        internal static bool NeedsRefresh(Pose from, Pose to)
        {
            bool needed = !from.Equals(to);
            if (RuleLog.IsOn()) RuleLog.Verbose($"SupportRules.NeedsRefresh(from={from}, to={to}): returns {needed}");
            return needed;
        }

        /// Expected outcome: the radius (metres) around the old and the new spot in which pieces drop their support cache; clamped to MinRadius..MaxRadius.
        internal static float ScanRadius(float pieceExtent)
        {
            float wanted = float.IsNaN(pieceExtent) || pieceExtent < 0f ? 0f : pieceExtent + Margin;
            float radius = wanted < MinRadius ? MinRadius : wanted > MaxRadius ? MaxRadius : wanted;
            if (RuleLog.IsOn()) RuleLog.Verbose($"SupportRules.ScanRadius(extent={pieceExtent}): returns {radius}");
            return radius;
        }
    }
}
