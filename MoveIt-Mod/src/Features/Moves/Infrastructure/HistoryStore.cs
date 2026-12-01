using System.Collections.Generic;
using KydlCore.Common;
using MoveIt.Features.Moves.Domain;

namespace MoveIt.Features.Moves.Infrastructure
{
    /// <summary>
    /// The server's position lists of moved objects, by MoveIt key (D-009 / D-024: one shared list per object). Lives for one world session;
    /// <see cref="HistoryPersistence"/> loads it from and saves it to BepInEx\config\MoveIt\&lt;world&gt;\ (T-006 c). The file load runs on a
    /// background thread, so every access is under one lock.
    /// </summary>
    internal static class HistoryStore
    {
        static readonly Dictionary<long, ObjectHistory> Histories = new Dictionary<long, ObjectHistory>();
        static readonly object Gate = new object();

        /// <summary>The history of an object, or null when it was never moved.</summary>
        internal static ObjectHistory Find(long key)
        {
            ObjectHistory h;
            lock (Gate) h = Histories.TryGetValue(key, out ObjectHistory found) ? found : null;
            ModLog.Verbose($"HistoryStore.Find(key={key}): {(h == null ? "<none>" : h.Steps.Count + " step(s), original " + h.Original)}");
            return h;
        }

        /// <summary>The history of an object, made with <paramref name="original"/> when it has none yet.</summary>
        internal static ObjectHistory GetOrStart(long key, Pose original)
        {
            ObjectHistory h;
            int known;
            lock (Gate)
            {
                if (!Histories.TryGetValue(key, out h)) { h = HistoryRules.Start(key, original); Histories[key] = h; }
                known = Histories.Count;
            }
            ModLog.Verbose($"HistoryStore.GetOrStart(key={key}): {h.Steps.Count} step(s), {known} object(s) known");
            return h;
        }

        /// <summary>
        /// Adds the lists read from the world's file. A list the running session already made for the same key wins (it is newer).
        /// Expected outcome: how many lists were added.
        /// </summary>
        internal static int Merge(IEnumerable<ObjectHistory> loaded)
        {
            int added = 0;
            lock (Gate)
            {
                foreach (ObjectHistory h in loaded)
                {
                    if (Histories.ContainsKey(h.Key)) continue;
                    Histories[h.Key] = h;
                    added++;
                }
            }
            ModLog.Verbose($"HistoryStore.Merge: {added} list(s) added");
            return added;
        }

        /// <summary>A copy of every list for the file writer (poses are immutable, so copying the step lists is enough).</summary>
        internal static List<ObjectHistory> Snapshot()
        {
            var copy = new List<ObjectHistory>();
            lock (Gate)
            {
                foreach (ObjectHistory h in Histories.Values)
                {
                    var c = new ObjectHistory(h.Key, h.Original);
                    c.Steps.AddRange(h.Steps);
                    copy.Add(c);
                }
            }
            ModLog.Verbose($"HistoryStore.Snapshot: {copy.Count} list(s)");
            return copy;
        }

        /// <summary>Forgets every list (a new world session starts). Expected outcome: the store is empty.</summary>
        internal static bool Clear()
        {
            int had;
            bool empty;
            lock (Gate) { had = Histories.Count; Histories.Clear(); empty = Histories.Count == 0; }
            ModLog.Verbose($"HistoryStore.Clear: {had} object list(s) dropped");
            return empty;
        }
    }
}
