using MoveIt.Core;

namespace MoveIt.Features.Moves.Domain
{
    /// <summary>Where the Move Tool is in one move (D-006 / D-026).</summary>
    public enum ToolPhase
    {
        /// <summary>Nothing selected.</summary>
        Idle,
        /// <summary>An object is picked and the ghost follows the aim.</summary>
        Following,
        /// <summary>A nudge froze the ghost; keys move it, the aim is ignored until right click.</summary>
        Frozen,
        /// <summary>The move was placed; the object stays selected so Undo / Reset apply to it (D-024).</summary>
        Placed
    }

    /// <summary>What the player did with the tool, already mapped from keys (D-026).</summary>
    public enum ToolAction { Pick, Place, Cancel, Rotate, Nudge, Undo, Reset, ToggleLevel }

    /// <summary>What the game side has to do after <see cref="ToolSession.Apply"/>.</summary>
    public enum ToolEffect { None, Selected, SendMove, Deselected, BackToAim, PoseChanged, SendUndo, SendReset, LevelToggled }

    /// <summary>
    /// The pure state machine behind the tool keys (D-026): left click picks / places, right click cancels, wheel rotates, arrows and Page keys nudge,
    /// Z undoes, R resets, G toggles level ground. A nudge freezes the ghost; right click then returns to following the aim. Undo and Reset only
    /// apply to the selected, already placed object (D-024). Level ground is a per-move toggle that starts at the configured default on each pick (D-008).
    /// </summary>
    internal sealed class ToolSession
    {
        private readonly bool _levelDefault;

        internal ToolSession(bool levelGroundDefault) { _levelDefault = levelGroundDefault; LevelGround = levelGroundDefault; }

        internal ToolPhase Phase { get; private set; } = ToolPhase.Idle;
        internal bool LevelGround { get; private set; }

        /// <summary>True while a ghost is shown (following or frozen).</summary>
        internal bool HasGhost => Phase == ToolPhase.Following || Phase == ToolPhase.Frozen;

        internal ToolEffect Apply(ToolAction action)
        {
            ToolEffect effect = Decide(action);
            if (RuleLog.IsOn()) RuleLog.Verbose($"ToolSession.Apply(action={action}, phase={Phase}): returns {effect}, level={LevelGround}");
            return effect;
        }

        private ToolEffect Decide(ToolAction action)
        {
            if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide", 2d, $"ToolSession.Decide(action={action})");
            switch (action)
            {
                case ToolAction.Pick:
                    if (HasGhost) { var returnedAt54 = ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:54", 2d, $"ToolSession.Decide: returns {returnedAt54} (line 54)"); return returnedAt54; }                 // already moving something; place or cancel first
                    Phase = ToolPhase.Following; LevelGround = _levelDefault;
                    { var returnedAt56 = ToolEffect.Selected; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:56", 2d, $"ToolSession.Decide: returns {returnedAt56} (line 56)"); return returnedAt56; }
                case ToolAction.Place:
                    if (!HasGhost) { var returnedAt58 = ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:58", 2d, $"ToolSession.Decide: returns {returnedAt58} (line 58)"); return returnedAt58; }
                    Phase = ToolPhase.Placed;
                    { var returnedAt60 = ToolEffect.SendMove; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:60", 2d, $"ToolSession.Decide: returns {returnedAt60} (line 60)"); return returnedAt60; }
                case ToolAction.Cancel:
                    if (Phase == ToolPhase.Frozen) { Phase = ToolPhase.Following; { var returnedAt62 = ToolEffect.BackToAim; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:62", 2d, $"ToolSession.Decide: returns {returnedAt62} (line 62)"); return returnedAt62; } }
                    if (Phase == ToolPhase.Idle) { var returnedAt63 = ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:63", 2d, $"ToolSession.Decide: returns {returnedAt63} (line 63)"); return returnedAt63; }
                    Phase = ToolPhase.Idle;
                    { var returnedAt65 = ToolEffect.Deselected; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:65", 2d, $"ToolSession.Decide: returns {returnedAt65} (line 65)"); return returnedAt65; }
                case ToolAction.Rotate:
                    { var returnedAt67 = HasGhost ? ToolEffect.PoseChanged : ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:67", 2d, $"ToolSession.Decide: returns {returnedAt67} (line 67)"); return returnedAt67; }
                case ToolAction.Nudge:
                    if (!HasGhost) { var returnedAt69 = ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:69", 2d, $"ToolSession.Decide: returns {returnedAt69} (line 69)"); return returnedAt69; }
                    Phase = ToolPhase.Frozen;
                    { var returnedAt71 = ToolEffect.PoseChanged; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:71", 2d, $"ToolSession.Decide: returns {returnedAt71} (line 71)"); return returnedAt71; }
                case ToolAction.Undo:
                    { var returnedAt73 = Phase == ToolPhase.Placed ? ToolEffect.SendUndo : ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:73", 2d, $"ToolSession.Decide: returns {returnedAt73} (line 73)"); return returnedAt73; }
                case ToolAction.Reset:
                    { var returnedAt75 = Phase == ToolPhase.Placed ? ToolEffect.SendReset : ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:75", 2d, $"ToolSession.Decide: returns {returnedAt75} (line 75)"); return returnedAt75; }
                case ToolAction.ToggleLevel:
                    if (Phase == ToolPhase.Idle) { var returnedAt77 = ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:77", 2d, $"ToolSession.Decide: returns {returnedAt77} (line 77)"); return returnedAt77; }
                    LevelGround = !LevelGround;
                    { var returnedAt79 = ToolEffect.LevelToggled; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:79", 2d, $"ToolSession.Decide: returns {returnedAt79} (line 79)"); return returnedAt79; }
                default:
                    { var returnedAt81 = ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:81", 2d, $"ToolSession.Decide: returns {returnedAt81} (line 81)"); return returnedAt81; }
            }
        }
    }
}
