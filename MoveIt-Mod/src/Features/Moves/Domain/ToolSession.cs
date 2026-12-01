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
            switch (action)
            {
                case ToolAction.Pick:
                    if (HasGhost) return ToolEffect.None;                 // already moving something; place or cancel first
                    Phase = ToolPhase.Following; LevelGround = _levelDefault;
                    return ToolEffect.Selected;
                case ToolAction.Place:
                    if (!HasGhost) return ToolEffect.None;
                    Phase = ToolPhase.Placed;
                    return ToolEffect.SendMove;
                case ToolAction.Cancel:
                    if (Phase == ToolPhase.Frozen) { Phase = ToolPhase.Following; return ToolEffect.BackToAim; }
                    if (Phase == ToolPhase.Idle) return ToolEffect.None;
                    Phase = ToolPhase.Idle;
                    return ToolEffect.Deselected;
                case ToolAction.Rotate:
                    return HasGhost ? ToolEffect.PoseChanged : ToolEffect.None;
                case ToolAction.Nudge:
                    if (!HasGhost) return ToolEffect.None;
                    Phase = ToolPhase.Frozen;
                    return ToolEffect.PoseChanged;
                case ToolAction.Undo:
                    return Phase == ToolPhase.Placed ? ToolEffect.SendUndo : ToolEffect.None;
                case ToolAction.Reset:
                    return Phase == ToolPhase.Placed ? ToolEffect.SendReset : ToolEffect.None;
                case ToolAction.ToggleLevel:
                    if (Phase == ToolPhase.Idle) return ToolEffect.None;
                    LevelGround = !LevelGround;
                    return ToolEffect.LevelToggled;
                default:
                    return ToolEffect.None;
            }
        }
    }
}
