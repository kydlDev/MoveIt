using System.Collections.Generic;
using KydlCore.Common;
using MoveIt.Configuration;
using MoveIt.Features.Moves.Application;
using MoveIt.Features.Moves.Domain;
using MoveIt.Features.Moves.Infrastructure;
using UnityEngine;
using Pose = MoveIt.Features.Moves.Domain.Pose;
using MoveIt.Core;

namespace MoveIt.Features.Tool.Infrastructure
{
    /// <summary>
    /// The Move Tool in play (D-026): called every frame while the tool is the held item. Maps keys to <see cref="ToolAction"/>s, runs the pure
    /// <see cref="ToolSession"/>, aims at pieces, shows the ghost and sends the move / undo / reset through <see cref="MoveNetwork"/>.
    /// Known gaps, tracked in PLAN: the level-ground choice is shown but not yet sent with the move; "blocked" spots are not detected yet.
    /// </summary>
    internal static class MoveToolController
    {
        static readonly ToolSession Session = new ToolSession(true);
        static readonly ToolVisuals Visuals = new ToolVisuals();
        static readonly Dictionary<ZDOID, Pose> Originals = new Dictionary<ZDOID, Pose>();
        static GameObject _picked;
        static ZDOID _zdoid;
        static Pose _requested, _original;
        static int _mask;

        /// <summary>One frame with the tool in hand. Expected outcome: true when the frame was handled (vanilla placement must not run).</summary>
        internal static bool Update(Player player, bool takeInput)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Update", 2d, $"MoveToolController.Update(player={player}, takeInput={takeInput})");
            if (player == null || !ModSettings.On) { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Update:32", 2d, $"MoveToolController.Update: returns false (line 32) - inputs (player={player}, takeInput={takeInput})"); return false; }
            if (takeInput) HandleInput(player);
            if (Session.HasGhost) UpdateGhost(player);
            { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Update:35", 2d, $"MoveToolController.Update: returns true (line 35) - inputs (player={player}, takeInput={takeInput})"); return true; }
        }

        /// <summary>The tool left the hand: ghost and outline go away and the session starts over.</summary>
        internal static void Dropped()
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Dropped", 2d, $"MoveToolController.Dropped(phase={Session.Phase}, picked={_picked != null})");
            Visuals.End();
            _picked = null;
            for (int i = 0; i < 2 && Session.Phase != ToolPhase.Idle; i++) Session.Apply(ToolAction.Cancel);
        }

        static void HandleInput(Player player)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.HandleInput", 2d, $"MoveToolController.HandleInput(player={player})");
            if (Input.GetMouseButtonDown(0)) OnLeftClick(player);
            if (Input.GetMouseButtonDown(1)) Do(player, ToolAction.Cancel);
            float wheel = Input.mouseScrollDelta.y;
            if (wheel != 0f && Session.HasGhost)
            {
                Do(player, ToolAction.Rotate);
                _requested = NudgeRules.RotateYaw(_requested, Mathf.Sign(wheel) * ModSettings.RotateStepDegrees.Value);
            }
            Nudge(player, ModSettings.NudgeForwardKey.Value, NudgeDirection.Forward);
            Nudge(player, ModSettings.NudgeBackKey.Value, NudgeDirection.Back);
            Nudge(player, ModSettings.NudgeLeftKey.Value, NudgeDirection.Left);
            Nudge(player, ModSettings.NudgeRightKey.Value, NudgeDirection.Right);
            Nudge(player, ModSettings.NudgeUpKey.Value, NudgeDirection.Up);
            Nudge(player, ModSettings.NudgeDownKey.Value, NudgeDirection.Down);
            if (Input.GetKeyDown(ModSettings.UndoKey.Value)) Do(player, ToolAction.Undo);
            if (Input.GetKeyDown(ModSettings.ResetKey.Value)) Do(player, ToolAction.Reset);
            if (Input.GetKeyDown(ModSettings.LevelGroundKey.Value)) Do(player, ToolAction.ToggleLevel);
        }

