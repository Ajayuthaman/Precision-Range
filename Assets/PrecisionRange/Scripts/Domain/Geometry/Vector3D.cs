using System;
using System.Globalization;

namespace PrecisionRange.Domain.Geometry
{
    /// <summary>
    /// Immutable double-precision 3D vector. The domain follows Unity's axis convention (Y up) so values
    /// convert one-to-one with UnityEngine.Vector3, but double precision keeps ballistic integration stable.
    /// </summary>
    public readonly struct Vector3D : IEquatable<Vector3D>
    {
        public static readonly Vector3D Zero = new Vector3D(0d, 0d, 0d);
        public static readonly Vector3D Up = new Vector3D(0d, 1d, 0d);
        public static readonly Vector3D Forward = new Vector3D(0d, 0d, 1d);

        public Vector3D(double x, double y, double z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public double X { get; }

        public double Y { get; }

        public double Z { get; }

        public double SqrMagnitude => (X * X) + (Y * Y) + (Z * Z);

        public double Magnitude => Math.Sqrt(SqrMagnitude);

        /// <summary>Unit-length copy, or <see cref="Zero"/> when the vector has no length.</summary>
        public Vector3D Normalized
        {
            get
            {
                double magnitude = Magnitude;
                return magnitude > 1e-12 ? this / magnitude : Zero;
            }
        }

        public static double Dot(Vector3D a, Vector3D b) => (a.X * b.X) + (a.Y * b.Y) + (a.Z * b.Z);

        public static Vector3D Cross(Vector3D a, Vector3D b) => new Vector3D(
            (a.Y * b.Z) - (a.Z * b.Y),
            (a.Z * b.X) - (a.X * b.Z),
            (a.X * b.Y) - (a.Y * b.X));

        public static double Distance(Vector3D a, Vector3D b) => (a - b).Magnitude;

        public static Vector3D Lerp(Vector3D a, Vector3D b, double t) => a + ((b - a) * t);

        public static Vector3D operator +(Vector3D a, Vector3D b) => new Vector3D(a.X + b.X, a.Y + b.Y, a.Z + b.Z);

        public static Vector3D operator -(Vector3D a, Vector3D b) => new Vector3D(a.X - b.X, a.Y - b.Y, a.Z - b.Z);

        public static Vector3D operator -(Vector3D v) => new Vector3D(-v.X, -v.Y, -v.Z);

        public static Vector3D operator *(Vector3D v, double scalar) => new Vector3D(v.X * scalar, v.Y * scalar, v.Z * scalar);

        public static Vector3D operator /(Vector3D v, double scalar) => new Vector3D(v.X / scalar, v.Y / scalar, v.Z / scalar);

        public static bool operator ==(Vector3D a, Vector3D b) => a.Equals(b);

        public static bool operator !=(Vector3D a, Vector3D b) => !a.Equals(b);

        public bool Equals(Vector3D other) => X.Equals(other.X) && Y.Equals(other.Y) && Z.Equals(other.Z);

        public override bool Equals(object obj) => obj is Vector3D other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(X, Y, Z);

        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "({0:F4}, {1:F4}, {2:F4})", X, Y, Z);
    }
}
