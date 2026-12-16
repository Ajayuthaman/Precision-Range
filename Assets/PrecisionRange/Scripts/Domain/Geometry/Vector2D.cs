using System;
using System.Globalization;

namespace PrecisionRange.Domain.Geometry
{
    /// <summary>
    /// Immutable double-precision 2D vector. Used for target-local positions (metres) and screen positions.
    /// </summary>
    public readonly struct Vector2D : IEquatable<Vector2D>
    {
        public static readonly Vector2D Zero = new Vector2D(0d, 0d);

        public Vector2D(double x, double y)
        {
            X = x;
            Y = y;
        }

        public double X { get; }

        public double Y { get; }

        public double Magnitude => Math.Sqrt((X * X) + (Y * Y));

        public static double Distance(Vector2D a, Vector2D b) => (a - b).Magnitude;

        public static Vector2D operator +(Vector2D a, Vector2D b) => new Vector2D(a.X + b.X, a.Y + b.Y);

        public static Vector2D operator -(Vector2D a, Vector2D b) => new Vector2D(a.X - b.X, a.Y - b.Y);

        public static Vector2D operator *(Vector2D v, double scalar) => new Vector2D(v.X * scalar, v.Y * scalar);

        public static Vector2D operator /(Vector2D v, double scalar) => new Vector2D(v.X / scalar, v.Y / scalar);

        public static bool operator ==(Vector2D a, Vector2D b) => a.Equals(b);

        public static bool operator !=(Vector2D a, Vector2D b) => !a.Equals(b);

        public bool Equals(Vector2D other) => X.Equals(other.X) && Y.Equals(other.Y);

        public override bool Equals(object obj) => obj is Vector2D other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(X, Y);

        public override string ToString() =>
            string.Format(CultureInfo.InvariantCulture, "({0:F4}, {1:F4})", X, Y);
    }
}