        static void OnLeftClick(Player player)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.OnLeftClick", 2d, $"MoveToolController.OnLeftClick(player={player})");
            if (Session.HasGhost) { Do(player, ToolAction.Place); { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.OnLeftClick:72", 2d, $"MoveToolController.OnLeftClick: returns (line 72) - inputs (player={player})"); return; } }
            Piece piece = AimedPiece();
            if (piece == null) { Say(player, "Aim at a building piece to pick it up."); { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.OnLeftClick:74", 2d, $"MoveToolController.OnLeftClick: returns (line 74) - inputs (player={player})"); return; } }
            ZNetView view = piece.GetComponent<ZNetView>();
            ZDO zdo = view != null ? view.GetZDO() : null;
            if (zdo == null) { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.OnLeftClick:77", 2d, $"MoveToolController.OnLeftClick: returns (line 77) - inputs (player={player})"); return; }
            _picked = piece.gameObject;
            _zdoid = zdo.m_uid;
            Pose now = PoseConvert.From(piece.transform.position, piece.transform.rotation);
            if (!Originals.TryGetValue(_zdoid, out _original)) { _original = now; Originals[_zdoid] = now; }
            _requested = now;
            Do(player, ToolAction.Pick);
        }

        static void Nudge(Player player, KeyCode key, NudgeDirection dir)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Nudge", 2d, $"MoveToolController.Nudge(player={player}, key={key}, dir={dir})");
            if (!Session.HasGhost || !Input.GetKeyDown(key)) { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Nudge:89", 2d, $"MoveToolController.Nudge: returns (line 89) - inputs (player={player}, key={key}, dir={dir})"); return; }
            float yaw = GameCamera.instance != null ? GameCamera.instance.transform.eulerAngles.y : 0f;
            _requested = NudgeRules.Nudge(_requested, dir, ModSettings.NudgeStep.Value, yaw);
            Do(player, ToolAction.Nudge);
        }

        static void Do(Player player, ToolAction action)
        {
            ToolEffect effect = Session.Apply(action);
            switch (effect)
            {
                case ToolEffect.Selected:
                    Visuals.Begin(_picked, _original);
                    Say(player, "Move Tool: click = place, right click = cancel, wheel = rotate, arrows / PgUp / PgDn = nudge, G = level ground (" + (Session.LevelGround ? "on" : "off") + ")");
                    break;
                case ToolEffect.SendMove:
                    Visuals.HideGhost();
                    SendAndReport(player, MoveOp.Move);
                    break;
                case ToolEffect.Deselected:
                    Visuals.End();
                    _picked = null;
                    break;
                case ToolEffect.SendUndo: SendAndReport(player, MoveOp.Undo); break;
                case ToolEffect.SendReset: SendAndReport(player, MoveOp.Reset); break;
                case ToolEffect.LevelToggled: Say(player, "Level ground: " + (Session.LevelGround ? "on" : "off")); break;
            }
            ModLog.Verbose("MoveToolController.Do: " + action + " -> " + effect + ", phase " + Session.Phase);
        }

        static void SendAndReport(Player player, MoveOp op)
        {
            int level = ToolLevel(player);
            bool sent = MoveNetwork.Send(op, _zdoid, level, _requested);
            ModLog.Verbose("MoveToolController: " + op + " sent=" + sent + " level=" + level + " last result=" + MoveNetwork.LastResult);
            Say(player, sent ? op + " sent" : op + " not sent: " + MoveNetwork.LastResult);
        }

        static int ToolLevel(Player player)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.ToolLevel", 2d, $"MoveToolController.ToolLevel(player={player})");
            ItemDrop.ItemData item = player.GetCurrentWeapon();
            { var returnedAt131 = item != null ? Mathf.Max(1, item.m_quality) : 1; if (RuleLog.IsOn()) ModLog.Every("MoveToolController.ToolLevel:131", 2d, $"MoveToolController.ToolLevel: returns {returnedAt131} (line 131)"); return returnedAt131; }
        }

        static void UpdateGhost(Player player)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.UpdateGhost", 2d, $"MoveToolController.UpdateGhost(player={player})");
            if (Session.Phase == ToolPhase.Following && TryAimPoint(out Vector3 point))
                _requested = _requested.WithPosition(point.x, point.y, point.z);
            bool hasTarget = _picked != null;
            float dist = Vector3.Distance(player.transform.position, PoseConvert.Position(_requested));
            PlacementVerdict verdict = PlacementRules.Check(new PlacementFacts(true, hasTarget, _requested, dist, false), ModSettings.MaxReach.Value);
            Visuals.Show(_requested, verdict);
        }

        static int Mask => _mask != 0 ? _mask : (_mask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "piece_nonsolid", "terrain", "vehicle"));

        static bool Cast(out RaycastHit hit)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Cast", 2d, $"MoveToolController.Cast(reach={ModSettings.MaxReach.Value})");
            hit = default;
            Camera cam = GameCamera.instance != null ? GameCamera.instance.GetComponent<Camera>() : null;
            if (cam == null) { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Cast:152", 2d, $"MoveToolController.Cast: returns false because there is no camera (GameCamera.instance missing={GameCamera.instance == null}) (line 152)"); return false; }
            { var returnedAt153 = Physics.Raycast(cam.transform.position, cam.transform.forward, out hit, ModSettings.MaxReach.Value + 5f, Mask); if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Cast:153", 2d, $"MoveToolController.Cast: returns {returnedAt153} (line 153)"); return returnedAt153; }
        }

        static Piece AimedPiece() => Cast(out RaycastHit hit) ? hit.collider.GetComponentInParent<Piece>() : null;

        static bool TryAimPoint(out Vector3 point)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.TryAimPoint", 2d, $"MoveToolController.TryAimPoint(phase={Session.Phase})");
            bool ok = Cast(out RaycastHit hit);
            point = ok ? hit.point : default;
            { var returnedAt163 = ok; if (RuleLog.IsOn()) ModLog.Every("MoveToolController.TryAimPoint:163", 2d, $"MoveToolController.TryAimPoint: returns {returnedAt163} (line 163)"); return returnedAt163; }
        }

        static void Say(Player player, string text)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Say", 2d, $"MoveToolController.Say(player={player}, text={text})");
            if (player != null) player.Message(MessageHud.MessageType.Center, text);
        }
    }
}
