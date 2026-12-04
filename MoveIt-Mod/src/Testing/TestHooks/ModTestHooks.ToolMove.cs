using KydlCore.Common;
using MoveIt.Core;
using MoveIt.Features.Moves.Infrastructure;
using MoveIt.Features.Tool.Infrastructure;
using UnityEngine;

namespace MoveIt.Testing.TestHooks
{
    /// <summary>
    /// DrakesTestLab hooks, part of <see cref="ModTestHooks"/>: the move of the picked object WITH THE MOVE TOOL IN HAND (user 2026-12-04, D-033). MoveIt.pickedMoveAway starts it, every
    /// MoveIt.pickedMoved poll advances it: hold the tool of the tier, stand next to the object, aim, left click (pick), walk to the new spot, aim, left click (place) - all through
    /// MoveToolController, the code the mouse uses. A refusal because the new ground is not loaded yet starts the whole round again (the tiles need a few frames).
    /// </summary>
    internal static partial class ModTestHooks
    {
        /// <summary>Calls the steps of the move with the tool once per frame (a lab test only waits for the result).</summary>
        sealed class ToolMoveDriver : MonoBehaviour
        {
            void Update() { ToolMoveFrame(); }
        }

        static ToolMoveDriver _tmDriver;

        enum ToolMoveStep { None, Aim, Pick, Away, Done }

        static ToolMoveStep _tmStep = ToolMoveStep.None;
        static float _tmAt, _tmReadyAt;
        static int _tmTries;
        static double _tmExtra = 12;
        static string _tmNote = "";
        const float ToolMoveSettle = 1.2f;      // seconds the ghost needs to follow a new aim
        const int ToolMoveMaxTries = 25;

        /// Moves the picked object east like the move hook did, but with the Move Tool in hand (pick and place by left click, the tool of its tier). Returns "sent ..." when the round started, or why not.
        [TestHook("MoveIt.pickedMoveAway")]
        static string PickedMoveAway(double extra = 12)
        {
            GameObject go = PickedObject();
            Player p = Player.m_localPlayer;
            string text = go == null || p == null ? "nothing picked, or it is not loaded" : "sent (the Move Tool in hand: " + EnsureTool(p, _pickedLevel) + ")";
            if (go != null && p != null)
            {
                _tmStep = ToolMoveStep.Aim;
                _tmAt = Time.time;
                _tmReadyAt = 0f;
                _tmTries = 1;
                _tmExtra = extra;
                _tmNote = "";
                _awayTries = 0;
                if (_tmDriver == null) _tmDriver = new GameObject("MoveItToolMoveDriver").AddComponent<ToolMoveDriver>();
            }
            ModLog.Verbose($"ModTestHooks.PickedMoveAway: returns {text}");
            return text;
        }

        /// The Move Tool of `level` is in the hand: nothing to do when it is, else the old one goes and a new one comes. Returns what was done.
        static string EnsureTool(Player p, int level)
        {
            ItemDrop.ItemData held = MoveToolItem.HeldBy(p);
            string text = "already level " + level;
            if (held == null || held.m_quality != level)
            {
                if (held != null)
                {
                    p.UnequipItem(held, false);
                    p.GetInventory().RemoveItem(held);
                }
                text = HoldTool(level);
            }
            ModLog.Verbose($"ModTestHooks.EnsureTool(level={level}): returns {text}");
            return text;
        }

        /// One frame of the move with the tool (called by the driver). Returns what was done.
        static string ToolMoveFrame()
        {
            string text = _tmStep == ToolMoveStep.None ? "no tool move running" : ToolMoveTick(PickedObject());
            if (_tmStep == ToolMoveStep.None && ModLog.IsDue("ModTestHooks.ToolMoveFrame", 30d)) ModLog.Every("ModTestHooks.ToolMoveFrame", 30d, $"ModTestHooks.ToolMoveFrame: returns {text}");
            return text;
        }

