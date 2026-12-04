using KydlCore.Common;
using MoveIt.Bootstrap;
using MoveIt.Core;
using MoveIt.Features.Example.Infrastructure;
using MoveIt.Features.Moves.Application;
using MoveIt.Features.Moves.Infrastructure;
using MoveIt.Features.Tool.Infrastructure;
using MoveIt.Presentation.Hub.Commands;
using MoveIt.Presentation.Hub.Registration;
using UnityEngine;

namespace MoveIt.Testing.TestHooks
{
    /// <summary>DrakesTestLab hooks, part of <see cref="ModTestHooks"/>: The Move Tool in the hand: hold it, side camera, aim and grip checks, hand tuning.</summary>
    internal static partial class ModTestHooks
    {
        /// Puts a Move Tool of `level` (1-3) into the player's inventory and holds it, so the real mouse / key path can be tried (a test or Claude drives the game window).
        [TestHook("MoveIt.holdTool")]
        static string HoldTool(int level = 3)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return "no player";
            if (!MoveToolItem.Exists()) return "the Move Tool prefab does not exist";
            GameObject prefab = ObjectDB.instance != null ? ObjectDB.instance.GetItemPrefab(MoveToolItem.PrefabName) : null;
            ItemDrop drop = prefab != null ? prefab.GetComponent<ItemDrop>() : null;
            if (drop == null) return "the Move Tool is not in the ObjectDB";
            ItemDrop.ItemData item = drop.m_itemData.Clone();
            item.m_quality = level;
            item.m_dropPrefab = prefab;
            if (!p.GetInventory().AddItem(item)) return "inventory full";
            p.EquipItem(item, true);
            return "holding the Move Tool, level " + level;
        }

        /// The aim ray of a lab move starts this high above the aimed point and looks straight down: trees, rocks and walls between the player and the spot cannot stop it (reach is 20 m, the ray 25 m).
        const float AimHeight = 15f;
        static Vector3 _toolAimTo, _toolStand;
        static bool _toolStood;

        /// Puts the local player at `at` without any speed (a lab test stands where the tool's reach needs it). Expected outcome: true when there was a player.
        static bool PlacePlayer(Vector3 at)
        {
            Player p = Player.m_localPlayer;
            if (p != null)
            {
                p.transform.position = at;
                Rigidbody body = p.GetComponent<Rigidbody>();
                if (body != null) body.linearVelocity = Vector3.zero;
            }
            bool placed = p != null;
            ModLog.Verbose($"ModTestHooks.PlacePlayer({at:F1}): returns {placed}");
            return placed;
        }

