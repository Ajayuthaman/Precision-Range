using PrecisionRange.Domain.Geometry;
using UnityEngine;

namespace PrecisionRange.Common
{
    /// <summary>Converts between Unity's float vectors and the domain's double-precision vectors (same axes).</summary>
    public static class DomainConversions
    {
        public static Vector3D ToDomain(this Vector3 value) => new Vector3D(value.x, value.y, value.z);

        public static Vector2D ToDomain(this Vector2 value) => new Vector2D(value.x, value.y);

        public static Vector3 ToUnity(this Vector3D value) => new Vector3((float)value.X, (float)value.Y, (float)value.Z);

        public static Vector2 ToUnity(this Vector2D value) => new Vector2((float)value.X, (float)value.Y);
    }
}
