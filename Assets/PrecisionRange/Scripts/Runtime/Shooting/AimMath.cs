using UnityEngine;

namespace PrecisionRange.Shooting
{
    /// <summary>Camera projection maths used for aiming, kept separate from components so it can be unit tested.</summary>
    public static class AimMath
    {
        /// <summary>
        /// Direction, in the camera's local space, of the ray through a viewport point (0..1, origin bottom-left)
        /// for a perspective camera with the given vertical field of view and aspect ratio.
        /// </summary>
        public static Vector3 LocalViewportDirection(Vector2 viewport, float verticalFieldOfView, float aspect)
        {
            float halfHeight = Mathf.Tan(verticalFieldOfView * 0.5f * Mathf.Deg2Rad);
            var direction = new Vector3(
                ((viewport.x * 2f) - 1f) * halfHeight * aspect,
                ((viewport.y * 2f) - 1f) * halfHeight,
                1f);
            return direction.normalized;
        }

        /// <summary>Inverse of <see cref="LocalViewportDirection"/>: where a camera-space direction appears in the viewport.</summary>
        public static Vector2 LocalDirectionToViewport(Vector3 localDirection, float verticalFieldOfView, float aspect)
        {
            float halfHeight = Mathf.Tan(verticalFieldOfView * 0.5f * Mathf.Deg2Rad);
            float z = Mathf.Max(localDirection.z, 1e-6f);
            return new Vector2(
                (((localDirection.x / z) / (halfHeight * aspect)) + 1f) * 0.5f,
                (((localDirection.y / z) / halfHeight) + 1f) * 0.5f);
        }

        /// <summary>Turns a camera-space direction by an aim offset (x = degrees up, y = degrees right).</summary>
        public static Vector3 ApplyOffset(Vector3 localDirection, Vector2 offsetDegrees) =>
            Quaternion.Euler(-offsetDegrees.x, offsetDegrees.y, 0f) * localDirection;
    }
}
