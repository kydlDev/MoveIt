using MoveIt.Core;
using MoveIt.Features.Moves.Domain;

namespace MoveIt.Features.Moves.Application
{
    /// <summary>What the player asks for with the selected object (D-024: always ONE selected object).</summary>
    public enum MoveOp
    {
        /// <summary>Put the object at a new pose.</summary>
        Move,
        /// <summary>Back one step of THIS object's history.</summary>
        Undo,
        /// <summary>Back to THIS object's original spot (clears its steps, D-028).</summary>
        Reset,
    }

    /// <summary>
    /// The facts the server has about one request, read from the game by the adapter (so the pipeline stays pure and unit-tested).
    /// <see cref="ToolLevel"/> comes from the requesting client (the quality of the Move Tool it holds).
    /// </summary>
    internal readonly struct MoveFacts
    {
        internal MoveFacts(MoveOp op, MoveKind kind, LocationTier tier, int toolLevel, bool requesterHosts, bool requesterIsAdmin,
            bool dungeonEntrancePart, bool inDungeonInterior, Pose current, Pose requested)
        {
            Op = op; Kind = kind; Tier = tier; ToolLevel = toolLevel; RequesterHosts = requesterHosts; RequesterIsAdmin = requesterIsAdmin;
            DungeonEntrancePart = dungeonEntrancePart; InDungeonInterior = inDungeonInterior; Current = current; Requested = requested;
            if (RuleLog.On) RuleLog.Every("MoveFacts.ctor", 2d, $"MoveFacts: {op} {kind} level {toolLevel}");
        }

        internal MoveOp Op { get; }
        internal MoveKind Kind { get; }
        internal LocationTier Tier { get; }
        internal int ToolLevel { get; }
        internal bool RequesterHosts { get; }
        internal bool RequesterIsAdmin { get; }
        internal bool DungeonEntrancePart { get; }
        internal bool InDungeonInterior { get; }
        internal Pose Current { get; }
        internal Pose Requested { get; }

        public override string ToString() =>
            $"op={Op}, kind={Kind}, tier={Tier}, toolLevel={ToolLevel}, hosts={RequesterHosts}, admin={RequesterIsAdmin}, entrance={DungeonEntrancePart}, interior={InDungeonInterior}, current={Current}, requested={Requested}";
    }

    /// <summary>The decided move: where the object goes (the executor applies it and tells every client).</summary>
    internal readonly struct MovePlan
    {
        internal MovePlan(MoveOp op, Pose from, Pose to, int stepsLeft)
        {
            Op = op; From = from; To = to; StepsLeft = stepsLeft;
            if (RuleLog.On) RuleLog.Every("MovePlan.ctor", 2d, $"MovePlan: {op} to {to}, steps left {stepsLeft}");
        }

        internal MoveOp Op { get; }
        internal Pose From { get; }
        internal Pose To { get; }
        /// <summary>Undo steps the object has after this request.</summary>
        internal int StepsLeft { get; }

        public override string ToString() => $"{Op} {From} -> {To} (undo steps left {StepsLeft})";
    }
}
