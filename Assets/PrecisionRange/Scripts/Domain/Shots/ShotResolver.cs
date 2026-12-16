using System;
using PrecisionRange.Domain.Ballistics;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Scoring;

namespace PrecisionRange.Domain.Shots
{
    /// <summary>Turns an aim point into a fully resolved shot: ballistic path, impact and score.</summary>
    public sealed class ShotResolver
    {
        private readonly BallisticSimulator _simulator;
        private readonly TargetPlane _target;
        private readonly ScoringRules _scoringRules;

        public ShotResolver(BallisticSimulator simulator, TargetPlane target, ScoringRules scoringRules)
        {
            _simulator = simulator ?? throw new ArgumentNullException(nameof(simulator));
            _target = target ?? throw new ArgumentNullException(nameof(target));
            _scoringRules = scoringRules ?? throw new ArgumentNullException(nameof(scoringRules));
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
            return new ShotOutcome(aimPoint, flight.Path, flight.FlightTimeSeconds, impactWorld, impactLocal, score);
        }
    }
}
