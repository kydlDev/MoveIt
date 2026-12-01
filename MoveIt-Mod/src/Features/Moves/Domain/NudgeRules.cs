using System;
using MoveIt.Core;

namespace MoveIt.Features.Moves.Domain
{
    /// <summary>The direction of one key nudge (D-006 / D-026: arrow keys move on the ground plane, Page Up / Down change the height).</summary>
    public enum NudgeDirection { Forward, Back, Left, Right, Up, Down }

    /// <summary>
    /// D-006: fine positioning of the selected object with keys. Forward / back / left / right follow the camera's heading on the ground plane (so
    /// "forward" is always away from the player), up / down change the height; the step is a distance in metres. Rotation turns around the vertical axis.
    /// </summary>
    internal static class NudgeRules
    {
        internal const float MinStep = 0.01f, MaxStep = 5f;

        /// <summary>
        /// The pose after one nudge. <paramref name="cameraYawDegrees"/> = the camera's heading (0 = world +Z, 90 = world +X, like Unity's euler y).
        /// The step is clamped into [MinStep, MaxStep] metres; the rotation is kept.
        /// </summary>
        internal static Pose Nudge(Pose current, NudgeDirection direction, float stepMetres, float cameraYawDegrees)
        {
            float step = Math.Max(MinStep, Math.Min(MaxStep, float.IsNaN(stepMetres) ? MinStep : stepMetres));
            double yaw = cameraYawDegrees * Math.PI / 180.0;
            float fx = (float)Math.Sin(yaw), fz = (float)Math.Cos(yaw);       // forward on the ground plane
            float rx = fz, rz = -fx;                                          // right = forward turned 90 degrees clockwise
            float dx = 0f, dy = 0f, dz = 0f;
            switch (direction)
            {
                case NudgeDirection.Forward: dx = fx * step; dz = fz * step; break;
                case NudgeDirection.Back: dx = -fx * step; dz = -fz * step; break;
                case NudgeDirection.Right: dx = rx * step; dz = rz * step; break;
                case NudgeDirection.Left: dx = -rx * step; dz = -rz * step; break;
                case NudgeDirection.Up: dy = step; break;
                default: dy = -step; break;                                    // Down
            }
            Pose result = current.WithPosition(current.X + dx, current.Y + dy, current.Z + dz);
            if (RuleLog.IsOn()) RuleLog.Verbose($"NudgeRules.Nudge(from={current}, dir={direction}, step={step:0.###}m, camYaw={cameraYawDegrees:0.#}deg): returns {result}");
            return result;
        }

        /// <summary>The pose turned by <paramref name="degrees"/> around the vertical axis (positive = clockwise seen from above, like Unity's yaw).</summary>
        internal static Pose RotateYaw(Pose current, float degrees)
        {
            double half = degrees * Math.PI / 360.0;
            float sy = (float)Math.Sin(half), cy = (float)Math.Cos(half);
            // q' = qYaw * q, with qYaw = (0, sy, 0, cy)
            float qx = cy * current.Qx + sy * current.Qz;
            float qy = cy * current.Qy + sy * current.Qw;
            float qz = cy * current.Qz - sy * current.Qx;
            float qw = cy * current.Qw - sy * current.Qy;
            Pose result = new Pose(current.X, current.Y, current.Z, qx, qy, qz, qw);
            if (RuleLog.IsOn()) RuleLog.Verbose($"NudgeRules.RotateYaw(from={current}, by={degrees:0.#}deg): returns {result}");
            return result;
        }
    }
}