        /// Moves with the tool in hand (user 2026-12-04, D-033): aims the REAL Move Tool controller at the picked object, so the next MoveIt.toolClick picks it up like a mouse click would. The aim point is the centre of the
        /// object's colliders (the ground at its origin when it has none); round 1 and 4 aim from the west, round 2 and 5 from straight above, round 3 and 6 from the east (a tree, a rock or a wall in the way gets another try).
        /// The player stands 10 m from it on the ray's side. Hold the tool first (MoveIt.holdTool).
        [TestHook("MoveIt.toolAimAtPicked")]
        static string ToolAimAtPicked()
        {
            GameObject go = PickedObject();
            if (go == null) return "nothing picked, or it is not loaded";
            Vector3 at = go.transform.position;
            float ground = ZoneSystem.instance != null ? ZoneSystem.instance.GetGroundHeight(at) : at.y;
            Vector3 centre = new Vector3(at.x, Mathf.Max(ground, at.y) + 0.3f, at.z);
            float top = centre.y;
            bool any = false;
            var box = new Bounds(centre, Vector3.zero);
            foreach (Collider c in go.GetComponentsInChildren<Collider>())
            {
                if (c == null || c.isTrigger || !c.enabled) continue;
                if (Mathf.Abs(c.bounds.center.y - centre.y) > 60f) continue;      // a dungeon entrance owns its interior far above the world: only what is near the ground counts
                if (!any) { box = c.bounds; any = true; } else box.Encapsulate(c.bounds);
            }
            if (any) { centre = box.center; top = box.max.y; }
            int round = (_tmTries - 1) % 3;
            Vector3 side = round == 1 ? Vector3.zero : round == 0 ? Vector3.left : Vector3.right;
            Vector3 stand = centre + side * 10f;
            float standGround = ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(stand) ? ZoneSystem.instance.GetGroundHeight(stand) : ground;
            Vector3 standAt = round == 1 ? new Vector3(centre.x - 10f, standGround + 2f, centre.z) : new Vector3(stand.x, standGround + 2f, stand.z);
            PlacePlayer(standAt);
            MoveToolController.ScriptedAimAt = centre;
            MoveToolController.ScriptedAimFrom = round == 1 ? new Vector3(centre.x, top + 3f, centre.z) : standAt + Vector3.up * 1.6f;
            string text = "aiming the tool at " + centre.ToString("F1") + " from " + MoveToolController.ScriptedAimFrom.Value.ToString("F1") + " (colliders " + any + ", round " + (round + 1) + ")";
            ModLog.Verbose($"ModTestHooks.ToolAimAtPicked: returns {text}");
            return text;
        }
        /// Moves with the tool in hand: chooses the new spot (the same distance as MoveIt.pickedMoveAway) and stands the player where both spots are loaded. The aim is set by MoveIt.toolAimReady once the ground at the new spot is loaded.
        [TestHook("MoveIt.toolAimAway")]
        static string ToolAimAway(double extra = 12)
        {
            GameObject go = PickedObject();
            if (go == null) return "nothing picked, or it is not loaded";
            Vector3 at = go.transform.position;
            _awayOffset = AwayOffsetFor(go, extra);
            _awayTries = 0;
            _toolStood = false;
            _toolAimTo = at + _awayOffset;
            // a player with the tool walks to the new spot (the reach is 20 m): stand 8 m west of it, above the ground, and hold there until its tiles are loaded
            _toolStand = new Vector3(_toolAimTo.x - 8f, Mathf.Max(at.y, _toolAimTo.y) + 3f, _toolAimTo.z);
            PlacePlayer(_toolStand);
            string text = "new spot " + _toolAimTo.x.ToString("0", C) + "," + _toolAimTo.z.ToString("0", C) + " (player stands at " + _toolStand.x.ToString("0", C) + "," + _toolStand.z.ToString("0", C) + ")";
            ModLog.Verbose($"ModTestHooks.ToolAimAway: returns {text}");
            return text;
        }

        /// Moves with the tool in hand: true once the ground at the new spot is loaded and the tool is aimed at it (the ghost then follows it).
        [TestHook("MoveIt.toolAimReady")]
        static bool ToolAimReady()
        {
            bool ready = ZoneSystem.instance != null && ZoneSystem.instance.IsZoneLoaded(_toolAimTo);
            if (!ready) PlacePlayer(_toolStand);
            else
            {
                MoveToolController.ScriptedAimAt = new Vector3(_toolAimTo.x, ZoneSystem.instance.GetGroundHeight(_toolAimTo), _toolAimTo.z);
                MoveToolController.ScriptedAimFrom = MoveToolController.ScriptedAimAt.Value + Vector3.up * AimHeight;
                if (!_toolStood)
                {
                    _toolStood = true;
                    var onGround = new Vector3(_toolStand.x, ZoneSystem.instance.GetGroundHeight(_toolStand) + 2f, _toolStand.z);
                    PlacePlayer(onGround);
                }
            }
            if (ModLog.IsDue("ModTestHooks.ToolAimReady", 2d)) ModLog.Every("ModTestHooks.ToolAimReady", 2d, $"ModTestHooks.ToolAimReady: returns {ready} (new spot {_toolAimTo:F0})");
            return ready;
        }

        /// The left click of the held Move Tool through the real controller: picks the aimed object, or places the ghost. Returns the tool state afterwards.
        [TestHook("MoveIt.toolClick")]
        static string ToolClick()
        {
            Player p = Player.m_localPlayer;
            if (p == null) return "no player";
            string text = MoveToolController.TestClick(p);
            ModLog.Verbose($"ModTestHooks.ToolClick: returns {text}");
            return text;
        }

