using KydlCore.Core;
using MoveIt.Core;

namespace MoveIt.Features.Moves.Domain
{
    /// <summary>
    /// D-009 / D-024: undo and reset of the SELECTED object only (no global undo). Record a move: the first one keeps the original; every move
    /// pushes the pose the object had before it. Undo: back to the last pushed pose (and pop it). Reset: back to the original (the list is cleared).
    /// The list keeps at most <see cref="MaxSteps"/> steps per object: the oldest step goes, the original always stays.
    /// </summary>
    internal static class HistoryRules
    {
        internal const int MaxSteps = 50;
        internal const string Recorded = "move recorded", NoChange = "the pose did not change", NothingToUndo = "nothing to undo for this object",
            NotMoved = "this object was never moved", AlreadyOriginal = "already at its original spot", Undone = "moved back one step", ResetDone = "back to the original spot",
            BadPose = "the pose is not a real position";

        /// <summary>A fresh history for an object that is moved for the first time.</summary>
        internal static ObjectHistory Start(long key, Pose original)
        {
            var history = new ObjectHistory(key, original);
            if (RuleLog.IsOn()) RuleLog.Verbose($"HistoryRules.Start(key={key}, original={original}): returns a history with 0 steps");
            return history;
        }

        /// Expected outcome: Success(steps after) when the move changes the pose; Ignored when from == to; Rejected for a pose that is not finite.
        internal static OperationResponse<int> Record(ObjectHistory history, Pose from, Pose to)
        {
            OperationResponse<int> result;
            if (!from.IsFinite || !to.IsFinite) result = OperationResponse<int>.Rejected(BadPose);
            else if (from.Equals(to)) result = OperationResponse<int>.Ignored(NoChange);
            else
            {
                history.Steps.Add(from);
                if (history.Steps.Count > MaxSteps) history.Steps.RemoveAt(0);      // oldest step goes; Original stays
                result = OperationResponse<int>.Success(history.Steps.Count, Recorded);
            }
            if (RuleLog.IsOn()) RuleLog.Verbose($"HistoryRules.Record(key={history.Key}, from={from}, to={to}): returns {RuleLog.Shown(result)}");
            return result;
        }

        /// Expected outcome: Success(the pose to move back to) and the step is removed; Rejected when the object has no step left.
        internal static OperationResponse<Pose> Undo(ObjectHistory history)
        {
            OperationResponse<Pose> result;
            if (history == null) result = OperationResponse<Pose>.Rejected(NotMoved);
            else if (history.Steps.Count == 0) result = OperationResponse<Pose>.Rejected(NothingToUndo);
            else
            {
                Pose back = history.Steps[history.Steps.Count - 1];
                history.Steps.RemoveAt(history.Steps.Count - 1);
                result = OperationResponse<Pose>.Success(back, Undone);
            }
            if (RuleLog.IsOn()) RuleLog.Verbose($"HistoryRules.Undo(key={(history == null ? "<none>" : history.Key.ToString())}): returns {RuleLog.Shown(result)}, steps left={(history == null ? 0 : history.Steps.Count)}");
            return result;
        }

        /// Expected outcome: Success(original) and the steps are cleared; Rejected when never moved or already at the original spot.
        internal static OperationResponse<Pose> Reset(ObjectHistory history, Pose current)
        {
            OperationResponse<Pose> result;
            if (history == null) result = OperationResponse<Pose>.Rejected(NotMoved);
            else if (current.Equals(history.Original)) result = OperationResponse<Pose>.Rejected(AlreadyOriginal);
            else
            {
                history.Steps.Clear();
                result = OperationResponse<Pose>.Success(history.Original, ResetDone);
            }
            if (RuleLog.IsOn()) RuleLog.Verbose($"HistoryRules.Reset(key={(history == null ? "<none>" : history.Key.ToString())}, current={current}): returns {RuleLog.Shown(result)}");
            return result;
        }
    }
}
