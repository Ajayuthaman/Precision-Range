using PrecisionRange.Domain.Geometry;

namespace PrecisionRange.Domain.Shots
{
    /// <summary>One sampled position along a bullet's flight.</summary>
    public readonly struct TrajectoryPoint
    {
        public TrajectoryPoint(double timeOffsetSeconds, Vector3D position)
        {
            TimeOffsetSeconds = timeOffsetSeconds;
            Position = position;
        }

        /// <summary>Seconds since the shot left the muzzle.</summary>
        public double TimeOffsetSeconds { get; }

        /// <summary>World position in metres.</summary>
        public Vector3D Position { get; }
    }
}
