using System;
using System.Globalization;
using MoveIt.Core;

namespace MoveIt.Features.Moves.Domain
{
    /// <summary>
    /// Where an object stands: position in metres (world space) and rotation as a quaternion. A plain value so the rules and the history stay free of
    /// Unity types (pure layer); the game adapter converts from / to Vector3 + Quaternion.
    /// </summary>
    internal readonly struct Pose : IEquatable<Pose>
    {
        internal float X { get; }
        internal float Y { get; }
        internal float Z { get; }
        internal float Qx { get; }
        internal float Qy { get; }
        internal float Qz { get; }
        internal float Qw { get; }

        internal Pose(float x, float y, float z, float qx, float qy, float qz, float qw)
        {
            X = x; Y = y; Z = z; Qx = qx; Qy = qy; Qz = qz; Qw = qw;
            // made often (every nudge / ghost frame): throttled, and only with the debug log on (rule 38)
            if (RuleLog.On) RuleLog.Every("Pose.ctor", 5d, $"Pose: made at ({x:0.###}, {y:0.###}, {z:0.###})");
        }

        /// <summary>A pose with no rotation (identity quaternion).</summary>
        internal static Pose At(float x, float y, float z) => new Pose(x, y, z, 0f, 0f, 0f, 1f);

        /// <summary>True when every component is a real number (no NaN / infinity): a pose read from a broken ZDO or a bad request is refused.</summary>
        internal bool IsFinite => Finite(X) && Finite(Y) && Finite(Z) && Finite(Qx) && Finite(Qy) && Finite(Qz) && Finite(Qw);

        /// <summary>Straight-line distance in metres to another pose (positions only).</summary>
        internal float DistanceTo(Pose other)
        {
            float dx = X - other.X, dy = Y - other.Y, dz = Z - other.Z;
            float metres = (float)Math.Sqrt(dx * dx + dy * dy + dz * dz);
            if (RuleLog.On) RuleLog.Every("Pose.DistanceTo", 5d, $"Pose.DistanceTo: {metres:0.###}m");
            return metres;
        }

        /// <summary>The same rotation, another position.</summary>
        internal Pose WithPosition(float x, float y, float z) => new Pose(x, y, z, Qx, Qy, Qz, Qw);

        /// <summary>Equal within 1 mm and 1e-4 per quaternion component (float noise of a ZDO round trip is not a change).</summary>
        public bool Equals(Pose other) =>
            Near(X, other.X, 0.001f) && Near(Y, other.Y, 0.001f) && Near(Z, other.Z, 0.001f) &&
            Near(Qx, other.Qx, 1e-4f) && Near(Qy, other.Qy, 1e-4f) && Near(Qz, other.Qz, 1e-4f) && Near(Qw, other.Qw, 1e-4f);

        public override bool Equals(object obj) => obj is Pose other && Equals(other);

        /// <summary>Hash of the position rounded to 1 cm (consistent with the tolerant Equals for poses that are not near a rounding edge).</summary>
        public override int GetHashCode() => (Round(X) * 397) ^ (Round(Y) * 17) ^ Round(Z);

        public override string ToString() => string.Format(CultureInfo.InvariantCulture, "({0:0.###}, {1:0.###}, {2:0.###} | {3:0.####}, {4:0.####}, {5:0.####}, {6:0.####})",
            X, Y, Z, Qx, Qy, Qz, Qw);

        static bool Finite(float v) => !float.IsNaN(v) && !float.IsInfinity(v);
        static bool Near(float a, float b, float tolerance) => Math.Abs(a - b) <= tolerance;
        static int Round(float v) => (int)Math.Round(v * 100f);
    }
}
