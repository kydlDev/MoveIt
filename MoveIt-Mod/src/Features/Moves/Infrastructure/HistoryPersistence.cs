using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using BepInEx;
using KydlCore.Common;
using MoveIt.Features.Moves.Domain;

namespace MoveIt.Features.Moves.Infrastructure
{
    /// <summary>
    /// T-006 (c): keeps <see cref="HistoryStore"/> in BepInEx\config\MoveIt\&lt;world&gt;\history.txt (user exception to rule 18, D-009). Only the server /
    /// own host does it. All file IO runs on a background thread (rule 38): the load at world start, and a save a moment after the last change
    /// (changes within <see cref="SaveDelayMs"/> share one write; the text is built on the main thread from a snapshot, the thread only writes it).
    /// </summary>
    internal static class HistoryPersistence
    {
        internal const int SaveDelayMs = 2000;
        static readonly object Gate = new object();
        static string _file;                 // null while no world is active
        static System.Threading.Timer _timer;
        static string _pending;              // the text waiting for the writer

        /// <summary>Path of the active world's file, or null.</summary>
        internal static string CurrentFile { get { lock (Gate) return _file; } }

        /// <summary>Server only: a world session starts. Drops the old lists and loads the world's file in the background. Expected outcome: true when loading was started.</summary>
        internal static bool StartWorld(string worldName)
        {
            string folder = Path.Combine(Paths.ConfigPath, "MoveIt", HistoryFile.FolderName(worldName));
            string file = Path.Combine(folder, HistoryFile.FileName);
            lock (Gate) { _file = file; _pending = null; }
            HistoryStore.Clear();
            Task.Run(() => Load(file));
            ModLog.State("move history", "<no world>", file, "world session started, loading in the background");
            return true;
        }

        /// <summary>The world session ends: writes what is waiting and forgets the file. Expected outcome: true when nothing is left unwritten.</summary>
        internal static bool EndWorld()
        {
            string file;
            lock (Gate) file = _file;
            bool ok = true;
            if (file != null)
            {
                string text = HistoryFile.Serialize(HistoryStore.Snapshot());
                ok = Write(file, text);                     // once, at shutdown: the world is closing anyway
            }
            lock (Gate) { _timer?.Dispose(); _timer = null; _file = null; _pending = null; }
            ModLog.State("move history", file ?? "<no world>", "<no world>", "world session ended, written=" + ok);
            return ok;
        }

        /// <summary>A list changed: saves soon (restarts the delay). Main thread. Expected outcome: true when a save is scheduled.</summary>
        internal static bool MarkDirty()
        {
            string file;
            lock (Gate) file = _file;
            if (file == null) { ModLog.Verbose("HistoryPersistence.MarkDirty: no active world, nothing scheduled, file=" + (file ?? "<none>")); return false; }
            string text = HistoryFile.Serialize(HistoryStore.Snapshot());
            lock (Gate)
            {
                _pending = text;
                if (_timer == null) _timer = new System.Threading.Timer(_ => Flush(), null, SaveDelayMs, Timeout.Infinite);
                else _timer.Change(SaveDelayMs, Timeout.Infinite);
            }
            ModLog.Verbose($"HistoryPersistence.MarkDirty: save in {SaveDelayMs} ms ({text.Length} chars)");
            return true;
        }

        static void Flush()
        {
            string file, text;
            lock (Gate) { file = _file; text = _pending; _pending = null; }
            ModLog.Verbose($"HistoryPersistence.Flush: file={file ?? "<none>"}, text={(text == null ? 0 : text.Length)} chars");
            if (file != null && text != null) Write(file, text);
        }

        static void Load(string file)
        {
            try
            {
                if (!File.Exists(file)) { ModLog.Info("MoveIt history: no file yet for this world (" + file + ")"); return; }
                var parsed = HistoryFile.Parse(File.ReadAllText(file));
                if (!parsed.IsSuccess) { ModLog.Warn("MoveIt history: " + file + " ignored: " + parsed.Reason); return; }
                int added = HistoryStore.Merge(parsed.Value);
                ModLog.Info($"MoveIt history: loaded {added} moved object(s) from {file} ({parsed.Reason})");
            }
            catch (Exception e) { ModLog.Warn("MoveIt history: could not read " + file + ": " + e.Message); }
        }

        /// <summary>Atomic write: a temp file, then replace, so a crash never leaves half a file. Expected outcome: true when written.</summary>
        static bool Write(string file, string text)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                string tmp = file + ".tmp";
                File.WriteAllText(tmp, text);
                if (File.Exists(file)) File.Replace(tmp, file, null); else File.Move(tmp, file);
                ModLog.Verbose($"HistoryPersistence.Write: {text.Length} chars to {file}");
                return true;
            }
            catch (Exception e)
            {
                ModLog.Warn("MoveIt history: could not write " + file + ": " + e.Message);
                return false;
            }
        }
    }
}

