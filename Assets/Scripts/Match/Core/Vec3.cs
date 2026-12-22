using System;

namespace Football.Match.Core
{
    /// <summary>Plain 3D vector for the match core. No UnityEngine dependency on purpose.</summary>
    public struct Vec3 : IEquatable<Vec3>
    {
        public float X;
        public float Y;
        public float Z;

        public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }

        public static readonly Vec3 Zero = new Vec3(0f, 0f, 0f);

        public static Vec3 operator +(Vec3 a, Vec3 b) { return new Vec3(a.X + b.X, a.Y + b.Y, a.Z + b.Z); }
        public static Vec3 operator -(Vec3 a, Vec3 b) { return new Vec3(a.X - b.X, a.Y - b.Y, a.Z - b.Z); }
        public static Vec3 operator *(Vec3 a, float s) { return new Vec3(a.X * s, a.Y * s, a.Z * s); }
        public static Vec3 operator *(float s, Vec3 a) { return a * s; }

        public float LengthSq { get { return X * X + Y * Y + Z * Z; } }
        public float Length { get { return MathF.Sqrt(LengthSq); } }

        public Vec3 Normalized
        {
            get
            {
                float l = Length;
                if (l <= 1e-6f) return Zero;
                return this * (1f / l);
            }
        }

        public static float Dot(Vec3 a, Vec3 b) { return a.X * b.X + a.Y * b.Y + a.Z * b.Z; }
        public static float Distance(Vec3 a, Vec3 b) { return (a - b).Length; }

        public bool Equals(Vec3 o) { return X == o.X && Y == o.Y && Z == o.Z; }
        public override bool Equals(object obj) { return obj is Vec3 && Equals((Vec3)obj); }
        public override int GetHashCode() { unchecked { int h = X.GetHashCode(); h = h * 397 ^ Y.GetHashCode(); h = h * 397 ^ Z.GetHashCode(); return h; } }
        public override string ToString() { return "(" + X.ToString("F2") + ", " + Y.ToString("F2") + ", " + Z.ToString("F2") + ")"; }
    }
}
