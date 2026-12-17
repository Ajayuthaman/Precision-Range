using System;
using System.Collections.Generic;
using System.Linq;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Scoring;

namespace PrecisionRange.Domain.Shots
{
    /// <summary>Physical result of one shot: where it was aimed, the path it took, where it landed and what it scored.</summary>
    public sealed class ShotOutcome
    {
        public ShotOutcome(
            Vector3D aimPoint,
            IEnumerable<TrajectoryPoint> trajectory,
            double flightTimeSeconds,
            Vector3D? impactPoint,
            Vector2D? impactLocal,
            ZoneScore score)
        {
            if (trajectory == null)
            {
                throw new ArgumentNullException(nameof(trajectory));
            }

            if (impactPoint.HasValue != impactLocal.HasValue)
            {
                throw new ArgumentException("World and target-local impact positions must both be set or both be empty.");
            }

            if (!impactPoint.HasValue && score.IsInScoringArea)
            {
                throw new ArgumentException("A shot without an impact cannot score.", nameof(score));
            }

            AimPoint = aimPoint;
            Trajectory = Array.AsReadOnly(trajectory.ToArray());
            FlightTimeSeconds = flightTimeSeconds;
            ImpactPoint = impactPoint;
            ImpactLocal = impactLocal;
            Score = score;
        }

        /// <summary>World point under the cursor on the target plane.</summary>
        public Vector3D AimPoint { get; }

        public IReadOnlyList<TrajectoryPoint> Trajectory { get; }

        public double FlightTimeSeconds { get; }

        /// <summary>World position where the bullet reached the target plane; null if it never did.</summary>
        public Vector3D? ImpactPoint { get; }

        /// <summary>Impact in target-local metres, (0, 0) = centre; null if the bullet never reached the target plane.</summary>
        public Vector2D? ImpactLocal { get; }

        public ZoneScore Score { get; }

        /// <summary>
        /// Where the bullet came to rest: the target board for shots that hit it, otherwise the backstop, a wall or
        /// the floor. This is the last point of the recorded path.
        /// </summary>
        public Vector3D StopPoint => Trajectory.Count > 0 ? Trajectory[Trajectory.Count - 1].Position : ImpactPoint ?? AimPoint;
    }
}
