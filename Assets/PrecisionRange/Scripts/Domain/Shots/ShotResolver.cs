using System;
using System.Collections.Generic;
using PrecisionRange.Domain.Ballistics;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Scoring;

namespace PrecisionRange.Domain.Shots
{
    /// <summary>
    /// Turns an aim point into a fully resolved shot: ballistic path, impact and score. The impact and score are
    /// always taken where the bullet crosses the target face; a bullet that misses the board flies on until it
    /// hits the backstop, a wall or the floor, and its recorded path ends there.
    /// </summary>
    public sealed class ShotResolver
    {
        private readonly BallisticSimulator _simulator;
        private readonly TargetPlane _target;
        private readonly ScoringRules _scoringRules;
        private readonly RangeEnclosure _enclosure;
        private readonly TargetPlane _backstop;

        /// <param name="enclosure">Optional surroundings; without it every path ends at the target plane.</param>
        public ShotResolver(BallisticSimulator simulator, TargetPlane target, ScoringRules scoringRules, RangeEnclosure enclosure = null)
        {
            _simulator = simulator ?? throw new ArgumentNullException(nameof(simulator));
            _target = target ?? throw new ArgumentNullException(nameof(target));
            _scoringRules = scoringRules ?? throw new ArgumentNullException(nameof(scoringRules));
            _enclosure = enclosure;
            _backstop = enclosure?.CreateBackstopPlane(target);
        }

        public ShotOutcome Resolve(Vector3D muzzle, Vector3D aimPoint)
        {
            Vector3D launchDirection = _simulator.SolveLaunchDirection(muzzle, aimPoint);
            BallisticFlight flight = _simulator.Fly(muzzle, launchDirection, _target);

            if (!flight.HasImpact)
            {
                return new ShotOutcome(aimPoint, flight.Path, flight.FlightTimeSeconds, null, null, ZoneScore.Outside);
            }

            Vector3D impactWorld = flight.ImpactPoint.Value;
            Vector2D impactLocal = _target.ToLocal(impactWorld);
            ZoneScore score = _scoringRules.Score(impactLocal);

            if (_enclosure != null && !_enclosure.BoardContains(impactLocal))
            {
                // Passed beside the board: follow the same launch on to wherever the bullet really stops.
                BallisticFlight onward = _simulator.Fly(muzzle, launchDirection, _backstop);
                IReadOnlyList<TrajectoryPoint> path = _enclosure.ClipToLane(onward.Path, _target);
                double stopTime = path[path.Count - 1].TimeOffsetSeconds;
                return new ShotOutcome(aimPoint, path, stopTime, impactWorld, impactLocal, score);
            }

            return new ShotOutcome(aimPoint, flight.Path, flight.FlightTimeSeconds, impactWorld, impactLocal, score);
        }
    }
}
