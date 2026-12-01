using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using KydlCore.Core;
using MoveIt.Core;

namespace MoveIt.Features.Moves.Domain
{
    /// <summary>
    /// D-009 / T-006 (c): the text of one world's history file (BepInEx\config\MoveIt\&lt;world&gt;\history.txt). One header line, then one line per moved
    /// object: its MoveIt key, its original pose and the pose before each move (oldest first), every pose = 7 numbers (x y z qx qy qz qw), all separated by
    /// single spaces, invariant culture. An object that is back at its original spot (no steps) is not written: its original is where it stands.
    /// </summary>
    internal static class HistoryFile
    {
        internal const string Header = "MoveIt-History 1";
        internal const string FileName = "history.txt";
        const int PoseNumbers = 7;

        /// Expected outcome: the whole file text (always starts with the header; objects without steps are left out).
        internal static string Serialize(IEnumerable<ObjectHistory> histories)
        {
            var sb = new StringBuilder(Header).Append('\n');
            int written = 0;
            foreach (ObjectHistory h in histories)
            {
                if (h.Steps.Count == 0) continue;
                sb.Append(h.Key.ToString(CultureInfo.InvariantCulture));
                AppendPose(sb, h.Original);
                foreach (Pose step in h.Steps) AppendPose(sb, step);
                sb.Append('\n');
                written++;
            }
            if (RuleLog.IsOn()) RuleLog.Verbose($"HistoryFile.Serialize: {written} object(s) written");
            return sb.ToString();
        }

        /// Expected outcome: Success(the objects of every good line; bad lines are counted in the reason and skipped); Rejected when the header is missing or wrong.
        internal static OperationResponse<List<ObjectHistory>> Parse(string text)
        {
            OperationResponse<List<ObjectHistory>> result;
            string[] lines = (text ?? "").Replace("\r", "").Split('\n');
            if (lines.Length == 0 || lines[0].Trim() != Header) result = OperationResponse<List<ObjectHistory>>.Rejected("not a MoveIt history file");
            else
            {
                var list = new List<ObjectHistory>();
                int bad = 0;
                for (int i = 1; i < lines.Length; i++)
                {
                    if (lines[i].Trim().Length == 0) continue;
                    ObjectHistory h = ParseLine(lines[i]);
                    if (h == null) bad++; else list.Add(h);
                }
                result = OperationResponse<List<ObjectHistory>>.Success(list, bad == 0 ? list.Count + " object(s)" : list.Count + " object(s), " + bad + " bad line(s) skipped");
            }
            if (RuleLog.IsOn()) RuleLog.Verbose($"HistoryFile.Parse({(text ?? "").Length} chars): returns {RuleLog.Shown(result)}");
            return result;
        }

        static ObjectHistory ParseLine(string line)
        {
            string[] t = line.Trim().Split(' ');
            ObjectHistory history = null;
            bool shapeOk = t.Length >= 1 + 2 * PoseNumbers && (t.Length - 1) % PoseNumbers == 0;
            if (shapeOk && long.TryParse(t[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out long key) && key != 0L)
            {
                int poses = (t.Length - 1) / PoseNumbers;
                var all = new List<Pose>(poses);
                for (int p = 0; p < poses && all.Count == p; p++)
                {
                    if (TryPose(t, 1 + p * PoseNumbers, out Pose pose)) all.Add(pose);
                }
                if (all.Count == poses)
                {
                    history = new ObjectHistory(key, all[0]);
                    for (int s = 1; s < all.Count; s++) history.Steps.Add(all[s]);
                }
            }
            if (RuleLog.IsOn()) RuleLog.Verbose($"HistoryFile.ParseLine({t.Length} tokens): returns {(history == null ? "<bad>" : history.Steps.Count + " step(s)")}");
            return history;
        }

        static bool TryPose(string[] t, int at, out Pose pose)
        {
            var v = new float[PoseNumbers];
            bool ok = true;
            for (int i = 0; i < PoseNumbers && ok; i++) ok = float.TryParse(t[at + i], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]);
            pose = ok ? new Pose(v[0], v[1], v[2], v[3], v[4], v[5], v[6]) : default(Pose);
            ok = ok && pose.IsFinite;
            if (RuleLog.IsOn()) RuleLog.Every("HistoryFile.TryPose", 5d, $"HistoryFile.TryPose(at={at}): returns {ok}, pose {pose}");
            return ok;
        }

        static void AppendPose(StringBuilder sb, Pose p)
        {
            if (RuleLog.IsOn()) RuleLog.Every("HistoryFile.AppendPose", 5d, $"HistoryFile.AppendPose: {p}");
            foreach (float f in new[] { p.X, p.Y, p.Z, p.Qx, p.Qy, p.Qz, p.Qw }) sb.Append(' ').Append(f.ToString("R", CultureInfo.InvariantCulture));
        }

        /// Expected outcome: a folder name that is safe on every OS for any world name (letters, digits, '-', '_', '.', space kept; the rest becomes '_'; never empty).
        internal static string FolderName(string worldName)
        {
            var sb = new StringBuilder();
            foreach (char c in worldName ?? "")
                sb.Append(char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.' || c == ' ' ? c : '_');
            string name = sb.ToString().Trim().TrimEnd('.');
            if (name.Length == 0 || name == "." || name == "..") name = "world";
            if (RuleLog.IsOn()) RuleLog.Verbose($"HistoryFile.FolderName('{worldName}'): returns '{name}'");
            return name;
        }
    }
}
