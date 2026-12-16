using System;
using System.Collections.Generic;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Domain.Ballistics
{
    /// <summary>
    /// Point-mass projectile simulation with gravity and quadratic drag.
    /// The whole flight is computed at the moment of firing, so a shot's outcome never depends on frame rate,
    /// pausing or the session ending while the bullet is still "in the air".
    /// </summary>
    public sealed class BallisticSimulator
    {
        // Each iteration removes almost all of the remaining error because drop is small relative to range;
        // six iterations reach sub-micrometre accuracy at practical distances.
        private const int ZeroingIterations = 6;
        private const double ZeroingTolerance = 1e-7;

        private readonly BallisticSettings _settings;
        private readonly Vector3D _gravity;

        public BallisticSimulator(BallisticSettings settings)
        {
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
            _gravity = new Vector3D(0d, -settings.Gravity, 0d);
        }

        public BallisticSettings Settings => _settings;

        /// <summary>
        /// Finds the launch direction whose trajectory passes through <paramref name="aimPoint"/>,
        /// i.e. the sight is zeroed at the aim point's distance, the way a real sighted rifle is set up.
        /// The bullet therefore rises above the line of sight and falls back onto it at the aim point.
        /// </summary>
        public Vector3D SolveLaunchDirection(Vector3D muzzle, Vector3D aimPoint)
        {
            Vector3D lineOfSight = aimPoint - muzzle;
            if (lineOfSight.Magnitude < 1e-6)
            {
                throw new ArgumentException("Aim point must be away from the muzzle.", nameof(aimPoint));
            }

            Vector3D sightDirection = lineOfSight.Normalized;
            Vector3D upHint = Math.Abs(Vector3D.Dot(sightDirection, Vector3D.Up)) > 0.99d ? Vector3D.Forward : Vector3D.Up;
            var zeroPlane = new TargetPlane(aimPoint, -sightDirection, upHint);

            Vector3D correctedTarget = aimPoint;
            Vector3D direction = sightDirection;
            for (int i = 0; i < ZeroingIterations; i++)
            {
                BallisticFlight flight = Fly(muzzle, direction, zeroPlane);
                if (!flight.HasImpact)
                {
                    // Out of range within the flight-time limit; keep the best direction found so far.
                    break;
                }

                Vector3D error = aimPoint - flight.ImpactPoint.Value;
                if (error.Magnitude < ZeroingTolerance)
                {
                    break;
                }

                correctedTarget += error;
                direction = (correctedTarget - muzzle).Normalized;
            }

            return direction;
        }

        public BallisticFlight Fly(Vector3D muzzle, Vector3D launchDirection, TargetPlane target)
        {
            if (target == null)
            {
                throw new ArgumentNullException(nameof(target));
            }

            Vector3D direction = launchDirection.Normalized;
            if (direction == Vector3D.Zero)
            {
                throw new ArgumentException("Launch direction must have a non-zero length.", nameof(launchDirection));
            }

            double timeStep = _settings.TimeStep;
            int maxSteps = (int)Math.Ceiling(_settings.MaxFlightTime / timeStep);
            var path = new List<TrajectoryPoint>(Math.Min(maxSteps + 2, 512)) { new TrajectoryPoint(0d, muzzle) };

            Vector3D position = muzzle;
            Vector3D velocity = direction * _settings.MuzzleVelocity;
            double previousDistance = target.SignedDistance(position);
            double time = 0d;

            for (int step = 1; step <= maxSteps; step++)
            {
                // Semi-implicit Euler: update velocity first, then position. Stable and accurate enough at 0.5 ms steps.
                Vector3D acceleration = _gravity - (velocity * (_settings.DragCoefficient * velocity.Magnitude));
                velocity += acceleration * timeStep;
                Vector3D nextPosition = position + (velocity * timeStep);
                double nextDistance = target.SignedDistance(nextPosition);

                if (previousDistance > 0d && nextDistance <= 0d)
                {
                    // Crossed the plane during this step: interpolate the exact crossing point and time.
                    double fraction = previousDistance / (previousDistance - nextDistance);
                    Vector3D impact = Vector3D.Lerp(position, nextPosition, fraction);
                    double impactTime = time + (timeStep * fraction);
                    path.Add(new TrajectoryPoint(impactTime, impact));
                    return new BallisticFlight(Downsample(path, _settings.TrajectorySampleCount), impactTime, impact);
                }

                time += timeStep;
                position = nextPosition;
                previousDistance = nextDistance;
                path.Add(new TrajectoryPoint(time, position));
            }

            return new BallisticFlight(Downsample(path, _settings.TrajectorySampleCount), time, null);
        }

        /// <summary>Keeps evenly spaced samples, always including the first and last point.</summary>
        private static IReadOnlyList<TrajectoryPoint> Downsample(List<TrajectoryPoint> points, int maxCount)
        {
            if (points.Count <= maxCount)
            {
                return Array.AsReadOnly(points.ToArray());
            }

            var samples = new TrajectoryPoint[maxCount];
            double stride = (points.Count - 1) / (double)(maxCount - 1);
            for (int i = 0; i < maxCount; i++)
            {
                int index = (int)Math.Round(i * stride, MidpointRounding.AwayFromZero);
                samples[i] = points[Math.Min(index, points.Count - 1)];
            }

            samples[maxCount - 1] = points[points.Count - 1];
            return Array.AsReadOnly(samples);
        }
    }
}
