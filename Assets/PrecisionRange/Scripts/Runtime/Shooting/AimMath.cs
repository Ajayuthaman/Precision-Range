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
    }
}
