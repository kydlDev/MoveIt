
using KydlCore.Common;
using MoveIt.Core;
using UnityEngine;

namespace MoveIt.Features.Tool.Infrastructure
{
    /// <summary>
    /// The right hand of a player who holds the Move Tool (user 2026-12-02): the handle is gripped in the one-handed hold, the index finger lies straight along
    /// the tool towards the "trigger", the other fingers and the thumb close round the handle. No animation clip: the game's one-handed animation runs as
    /// usual and this component writes only the 20 right-hand finger muscles after it, every frame (the same way the GunPowdered musket rig does). The values
    /// are the right-hand part of that musket's hold pose (index finger at the trigger), the index finger a little straighter. Runs on every player, so
    /// other players with the mod see it too.
    /// </summary>
    internal sealed class MoveToolHand : MonoBehaviour
    {
        /// <summary>The first right-hand finger muscle (Unity HumanTrait: "Right Thumb 1 Stretched") and how many there are (thumb, index, middle, ring, little: 4 each).</summary>
        internal const int FirstFinger = 75, FingerCount = 20;

        /// <summary>Right-hand finger muscles: thumb, index, middle, ring, little (1 stretched, spread, 2 stretched, 3 stretched). Index straight, the rest closed on the handle.</summary>
        internal static readonly float[] Fingers =
        {
            0.0f, 0.0f, 0.3f, 0.3f,
            0.3f, 0.0f, 0.2f, 0.2f,
            -0.4f, 0.0f, -0.4f, -0.4f,
            -0.4f, 0.0f, -0.4f, -0.4f,
            -0.4f, 0.0f, -0.4f, -0.4f,
        };

        /// <summary>
        /// Right-arm muscles written together with the fingers (user 2026-12-02: "the hand does not grip the handle"). Measured in game: the fingers close round an axis along the
        /// knuckle line, and in the game's one-handed pose that line points forward, so the upright handle was never gripped. Pose found in the Valheim-AssetRipper Unity project (same avatar, a search over the arm muscles): upper arm down, elbow bent so the forearm points forward, knuckle line vertical, thumb up (a pistol hold).
        /// </summary>
        internal static float ArmDownUp = -0.5f, ArmFrontBack = 0f, ForearmStretch = 0f, ForearmTwist = 0f, HandDownUp = 0.5f, HandInOut = 0f;

        static int _armDuIndex = -2, _armFbIndex = -2, _stretchIndex = -2, _twistIndex = -2, _downUpIndex = -2, _inOutIndex = -2;

        static int MuscleIndex(string muscleName, ref int cache)
        {
            if (cache != -2) { var returnedAt40 = cache; if (RuleLog.IsOn()) ModLog.Every("MoveToolHand.MuscleIndex:40", 2d, $"MoveToolHand.MuscleIndex: returns {returnedAt40} (line 40)"); return returnedAt40; }
            cache = -1;
            string[] names = HumanTrait.MuscleName;
            for (int i = 0; i < names.Length; i++)
                if (names[i] == muscleName) { cache = i; break; }
            ModLog.Verbose($"MoveToolHand.MuscleIndex(muscleName={muscleName}): returns {cache} (of {names.Length} muscles)");
            return cache;
        }

        Player _player;
        Animator _animator;
        HumanPoseHandler _handler;
        HumanPose _pose;

        /// <summary>Puts the component on a player (once). Expected outcome: the player has exactly one; null when there is no player.</summary>
        internal static MoveToolHand AttachTo(Player player)
        {
            if (player == null)
            {
                ModLog.Verbose($"MoveToolHand.AttachTo: returns null because player={player}");
                return null;
            }
            MoveToolHand hand = player.GetComponent<MoveToolHand>() ?? player.gameObject.AddComponent<MoveToolHand>();
            hand._player = player;
            ModLog.Verbose($"MoveToolHand.AttachTo: component on {player.name}, returns {hand}");
            return hand;
        }

        /// <summary>The value of finger muscle <paramref name="index"/> (0..19) of the pose; 0 outside. Expected outcome: a value in -1..1.</summary>
        internal static float FingerValue(int index)
        {
            float value = index >= 0 && index < FingerCount ? Fingers[index] : 0f;
            ModLog.Verbose($"MoveToolHand.FingerValue(index={index}): returns {value}");
            return value;
        }