        /// One step of the move with the tool. Returns what was done (for the log and the poll text).
        static string ToolMoveTick(GameObject go)
        {
            string text = "no tool move running";
            float since = Time.time - _tmAt;
            Player p = Player.m_localPlayer;
            if (p != null && go != null)
            {
                switch (_tmStep)
                {
                    case ToolMoveStep.Aim:
                        ToolAimAtPicked();
                        text = since >= ToolMoveSettle ? ToolMovePick(p, go) : "aiming the tool at the object";
                        break;
                    case ToolMoveStep.Away:
                        text = ToolMoveWalk(p);
                        break;
                    case ToolMoveStep.Done:
                        text = ToolMoveRetry();
                        break;
                }
            }
            if (ModLog.IsDue("ModTestHooks.ToolMoveTick", 2d)) ModLog.Every("ModTestHooks.ToolMoveTick", 2d, $"ModTestHooks.ToolMoveTick: step {_tmStep}, try {_tmTries}: returns {text}");
            return text;
        }

        /// The left click that picks the object up: it must pick THE picked object (else the tool is cancelled and the round starts again, up to 5 times).
        static string ToolMovePick(Player p, GameObject go)
        {
            string click = MoveToolController.TestClick(p);
            bool right = MoveToolController.TestPicked == go;
            string text;
            if (right)
            {
                _tmStep = ToolMoveStep.Away;
                _tmAt = Time.time;
                _tmReadyAt = 0f;
                text = "picked it up (" + ToolAimAway(_tmExtra) + ")";
            }
            else
            {
                MoveToolController.TestAction(p, "Cancel");
                _tmTries++;
                _tmAt = Time.time;
                _tmNote = "the tool picked " + (MoveToolController.TestPicked != null ? MoveToolController.TestPicked.name : "nothing") + " instead (" + click + ")";
                if (_tmTries > 5) _tmStep = ToolMoveStep.Done;
                text = _tmNote;
            }
            ModLog.Verbose($"ModTestHooks.ToolMovePick: returns {text} (picked the right object={right})");
            return text;
        }

        /// The player walks to the new spot (stands next to it); once its tiles are loaded and the ghost has followed the aim, the left click places the object.
        static string ToolMoveWalk(Player p)
        {
            string text = "waiting for the ground at the new spot";
            if (ToolAimReady())
            {
                if (_tmReadyAt <= 0f) _tmReadyAt = Time.time;
                if (Time.time - _tmReadyAt >= ToolMoveSettle)
                {
                    text = "placed it: " + MoveToolController.TestClick(p);
                    _tmStep = ToolMoveStep.Done;
                    _tmAt = Time.time;
                    _awaySentAt = Time.time;
                }
                else text = "the ghost follows the aim";
            }
            ModLog.Verbose($"ModTestHooks.ToolMoveWalk: returns {text}");
            return text;
        }

        /// A refusal because the new ground is not loaded yet starts the round again after a second (the tiles need a few frames), up to ToolMoveMaxTries rounds. Returns what was done.
        static string ToolMoveRetry()
        {
            string last = MoveNetwork.LastResult;
            bool notLoaded = last != null && last.IndexOf("not loaded", System.StringComparison.Ordinal) >= 0;
            GameObject go = PickedObject();
            bool moved = go != null && Vector3.Distance(go.transform.position, _pickedStart) > 1f;
            string text = "waiting for the answer";
            if (moved || go == null) { _tmStep = ToolMoveStep.None; text = "moved: the tool move is over"; }
            else if (notLoaded && _tmTries < ToolMoveMaxTries && Time.time - _tmAt >= 1f)
            {
                _tmTries++;
                _tmStep = ToolMoveStep.Aim;
                _tmAt = Time.time;
                text = "tried again (round " + _tmTries + "): " + last;
            }
            else if (!notLoaded && Time.time - _tmAt >= 6f) { _tmStep = ToolMoveStep.None; text = "answered, the object did not move: " + last; }
            ModLog.Verbose($"ModTestHooks.ToolMoveRetry: returns {text} (last result '{last}', not loaded={notLoaded})");
            return text;
        }
    }
}
