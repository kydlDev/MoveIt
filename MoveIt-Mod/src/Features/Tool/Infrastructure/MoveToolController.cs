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
    /// The level-ground choice travels with the move (the server does the ground work); a spot with another solid object in it turns the ghost red; the
    /// original spot is asked from the server's history.
    /// </summary>
    internal static class MoveToolController
    {
        static readonly ToolSession Session = new ToolSession(true);
        static readonly ToolVisuals Visuals = new ToolVisuals();
        static readonly Collider[] Hits = new Collider[32];
        static Bounds _localBox;
        static bool _originalFromServer;
        static GameObject _picked;
        static ZDOID _zdoid;
        static Pose _requested, _original;
        static int _mask;

        /// <summary>Test seam (D-033): while set, the aim ray goes from the camera to this point instead of along the camera's view, so a test aims the REAL tool without a mouse. Null in play.</summary>
        internal static Vector3? ScriptedAimAt;

        /// <summary>Test seam (D-033): the object the tool has picked up (null when none).</summary>
        internal static GameObject TestPicked => _picked;

        /// <summary>Test seam (D-033): with ScriptedAimAt, where the aim ray starts (the player's eye) instead of the camera, which follows a teleported player late. Null in play.</summary>
        internal static Vector3? ScriptedAimFrom;

        /// <summary>Test seam (D-033): the left click of the tool, through the same code as the mouse (pick when nothing is held, place when the ghost follows). Expected outcome: a text with the phase and the picked object afterwards.</summary>
        internal static string TestClick(Player player)
        {
            bool ghostBefore = Session.HasGhost;
            OnLeftClick(player);
            string text = $"click done: ghost before={ghostBefore}, phase now {Session.Phase}, picked={(_picked != null ? _picked.name : "<none>")}";
            ModLog.Verbose($"MoveToolController.TestClick: returns {text}");
            return text;
        }

        /// <summary>Test seam (D-033): a key action of the tool (Undo = Z, Reset = R, ToggleLevel = G, Cancel = right click, Nudge, Rotate), through the same code as the key. Expected outcome: a text with the phase afterwards, or why not.</summary>
        internal static string TestAction(Player player, string action)
        {
            bool known = System.Enum.TryParse(action, true, out ToolAction parsed);
            if (known) Do(player, parsed);
            string text = known ? $"action {parsed} done, phase now {Session.Phase}, last result {MoveNetwork.LastResult}" : $"unknown action '{action}'";
            ModLog.Verbose($"MoveToolController.TestAction: returns {text}");
            return text;
        }

        /// <summary>Test seam (D-033): what the tool state is now (phase, ghost, picked object, requested spot). Expected outcome: one line of text.</summary>
        internal static string TestState()
        {
            string text = $"phase {Session.Phase}, ghost={Session.HasGhost}, picked={(_picked != null ? _picked.name : "<none>")}, requested={PoseConvert.Position(_requested):F1}, aim={(ScriptedAimAt.HasValue ? ScriptedAimAt.Value.ToString("F1") : "camera")} from {(ScriptedAimFrom.HasValue ? ScriptedAimFrom.Value.ToString("F1") : "camera")}, camera at {(GameCamera.instance != null ? GameCamera.instance.transform.position.ToString("F1") : "none")}, level ground={Session.LevelGround}";
            ModLog.Verbose($"MoveToolController.TestState: returns {text}");
            return text;
        }

        /// <summary>One frame with the tool in hand. Expected outcome: true when the frame was handled (vanilla placement must not run).</summary>
        internal static bool Update(Player player, bool takeInput)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Update", 2d, $"MoveToolController.Update(player={player}, takeInput={takeInput})");
            if (player == null || !ModSettings.On) { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Update:35", 2d, $"MoveToolController.Update: returns false (line 35) - inputs (player={player}, takeInput={takeInput})"); return false; }
            if (takeInput) HandleInput(player);
            if (Session.HasGhost) UpdateGhost(player);
            { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Update:38", 2d, $"MoveToolController.Update: returns true (line 38) - inputs (player={player}, takeInput={takeInput})"); return true; }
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
            if (Session.HasGhost) { Do(player, ToolAction.Place); { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.OnLeftClick:75", 2d, $"MoveToolController.OnLeftClick: returns (line 75) - inputs (player={player})"); return; } }
            GameObject target = AimedMovable();
            if (target == null) { Say(player, "Aim at a building piece, a tree, a rock or a world location to pick it up."); { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.OnLeftClick:77", 2d, $"MoveToolController.OnLeftClick: returns (line 77) - inputs (player={player})"); return; } }
            ZNetView view = target.GetComponent<ZNetView>();
            ZDO zdo = view != null ? view.GetZDO() : null;
            if (zdo == null) { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.OnLeftClick:80", 2d, $"MoveToolController.OnLeftClick: returns (line 80) - inputs (player={player})"); return; }
            _picked = target;
            _zdoid = zdo.m_uid;
            Pose now = PoseConvert.From(target.transform.position, target.transform.rotation);
            _original = now;                   // until the server answers with the history's original (D-009)
            _originalFromServer = false;
            _localBox = LocalColliderBox(target);
            MoveNetwork.QueryOriginal(_zdoid);
            _requested = now;
            Do(player, ToolAction.Pick);
        }

        static void Nudge(Player player, KeyCode key, NudgeDirection dir)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Nudge", 2d, $"MoveToolController.Nudge(player={player}, key={key}, dir={dir})");
            if (!Session.HasGhost || !Input.GetKeyDown(key)) { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Nudge:95", 2d, $"MoveToolController.Nudge: returns (line 95) - inputs (player={player}, key={key}, dir={dir})"); return; }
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
            bool sent = MoveNetwork.Send(op, _zdoid, level, _requested, Session.LevelGround);
            ModLog.Verbose("MoveToolController: " + op + " sent=" + sent + " level=" + level + " last result=" + MoveNetwork.LastResult);
            Say(player, sent ? op + " sent" : op + " not sent: " + MoveNetwork.LastResult);
        }

        static int ToolLevel(Player player)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.ToolLevel", 2d, $"MoveToolController.ToolLevel(player={player})");
            ItemDrop.ItemData item = MoveToolItem.HeldBy(player) ?? player.GetCurrentWeapon();
            { var returnedAt137 = item != null ? Mathf.Max(1, item.m_quality) : 1; if (RuleLog.IsOn()) ModLog.Every("MoveToolController.ToolLevel:137", 2d, $"MoveToolController.ToolLevel: returns {returnedAt137} (line 137)"); return returnedAt137; }
        }

        static void UpdateGhost(Player player)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.UpdateGhost", 2d, $"MoveToolController.UpdateGhost(player={player})");
            if (Session.Phase == ToolPhase.Following && TryAimPoint(out Vector3 point))
                _requested = _requested.WithPosition(point.x, point.y, point.z);
            if (!_originalFromServer && MoveNetwork.TryOriginal(_zdoid, out Pose fromServer))
            {
                _original = fromServer;
                _originalFromServer = true;
                Visuals.SetOriginal(fromServer);
            }
            bool hasTarget = _picked != null;
            float dist = Vector3.Distance(player.transform.position, PoseConvert.Position(_requested));
            PlacementVerdict verdict = PlacementRules.Check(new PlacementFacts(true, hasTarget, _requested, dist, IsBlocked(_requested)), ModSettings.MaxReach.Value);
            Visuals.Show(_requested, verdict);
        }

        static int _blockMask;
        static int BlockMask => _blockMask != 0 ? _blockMask : (_blockMask = LayerMask.GetMask("piece", "static_solid", "vehicle", "character"));

        /// <summary>The picked object's collider box in its own space (centre + size), used to test a requested spot for overlaps.</summary>
        static Bounds LocalColliderBox(GameObject go)
        {
            Collider[] cs = go.GetComponentsInChildren<Collider>();
            bool first = true;
            var box = new Bounds(Vector3.zero, Vector3.one);
            foreach (Collider c in cs)
            {
                if (c.isTrigger) continue;
                Bounds w = c.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = w.center + Vector3.Scale(w.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                    Vector3 local = go.transform.InverseTransformPoint(corner);
                    if (first) { box = new Bounds(local, Vector3.zero); first = false; } else box.Encapsulate(local);
                }
            }
            ModLog.Verbose($"MoveToolController.LocalColliderBox({go.name}): colliders={cs.Length}, box={box}");
            return box;
        }

        /// <summary>True when another solid object stands in the requested spot (the ghost turns red). The picked object itself and the terrain do not count.</summary>
        static bool IsBlocked(Pose requested)
        {
            if (_picked == null || _localBox.size == Vector3.zero) { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.IsBlocked:none", 2d, $"MoveToolController.IsBlocked: no box (picked={_picked != null}) so not blocked"); return false; }
            Quaternion rot = PoseConvert.Rotation(requested);
            Vector3 centre = PoseConvert.Position(requested) + rot * _localBox.center;
            Vector3 half = _localBox.extents - new Vector3(0.12f, 0.12f, 0.12f);      // touching neighbours (snapped walls) are not an overlap
            if (half.x <= 0f || half.y <= 0f || half.z <= 0f) { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.IsBlocked:thin", 2d, $"MoveToolController.IsBlocked: box too thin to test (half={half})"); return false; }
            int n = Physics.OverlapBoxNonAlloc(centre, half, Hits, rot, BlockMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < n; i++)
            {
                if (Hits[i] == null || Hits[i].transform.IsChildOf(_picked.transform)) continue;
                if (RuleLog.IsOn()) ModLog.Every("MoveToolController.IsBlocked:hit", 2d, $"MoveToolController.IsBlocked: {Hits[i].name} stands in the spot (centre={centre})");
                return true;
            }
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.IsBlocked:free", 2d, $"MoveToolController.IsBlocked: free (centre={centre}, overlaps={n})");
            return false;
        }

        static int Mask => _mask != 0 ? _mask : (_mask = LayerMask.GetMask("Default", "static_solid", "Default_small", "piece", "piece_nonsolid", "terrain", "vehicle"));

        static bool Cast(out RaycastHit hit)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Cast", 2d, $"MoveToolController.Cast(reach={ModSettings.MaxReach.Value})");
            hit = default;
            Camera cam = GameCamera.instance != null ? GameCamera.instance.GetComponent<Camera>() : null;
            if (cam == null) { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Cast:207", 2d, $"MoveToolController.Cast: returns false because there is no camera (GameCamera.instance missing={GameCamera.instance == null}) (line 207)"); return false; }
            Vector3 origin = ScriptedAimAt.HasValue && ScriptedAimFrom.HasValue ? ScriptedAimFrom.Value : cam.transform.position;
            Vector3 direction = ScriptedAimAt.HasValue ? (ScriptedAimAt.Value - origin).normalized : cam.transform.forward;
            { var returnedAt208 = Physics.Raycast(origin, direction, out hit, ModSettings.MaxReach.Value + 5f, Mask); if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Cast:208", 2d, $"MoveToolController.Cast: returns {returnedAt208} (line 208)"); return returnedAt208; }
        }

        /// <summary>What the player aims at, as the object to move: a player's own piece; else the whole world location the spot belongs to (its proxy); else a piece, tree, rock or pickable.</summary>
        static GameObject AimedMovable()
        {
            if (!Cast(out RaycastHit aim)) { if (RuleLog.IsOn()) ModLog.Every("MoveToolController.AimedMovable:nohit", 2d, $"MoveToolController.AimedMovable: nothing in reach ({ModSettings.MaxReach.Value} m), returns null"); return null; }
            Piece piece = aim.collider.GetComponentInParent<Piece>();
            ZNetView pieceView = piece != null ? piece.GetComponent<ZNetView>() : null;
            bool playersOwn = pieceView != null && pieceView.GetZDO() != null && pieceView.GetZDO().GetLong(ZDOVars.s_creator, 0L) != 0L;
            if (playersOwn) { var returnedAt218 = piece.gameObject; if (RuleLog.IsOn()) ModLog.Every("MoveToolController.AimedMovable:218", 2d, $"MoveToolController.AimedMovable: returns {returnedAt218} (line 218)"); return returnedAt218; }
            Location loc = aim.collider.GetComponentInParent<Location>() ?? Location.GetLocation(aim.point, false);
            LocationProxy proxy = loc != null ? loc.GetComponentInParent<LocationProxy>() : aim.collider.GetComponentInParent<LocationProxy>();
            if (proxy != null) { var returnedAt221 = proxy.gameObject; if (RuleLog.IsOn()) ModLog.Every("MoveToolController.AimedMovable:221", 2d, $"MoveToolController.AimedMovable: returns {returnedAt221} (line 221)"); return returnedAt221; }
            if (piece != null) { var returnedAt222 = piece.gameObject; if (RuleLog.IsOn()) ModLog.Every("MoveToolController.AimedMovable:222", 2d, $"MoveToolController.AimedMovable: returns {returnedAt222} (line 222)"); return returnedAt222; }
            ZNetView view = aim.collider.GetComponentInParent<ZNetView>();
            GameObject found = view != null && view.GetZDO() != null && (view.GetComponent<TreeBase>() != null || view.GetComponent<TreeLog>() != null || view.GetComponent<Pickable>() != null
                || view.GetComponent<Destructible>() != null || view.GetComponent<MineRock>() != null || view.GetComponent<MineRock5>() != null) ? view.gameObject : null;
            ModLog.Verbose($"MoveToolController.AimedMovable: hit {aim.collider.name}, location={(loc != null ? loc.name : "<none>")}, proxy={proxy != null}, found={(found != null ? found.name : "<none>")}");
            return found;
        }

        static bool TryAimPoint(out Vector3 point)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.TryAimPoint", 2d, $"MoveToolController.TryAimPoint(phase={Session.Phase})");
            bool ok = Cast(out RaycastHit hit);
            point = ok ? hit.point : default;
            { var returnedAt235 = ok; if (RuleLog.IsOn()) ModLog.Every("MoveToolController.TryAimPoint:235", 2d, $"MoveToolController.TryAimPoint: returns {returnedAt235} (line 235)"); return returnedAt235; }
        }

        static void Say(Player player, string text)
        {
            if (RuleLog.IsOn()) ModLog.Every("MoveToolController.Say", 2d, $"MoveToolController.Say(player={player}, text={text})");
            if (player != null) player.Message(MessageHud.MessageType.Center, text);
        }
    }
}