        /// A key action of the held Move Tool through the real controller: Undo (Z), Reset (R), ToggleLevel (G), Cancel (right click). Returns the phase afterwards.
        [TestHook("MoveIt.toolAction")]
        static string ToolAction(string name)
        {
            Player p = Player.m_localPlayer;
            if (p == null) return "no player";
            string text = MoveToolController.TestAction(p, name);
            ModLog.Verbose($"ModTestHooks.ToolAction({name}): returns {text}");
            return text;
        }

        /// The state of the Move Tool controller: phase, ghost, picked object, requested spot, aim.
        [TestHook("MoveIt.toolState")]
        static string ToolState()
        {
            string text = MoveToolController.TestState();
            ModLog.Verbose($"ModTestHooks.ToolState: returns {text}");
            return text;
        }

        static Camera _sideCam;

        /// A second camera drawn over the game view, `distance` m from the player's right hand: from the player's "right" side, the "front" or the "top" (user 2026-12-02: check where the tool sits in the hand). "off" removes it. Returns where it stands, or why not.
        [TestHook("MoveIt.sideCam")]
        static string SideCam(string from = "right", double distance = 1.4)
        {
            Player p = Player.m_localPlayer;
            if (from == "off")
            {
                if (_sideCam != null) UnityEngine.Object.Destroy(_sideCam.gameObject);
                _sideCam = null;
                return "side camera off";
            }
            Animator anim = p != null ? p.GetComponentInChildren<Animator>() : null;
            Transform hand = anim != null ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
            Camera main = Camera.main;
            if (hand == null || main == null) return "no right hand or no main camera";
            if (_sideCam == null)
            {
                var go = new GameObject("MoveItSideCam");
                _sideCam = go.AddComponent<Camera>();
            }
            _sideCam.CopyFrom(main);
            _sideCam.depth = main.depth + 10f;
            _sideCam.clearFlags = CameraClearFlags.Skybox;
            _sideCam.fieldOfView = 40f;
            Transform body = p.transform;
            if (from == "scene")
            {
                // README picture: a little behind and to the right of the player, a bit above, looking past the player's tool at what is ahead
                Vector3 camAt = body.position - body.forward * (float)distance + body.right * 1.3f + Vector3.up * 2.1f;
                _sideCam.fieldOfView = 55f;
                _sideCam.transform.position = camAt;
                _sideCam.transform.LookAt(body.position + body.forward * 9f + Vector3.up * 1.4f);
                ModLog.Verbose($"ModTestHooks.SideCam(scene): camera at {camAt:F2}");
                return "side camera scene at " + camAt.x.ToString("0.0", C) + "," + camAt.y.ToString("0.0", C) + "," + camAt.z.ToString("0.0", C);
            }
            Vector3 dir = from == "front" ? body.forward : from == "top" ? Vector3.up : body.right;
            Vector3 pos = hand.position + dir * (float)distance;
            _sideCam.transform.position = pos;
            _sideCam.transform.LookAt(hand.position + body.forward * 0.25f, from == "top" ? body.forward : Vector3.up);
            ModLog.Verbose($"ModTestHooks.SideCam({from}): camera at {pos:F2}, hand at {hand.position:F2}");
            return "side camera " + from + " at " + pos.x.ToString("0.0", C) + "," + pos.y.ToString("0.0", C) + "," + pos.z.ToString("0.0", C);
        }