        bool EnsureHandler()
        {
            if (_handler != null)
            {
                ModLog.Every("MoveToolHand.EnsureHandler:have", 5d, $"MoveToolHand.EnsureHandler: returns true, the handler exists (player={_player})");
                return true;
            }
            _animator = _player != null ? _player.GetComponentInChildren<Animator>() : null;
            if (_animator == null || _animator.avatar == null || !_animator.avatar.isHuman)
            {
                ModLog.Every("MoveToolHand.EnsureHandler:none", 5d, $"MoveToolHand.EnsureHandler: returns false, no human animator (player={_player}, animator={_animator})");
                return false;
            }
            _handler = new HumanPoseHandler(_animator.avatar, _animator.transform);
            ModLog.Verbose($"MoveToolHand.EnsureHandler: returns true, pose handler made for {_player.name}");
            return true;
        }

        void LateUpdate()
        {
            if (_player == null || !MoveToolItem.IsTool(HeldItem()) || !EnsureHandler())
            {
                ModLog.Every("MoveToolHand.LateUpdate:idle", 30d, $"MoveToolHand.LateUpdate: returns, the Move Tool is not in the hand (player={_player})");
                return;
            }
            if (_player.InCutscene() || _player.InDodge())
            {
                ModLog.Every("MoveToolHand.LateUpdate:game", 5d, $"MoveToolHand.LateUpdate: returns, the game's own pose (cutscene={_player.InCutscene()}, dodge={_player.InDodge()})");
                return;
            }
            ApplyPose();
        }

        /// <summary>
        /// Writes the grip pose (arm + fingers) onto the bones now. LateUpdate calls it every frame; a lab hook calls it right before measuring, because the game's animator
        /// re-poses the arm earlier in the frame and a measurement taken between the two would see the game's pose, not the grip (2026-12-02: the same tool read 1.00 and 0.55 forward).
        /// Expected outcome: the right arm and fingers hold the pose; nothing when there is no human animator.
        /// </summary>
        internal void ApplyPose()
        {
            if (_handler == null && !EnsureHandler())
            {
                ModLog.Every("MoveToolHand.ApplyPose:none", 5d, $"MoveToolHand.ApplyPose: returns, no pose handler (player={_player})");
                return;
            }
            _handler.GetHumanPose(ref _pose);
            for (int i = 0; i < FingerCount; i++) _pose.muscles[FirstFinger + i] = Fingers[i];
            int twist = MuscleIndex("Right Forearm Twist In-Out", ref _twistIndex), downUp = MuscleIndex("Right Hand Down-Up", ref _downUpIndex), inOut = MuscleIndex("Right Hand In-Out", ref _inOutIndex);
            int armDu = MuscleIndex("Right Arm Down-Up", ref _armDuIndex), armFb = MuscleIndex("Right Arm Front-Back", ref _armFbIndex), stretch = MuscleIndex("Right Forearm Stretch", ref _stretchIndex);
            if (armDu >= 0) _pose.muscles[armDu] = ArmDownUp;
            if (armFb >= 0) _pose.muscles[armFb] = ArmFrontBack;
            if (stretch >= 0) _pose.muscles[stretch] = ForearmStretch;
            if (twist >= 0) _pose.muscles[twist] = ForearmTwist;
            if (downUp >= 0) _pose.muscles[downUp] = HandDownUp;
            if (inOut >= 0) _pose.muscles[inOut] = HandInOut;
            // SetHumanPose also puts the bone positions back to the avatar's: the hips and the shoulders keep where the game put them (the musket rig learned this)
            Transform hips = _animator.GetBoneTransform(HumanBodyBones.Hips), lShoulder = _animator.GetBoneTransform(HumanBodyBones.LeftShoulder), rShoulder = _animator.GetBoneTransform(HumanBodyBones.RightShoulder);
            Vector3 hipsPos = hips != null ? hips.localPosition : Vector3.zero, lsPos = lShoulder != null ? lShoulder.localPosition : Vector3.zero, rsPos = rShoulder != null ? rShoulder.localPosition : Vector3.zero;
            Quaternion hipsRot = hips != null ? hips.localRotation : Quaternion.identity;
            // only the fingers are written: the rest of the pose is read back as it is
            _handler.SetHumanPose(ref _pose);
            if (hips != null) { hips.localPosition = hipsPos; hips.localRotation = hipsRot; }
            if (lShoulder != null) lShoulder.localPosition = lsPos;
            if (rShoulder != null) rShoulder.localPosition = rsPos;
            ModLog.Every("movetool-hand-" + _player.GetInstanceID(), 5f, $"MoveToolHand: {_player.name} grips the Move Tool (right fingers written, index {Fingers[4]})");
        }

        ItemDrop.ItemData HeldItem() => MoveToolItem.HeldBy(_player);

        void OnDestroy() => _handler?.Dispose();
    }
}
