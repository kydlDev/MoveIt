using System.Collections.Generic;
using MoveIt.Core;

namespace MoveIt.Features.Moves.Domain
{
    /// <summary>
    /// D-009 / D-024: the shared position list of ONE moved object on the server: where the world (or its builder) first put it, and the poses it
    /// had before each later move (newest last), so undo steps back one move at a time and reset returns to the original. Keyed by MoveIt's own id.
    /// </summary>
    internal sealed class ObjectHistory
    {
        internal ObjectHistory(long key, Pose original)
        {
            Key = key;
            Original = original;
            Steps = new List<Pose>();
            if (RuleLog.On) RuleLog.Verbose($"ObjectHistory: new for key={key}, original={original}");
        }

        /// <summary>MoveIt's own id of the object (survives world reloads, unlike a ZDOID).</summary>
        internal long Key { get; }

        /// <summary>Where the object was before its very first move: never changes (the red dashed outline marks it, D-009).</summary>
        internal Pose Original { get; }

        /// <summary>The pose before each move, oldest first; undo takes the last one.</summary>
        internal List<Pose> Steps { get; }
    }
}
