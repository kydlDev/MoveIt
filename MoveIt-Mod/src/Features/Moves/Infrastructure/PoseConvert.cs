using KydlCore.Common;
using MoveIt.Features.Moves.Domain;
using UnityEngine;
using Pose = MoveIt.Features.Moves.Domain.Pose;      // UnityEngine has a Pose too

namespace MoveIt.Features.Moves.Infrastructure
{
    /// <summary>Pose (pure) to / from Unity position + rotation, and to / from a ZPackage.</summary>
    internal static class PoseConvert
    {
        internal static Pose From(Vector3 p, Quaternion r)
        {
            var pose = new Pose(p.x, p.y, p.z, r.x, r.y, r.z, r.w);
            if (ModLog.IsDue("PoseConvert.From", 5d)) ModLog.Verbose($"PoseConvert.From: {pose}");
            return pose;
        }

        internal static Vector3 Position(Pose pose)
        {
            var v = new Vector3(pose.X, pose.Y, pose.Z);
            if (ModLog.IsDue("PoseConvert.Position", 5d)) ModLog.Verbose($"PoseConvert.Position: {v}");
            return v;
        }

        internal static Quaternion Rotation(Pose pose)
        {
            var q = new Quaternion(pose.Qx, pose.Qy, pose.Qz, pose.Qw);
            if (ModLog.IsDue("PoseConvert.Rotation", 5d)) ModLog.Verbose($"PoseConvert.Rotation: {q}");
            return q;
        }

        internal static void Write(ZPackage pkg, Pose pose)
        {
            pkg.Write(Position(pose));
            pkg.Write(Rotation(pose));
            if (ModLog.IsDue("PoseConvert.Write", 5d)) ModLog.Verbose($"PoseConvert.Write: {pose}");
        }

        internal static Pose Read(ZPackage pkg)
        {
            Vector3 p = pkg.ReadVector3();
            Quaternion r = pkg.ReadQuaternion();
            Pose pose = From(p, r);
            if (ModLog.IsDue("PoseConvert.Read", 5d)) ModLog.Verbose($"PoseConvert.Read: {pose}");
            return pose;
        }
    }
}
