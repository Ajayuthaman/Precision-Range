using System.Collections.Generic;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Domain.Ballistics
{
    /// <summary>Result of simulating one bullet from the muzzle until it reaches the target plane or times out.</summary>
    public sealed class BallisticFlight
    {
        public BallisticFlight(IReadOnlyList<TrajectoryPoint> path, double flightTimeSeconds, Vector3D? impactPoint)
        {
            Path = path;
            FlightTimeSeconds = flightTimeSeconds;
            ImpactPoint = impactPoint;
        }

        public IReadOnlyList<TrajectoryPoint> Path { get; }

        public double FlightTimeSeconds { get; }

        /// <summary>World position where the path crossed the target plane, or null if it never did.</summary>
        public Vector3D? ImpactPoint { get; }

        public bool HasImpact => ImpactPoint.HasValue;
    }
}
