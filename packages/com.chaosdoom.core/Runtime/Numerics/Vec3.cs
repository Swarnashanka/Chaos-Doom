#nullable enable
using System;

namespace ChaosDoom.Core.Numerics
{
    /// <summary>
    /// Minimal 3D vector used by the authoritative simulation. Deliberately not
    /// UnityEngine.Vector3 so the same math runs in unit tests and on a headless
    /// server. All members are allocation-free value types.
    /// </summary>
    public readonly struct Vec3 : IEquatable<Vec3>
    {
        public float X { get; }
        public float Y { get; }
        public float Z { get; }

        public Vec3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static readonly Vec3 Zero = new(0f, 0f, 0f);
        public static readonly Vec3 Up = new(0f, 1f, 0f);

        public float SqrMagnitude => X * X + Y * Y + Z * Z;
        public float Magnitude => MathF.Sqrt(SqrMagnitude);
        public bool IsFinite => IsFiniteComponent(X) && IsFiniteComponent(Y) && IsFiniteComponent(Z);

        public Vec3 Normalized
        {
            get
            {
                float magnitude = Magnitude;
                return magnitude < 1e-6f ? Zero : this / magnitude;
            }
        }

        public static Vec3 operator +(Vec3 a, Vec3 b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static Vec3 operator -(Vec3 a, Vec3 b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static Vec3 operator -(Vec3 a) => new(-a.X, -a.Y, -a.Z);
        public static Vec3 operator *(Vec3 a, float scalar) => new(a.X * scalar, a.Y * scalar, a.Z * scalar);
        public static Vec3 operator *(float scalar, Vec3 a) => a * scalar;
        public static Vec3 operator /(Vec3 a, float scalar)
        {
            if (scalar == 0f) throw new DivideByZeroException("Cannot divide a Vec3 by zero.");
            return new Vec3(a.X / scalar, a.Y / scalar, a.Z / scalar);
        }

        public static float Dot(Vec3 a, Vec3 b) => a.X * b.X + a.Y * b.Y + a.Z * b.Z;

        public static float Distance(Vec3 a, Vec3 b) => (a - b).Magnitude;
        public static float SqrDistance(Vec3 a, Vec3 b) => (a - b).SqrMagnitude;

        public static Vec3 Lerp(Vec3 a, Vec3 b, float t)
        {
            float clamped = GameMath.Clamp01(t);
            return new Vec3(
                a.X + (b.X - a.X) * clamped,
                a.Y + (b.Y - a.Y) * clamped,
                a.Z + (b.Z - a.Z) * clamped);
        }

        public static Vec3 MoveTowards(Vec3 current, Vec3 target, float maxDelta)
        {
            if (maxDelta < 0f) throw new ArgumentOutOfRangeException(nameof(maxDelta));

            Vec3 delta = target - current;
            float distance = delta.Magnitude;
            if (distance <= maxDelta || distance < 1e-6f) return target;
            return current + delta / distance * maxDelta;
        }

        /// <summary>
        /// Flattens to the XZ plane and normalizes. Used for ground movement so a
        /// steep aim angle never eats horizontal speed.
        /// </summary>
        public Vec3 FlattenedXZ => new Vec3(X, 0f, Z).Normalized;

        /// <summary>Converts yaw/pitch degrees into a unit aim direction (Unity-style: +Z forward).</summary>
        public static Vec3 FromYawPitch(float yawDegrees, float pitchDegrees)
        {
            float yaw = yawDegrees * (MathF.PI / 180f);
            float pitch = pitchDegrees * (MathF.PI / 180f);
            float cosPitch = MathF.Cos(pitch);
            return new Vec3(
                MathF.Sin(yaw) * cosPitch,
                MathF.Sin(pitch),
                MathF.Cos(yaw) * cosPitch);
        }

        public bool Equals(Vec3 other) => X == other.X && Y == other.Y && Z == other.Z;
        public override bool Equals(object? obj) => obj is Vec3 other && Equals(other);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = BitConverter.SingleToInt32Bits(X);
                hash = hash * 31 + BitConverter.SingleToInt32Bits(Y);
                hash = hash * 31 + BitConverter.SingleToInt32Bits(Z);
                return hash;
            }
        }

        public static bool operator ==(Vec3 left, Vec3 right) => left.Equals(right);
        public static bool operator !=(Vec3 left, Vec3 right) => !left.Equals(right);

        public override string ToString() => $"({X:0.###}, {Y:0.###}, {Z:0.###})";

        private static bool IsFiniteComponent(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
