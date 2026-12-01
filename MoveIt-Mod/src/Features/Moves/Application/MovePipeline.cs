using KydlCore.Core;
using MoveIt.Core;
using MoveIt.Features.Moves.Domain;

namespace MoveIt.Features.Moves.Application
{
    /// <summary>
    /// The server's decision for one request about ONE selected object (Architecture.md step 3): validation steps in order - permission (D-004),
    /// never a dungeon part (D-020..D-022), tool level (D-014 / D-025), a real pose - then the deciding step that also updates THAT object's history
    /// (move: record; undo: step back; reset: original and clear, D-024 / D-028). Pure: the adapter reads the facts, the executor applies the plan.
    /// </summary>
    internal static class MovePipeline
    {
        internal const string NoHistory = "no history object given";

        /// Expected outcome: Success(plan) with the pose to apply; Rejected with the first failing check's reason; Ignored when nothing would change.
        internal static OperationResponse<MovePlan> Decide(MoveFacts facts, ObjectHistory history)
        {
            OperationResponse<MovePlan> result = Validate(facts);
            if (result.Status == ResponseStatus.Success) result = history == null ? OperationResponse<MovePlan>.Failed(NoHistory) : Apply(facts, history);
            if (RuleLog.IsOn()) RuleLog.Verbose($"MovePipeline.Decide({facts}): returns {RuleLog.Shown(result)}");
            return result;
        }

        /// <summary>The checks that do not depend on the history, in priority order. Expected outcome: Success (no plan yet) or the first rejection.</summary>
        static OperationResponse<MovePlan> Validate(MoveFacts f)
        {
            var permission = PermissionRules.Decide(f.RequesterHosts, f.RequesterIsAdmin);
            var exclusion = ExclusionRules.Decide(f.Kind, f.DungeonEntrancePart, f.InDungeonInterior);
            var level = ToolLevelRules.Decide(f.ToolLevel, f.Kind, f.Tier);
            OperationResponse<MovePlan> result =
                !permission.IsSuccess ? permission.As<MovePlan>()
                : !exclusion.IsSuccess ? exclusion.As<MovePlan>()
                : !level.IsSuccess ? level.As<MovePlan>()
                : !f.Current.IsFinite || (f.Op == MoveOp.Move && !f.Requested.IsFinite) ? OperationResponse<MovePlan>.Rejected(HistoryRules.BadPose)
                : OperationResponse<MovePlan>.Success(default(MovePlan), "checks passed");
            if (RuleLog.IsOn()) RuleLog.Verbose($"MovePipeline.Validate: permission={permission.Status}, exclusion={exclusion.Status}, level={level.Status}: returns {RuleLog.Shown(result)}");
            return result;
        }

        /// <summary>The deciding step: what the history says for this op. Expected outcome: Success(plan), or the history rule's rejection / ignore.</summary>
        static OperationResponse<MovePlan> Apply(MoveFacts f, ObjectHistory history)
        {
            OperationResponse<MovePlan> result;
            switch (f.Op)
            {
                case MoveOp.Move:
                {
                    var recorded = HistoryRules.Record(history, f.Current, f.Requested);
                    result = recorded.IsSuccess ? OperationResponse<MovePlan>.Success(new MovePlan(f.Op, f.Current, f.Requested, history.Steps.Count), recorded.Reason)
                        : recorded.As<MovePlan>();
                    break;
                }
                case MoveOp.Undo:
                {
                    var back = HistoryRules.Undo(history);
                    result = back.IsSuccess ? OperationResponse<MovePlan>.Success(new MovePlan(f.Op, f.Current, back.Value, history.Steps.Count), back.Reason)
                        : back.As<MovePlan>();
                    break;
                }
                default:
                {
                    var original = HistoryRules.Reset(history, f.Current);
                    result = original.IsSuccess ? OperationResponse<MovePlan>.Success(new MovePlan(f.Op, f.Current, original.Value, 0), original.Reason)
                        : original.As<MovePlan>();
                    break;
                }
            }
            if (RuleLog.IsOn()) RuleLog.Verbose($"MovePipeline.Apply(op={f.Op}, key={history.Key}): returns {RuleLog.Shown(result)}");
            return result;
        }
    }
}
