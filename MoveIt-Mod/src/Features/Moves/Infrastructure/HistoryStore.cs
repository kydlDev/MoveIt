using System.Collections.Generic;
using KydlCore.Common;
using MoveIt.Features.Moves.Domain;

namespace MoveIt.Features.Moves.Infrastructure
{
    /// <summary>
    /// The server's position lists of moved objects, by MoveIt key (D-009 / D-024: one shared list per object). In memory for this world session;
    /// T-006 step (c) saves / loads it in BepInEx\config\MoveIt\&lt;world&gt;\ (D-009).
    /// </summary>
    internal static class HistoryStore
    {
        static readonly Dictionary<long, ObjectHistory> Histories = new Dictionary<long, ObjectHistory>();

        /// <summary>The history of an object, or null when it was never moved.</summary>
        internal static ObjectHistory Find(long key)
        {
            ObjectHistory h = Histories.TryGetValue(key, out ObjectHistory found) ? found : null;
            ModLog.Verbose($"HistoryStore.Find(key={key}): {(h == null ? "<none>" : h.Steps.Count + " step(s), original " + h.Original)}");
            return h;
        }

        /// <summary>The history of an object, made with <paramref name="original"/> when it has none yet.</summary>
        internal static ObjectHistory GetOrStart(long key, Pose original)
        {
            ObjectHistory h = Find(key);
            if (h == null) { h = HistoryRules.Start(key, original); Histories[key] = h; }
            ModLog.Verbose($"HistoryStore.GetOrStart(key={key}): {h.Steps.Count} step(s), {Histories.Count} object(s) known");
            return h;
        }

        /// <summary>Forgets every list (a new world session starts). Expected outcome: the store is empty.</summary>
        internal static bool Clear()
        {
            int had = Histories.Count;
            Histories.Clear();
            ModLog.Verbose($"HistoryStore.Clear: {had} object list(s) dropped");
            return Histories.Count == 0;
        }
    }
}
