using System;

namespace PrecisionRange.Domain.Geometry
{
    /// <summary>
    /// The plane of the target face. Converts world positions to target-local coordinates in metres,
    /// where (0, 0) is the target centre, +X is right and +Y is up as seen by the shooter.
    /// </summary>
    public sealed class TargetPlane
    {
        private const double ParallelTolerance = 1e-9;

        /// <param name="centre">World position of the target centre.</param>
        /// <param name="normal">Direction the target face points (towards the shooter).</param>
        /// <param name="upHint">Approximate up direction of the target; it is made exactly perpendicular to the normal.</param>
        public TargetPlane(Vector3D centre, Vector3D normal, Vector3D upHint)
        {
            Vector3D unitNormal = normal.Normalized;
            if (unitNormal == Vector3D.Zero)
            {
                throw new ArgumentException("Target normal must have a non-zero length.", nameof(normal));
            }

            Vector3D projectedUp = upHint - (unitNormal * Vector3D.Dot(upHint, unitNormal));
            Vector3D unitUp = projectedUp.Normalized;
            if (unitUp == Vector3D.Zero)
            {
                throw new ArgumentException("Target up direction must not be parallel to the normal.", nameof(upHint));
            }

            Centre = centre;
            Normal = unitNormal;
            Up = unitUp;

            // With Y up and the normal facing the shooter, Cross(normal, up) yields the shooter's right
            // in Unity's left-handed frame (normal (0,0,-1), up (0,1,0) -> right (1,0,0)).
            Right = Vector3D.Cross(unitNormal, unitUp);
        }

        public Vector3D Centre { get; }

        public Vector3D Normal { get; }

        public Vector3D Up { get; }

        public Vector3D Right { get; }

        /// <summary>Positive on the shooter's side of the target, negative behind it.</summary>
        public double SignedDistance(Vector3D point) => Vector3D.Dot(point - Centre, Normal);

        public Vector2D ToLocal(Vector3D worldPoint)
        {
            Vector3D offset = worldPoint - Centre;
            return new Vector2D(Vector3D.Dot(offset, Right), Vector3D.Dot(offset, Up));
        }

        public Vector3D ToWorld(Vector2D localPoint) => Centre + (Right * localPoint.X) + (Up * localPoint.Y);

        /// <summary>Intersects a ray with the infinite target plane. Returns false for parallel rays or hits behind the origin.</summary>
        public bool TryIntersectRay(Vector3D origin, Vector3D direction, out Vector3D hitPoint)
        {
            hitPoint = Vector3D.Zero;
            double denominator = Vector3D.Dot(direction, Normal);
            if (Math.Abs(denominator) < ParallelTolerance)
            {
                return false;
            }

            double distanceAlongRay = Vector3D.Dot(Centre - origin, Normal) / denominator;
            if (distanceAlongRay < 0d)
            {
                return false;
            }

            hitPoint = origin + (direction * distanceAlongRay);
            return true;
        }
    }
}
