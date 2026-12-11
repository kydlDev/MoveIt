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
                    if (HasGhost) { var decide = ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:54", 2d, $"ToolSession.Decide: returns {decide} (line 54)"); return decide; }                 // already moving something; place or cancel first
                    Phase = ToolPhase.Following; LevelGround = _levelDefault;
                    { var decideResult = ToolEffect.Selected; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:56", 2d, $"ToolSession.Decide: returns {decideResult} (line 56)"); return decideResult; }
                case ToolAction.Place:
                    if (!HasGhost) { var decideValue = ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:58", 2d, $"ToolSession.Decide: returns {decideValue} (line 58)"); return decideValue; }
                    Phase = ToolPhase.Placed;
                    { var decide2 = ToolEffect.SendMove; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:60", 2d, $"ToolSession.Decide: returns {decide2} (line 60)"); return decide2; }
                case ToolAction.Cancel:
                    if (Phase == ToolPhase.Frozen) { Phase = ToolPhase.Following; { var decide3 = ToolEffect.BackToAim; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:62", 2d, $"ToolSession.Decide: returns {decide3} (line 62)"); return decide3; } }
                    if (Phase == ToolPhase.Idle) { var decide4 = ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:63", 2d, $"ToolSession.Decide: returns {decide4} (line 63)"); return decide4; }
                    Phase = ToolPhase.Idle;
                    { var decide5 = ToolEffect.Deselected; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:65", 2d, $"ToolSession.Decide: returns {decide5} (line 65)"); return decide5; }
                case ToolAction.Rotate:
                    { var decide6 = HasGhost ? ToolEffect.PoseChanged : ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:67", 2d, $"ToolSession.Decide: returns {decide6} (line 67)"); return decide6; }
                case ToolAction.Nudge:
                    if (!HasGhost) { var decide7 = ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:69", 2d, $"ToolSession.Decide: returns {decide7} (line 69)"); return decide7; }
                    Phase = ToolPhase.Frozen;
                    { var decide8 = ToolEffect.PoseChanged; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:71", 2d, $"ToolSession.Decide: returns {decide8} (line 71)"); return decide8; }
                case ToolAction.Undo:
                    { var decide9 = Phase == ToolPhase.Placed ? ToolEffect.SendUndo : ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:73", 2d, $"ToolSession.Decide: returns {decide9} (line 73)"); return decide9; }
                case ToolAction.Reset:
                    { var decide10 = Phase == ToolPhase.Placed ? ToolEffect.SendReset : ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:75", 2d, $"ToolSession.Decide: returns {decide10} (line 75)"); return decide10; }
                case ToolAction.ToggleLevel:
                    if (Phase == ToolPhase.Idle) { var decide11 = ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:77", 2d, $"ToolSession.Decide: returns {decide11} (line 77)"); return decide11; }
                    LevelGround = !LevelGround;
                    { var decide12 = ToolEffect.LevelToggled; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:79", 2d, $"ToolSession.Decide: returns {decide12} (line 79)"); return decide12; }
                default:
                    { var decide13 = ToolEffect.None; if (RuleLog.IsOn()) RuleLog.Every("ToolSession.Decide:81", 2d, $"ToolSession.Decide: returns {decide13} (line 81)"); return decide13; }
            }
        }
    }
}