        static Vector3 PartCenter(Transform root, string partName)
        {
            // the centre of the part's mesh in world space from its transform (Renderer.bounds is only refreshed when the frame is drawn, so it lags a pose written this frame)
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name != partName) continue;
                MeshFilter filter = r.GetComponent<MeshFilter>();
                return filter != null && filter.sharedMesh != null ? r.transform.TransformPoint(filter.sharedMesh.bounds.center) : r.bounds.center;
            }
            ModLog.Verbose($"ModTestHooks.PartCenter: returns zero, no part '{partName}' under {root.name}");
            return Vector3.zero;
        }

        static Vector3 BonePos(Animator anim, HumanBodyBones bone)
        {
            Transform t = anim.GetBoneTransform(bone);
            if (t == null) ModLog.Verbose($"ModTestHooks.BonePos: returns zero, no bone {bone}");
            return t != null ? t.position : Vector3.zero;
        }

        /// A point's offset from `from`, in the player's frame (metres).
        static string Rel(Transform body, Vector3 from, Vector3 point)
        {
            Vector3 d = point - from;
            string text = $"fwd {Vector3.Dot(d, body.forward):0.000} right {Vector3.Dot(d, body.right):0.000} up {Vector3.Dot(d, body.up):0.000}";
            if (RuleLog.IsOn()) ModLog.Every("ModTestHooks.Rel", 2d, $"ModTestHooks.Rel(from={from:F3}, point={point:F3}): returns {text}");
            return text;
        }

        static string InBody(Transform body, Vector3 worldDir)
        {
            string text = $"fwd {Vector3.Dot(worldDir, body.forward):0.00} right {Vector3.Dot(worldDir, body.right):0.00} up {Vector3.Dot(worldDir, body.up):0.00}";
            if (RuleLog.IsOn()) ModLog.Every("ModTestHooks.InBody", 2d, $"ModTestHooks.InBody(worldDir={worldDir:F2}): returns {text}");
            return text;
        }

        /// Where the held Move Tool points, measured in the player's own frame (user 2026-12-02: its front beam must point forward, where the player looks).
        /// beam = from the pommel to the glowing muzzle (the model's long axis), top = from the grip to the vent plate; attachX/Y/Z are the axes of the hand's "attach" node.
        /// Also gives the local rotation of the visual under "attach" and the one that would put beam forward with top up. Returns why not when the tool is not held.
        [TestHook("MoveIt.toolAim")]
        static string ToolAim()
        {
            Player p = Player.m_localPlayer;
            Transform visual = null;
            if (p != null)
                foreach (Transform t in p.GetComponentsInChildren<Transform>(true))
                    if (t.name == "MoveItToolVisual") { visual = t; break; }
            if (visual == null) { ModLog.Verbose($"ModTestHooks.ToolAim: returns 'no tool visual', player={p}"); return "no tool visual in the hand"; }
            MoveToolHand.AttachTo(p).ApplyPose();
            Transform body = p.transform;
            // beam: from the stock's rear cap to the glowing muzzle (both at the barrel's height, so no grip tilt in it); top: across the beam and the sideways axis, on the side of the vent plate
            Vector3 beam = (PartCenter(visual, "head_core_glow") - PartCenter(visual, "stock_cap_bronze")).normalized;
            Vector3 side = (PartCenter(visual, "plate_bronze_r") - PartCenter(visual, "plate_bronze_l")).normalized;
            Vector3 top = Vector3.Cross(beam, side).normalized;
            if (Vector3.Dot(top, PartCenter(visual, "vent_tin") - PartCenter(visual, "grip_leather")) < 0f) top = -top;
            Transform attach = visual.parent;
            Quaternion delta = Quaternion.LookRotation(body.forward, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(beam, top));
            Quaternion wanted = Quaternion.Inverse(attach.rotation) * (delta * visual.rotation);
            Vector3 beamLocal = visual.InverseTransformDirection(beam);
            Vector3 topLocal = visual.InverseTransformDirection(top);
            string text = $"beam [{InBody(body, beam)}] top [{InBody(body, top)}] beamInModel {beamLocal:F2} topInModel {topLocal:F2} attachX [{InBody(body, attach.right)}] attachY [{InBody(body, attach.up)}] attachZ [{InBody(body, attach.forward)}] visualLocal {visual.localEulerAngles:F1} wantedLocal {wanted.eulerAngles:F1}";
            // the grip against the right hand's fingers (user 2026-12-02: "the hand does not grip the handle"): the fingers close round an axis parallel to the knuckle line
            // (index to little finger), so the handle's axis (the model's top) must lie along it and the grip's centre must sit inside the curled fingers
            Animator anim = p.GetComponentInChildren<Animator>();
            Vector3 grip = PartCenter(visual, "grip_leather");
            Vector3 gripAxis = top;
            string fingers = "no animator";
            if (anim != null)
            {
                Vector3 indexProx = BonePos(anim, HumanBodyBones.RightIndexProximal), littleProx = BonePos(anim, HumanBodyBones.RightLittleProximal);
                Vector3 middleProx = BonePos(anim, HumanBodyBones.RightMiddleProximal), middleDist = BonePos(anim, HumanBodyBones.RightMiddleDistal);
                Vector3 thumbDist = BonePos(anim, HumanBodyBones.RightThumbDistal), palm = BonePos(anim, HumanBodyBones.RightHand);
                Vector3 knuckle = (littleProx - indexProx).normalized;
                fingers = $"knuckleLine [{InBody(body, knuckle)}] gripAxis.knuckle {Vector3.Dot(gripAxis, knuckle):0.00} gripFrom: palm [{Rel(body, grip, palm)}] indexProx [{Rel(body, grip, indexProx)}] middleProx [{Rel(body, grip, middleProx)}] middleDist [{Rel(body, grip, middleDist)}] littleProx [{Rel(body, grip, littleProx)}] thumbDist [{Rel(body, grip, thumbDist)}]";
            }
            text += " | " + fingers;
            ModLog.Verbose($"ModTestHooks.ToolAim: returns {text}");
            return text;
        }

        /// Sets the right-arm muscles the Move Tool hand writes (forearm twist, hand down-up, hand in-out, each -1..1; 9 = leave the game's value). Used to find the grip pose; the values worth keeping go into MoveToolHand.
        [TestHook("MoveIt.handTune")]
        static string HandTune(double twist = 9d, double downUp = 9d, double inOut = 9d, double armDownUp = 9d, double armFrontBack = 9d, double stretch = 9d)
        {
            if (twist <= 2d) MoveToolHand.ForearmTwist = (float)twist;
            if (downUp <= 2d) MoveToolHand.HandDownUp = (float)downUp;
            if (inOut <= 2d) MoveToolHand.HandInOut = (float)inOut;
            if (armDownUp <= 2d) MoveToolHand.ArmDownUp = (float)armDownUp;
            if (armFrontBack <= 2d) MoveToolHand.ArmFrontBack = (float)armFrontBack;
            if (stretch <= 2d) MoveToolHand.ForearmStretch = (float)stretch;
            string text = $"hand tune: armDownUp {MoveToolHand.ArmDownUp}, armFrontBack {MoveToolHand.ArmFrontBack}, stretch {MoveToolHand.ForearmStretch}, twist {MoveToolHand.ForearmTwist}, downUp {MoveToolHand.HandDownUp}, inOut {MoveToolHand.HandInOut}";
            ModLog.Verbose($"ModTestHooks.HandTune(twist={twist}, downUp={downUp}, inOut={inOut}, armDownUp={armDownUp}, armFrontBack={armFrontBack}, stretch={stretch}): returns {text}");
            return text;
        }

        /// True when the held Move Tool's front beam points within about 15 degrees of where the player looks (forward dot above 0.96) and its top points up (above 0.8). False (with the measured values in the log) otherwise or when no tool is held.
        [TestHook("MoveIt.toolAimOk")]
        static bool ToolAimOk()
        {
            Player p = Player.m_localPlayer;
            Transform visual = null;
            if (p != null)
                foreach (Transform t in p.GetComponentsInChildren<Transform>(true))
                    if (t.name == "MoveItToolVisual") { visual = t; break; }
            if (visual == null) { ModLog.Verbose($"ModTestHooks.ToolAimOk: returns false, no tool visual, player={p}"); return false; }
            MoveToolHand.AttachTo(p).ApplyPose();
            Vector3 beam = (PartCenter(visual, "head_core_glow") - PartCenter(visual, "stock_cap_bronze")).normalized;
            Vector3 side = (PartCenter(visual, "plate_bronze_r") - PartCenter(visual, "plate_bronze_l")).normalized;
            Vector3 top = Vector3.Cross(beam, side).normalized;
            if (Vector3.Dot(top, PartCenter(visual, "vent_tin") - PartCenter(visual, "grip_leather")) < 0f) top = -top;
            float forward = Vector3.Dot(beam, p.transform.forward);
            float up = Vector3.Dot(top, Vector3.up);
            bool ok = forward > 0.96f && up > 0.8f;
            ModLog.Verbose($"ModTestHooks.ToolAimOk: returns {ok}, beam forward {forward:0.00} (needs above 0.96), top up {up:0.00} (needs above 0.8)");
            return ok;
        }

        /// The Move Tool item exists in the game (clone made, recipe registered).
        [TestHook("MoveIt.toolExists")]
        static bool ToolExists() { return MoveToolItem.Exists(); }
    }
}
