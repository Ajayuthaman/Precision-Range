using System;
using PrecisionRange.Domain.Ballistics;
using PrecisionRange.Domain.Scoring;

namespace PrecisionRange.Domain.Session
{
    /// <summary>Static description of the shooting scenario: target distance, scoring rings and ammunition model.</summary>
    public sealed class RangeScenario
    {
        public RangeScenario(string name, double targetDistanceMetres, ScoringRules scoringRules, BallisticSettings ballistics)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new ArgumentException("Scenario name is required.", nameof(name));
            }

            if (double.IsNaN(targetDistanceMetres) || double.IsInfinity(targetDistanceMetres) || targetDistanceMetres <= 0d)
            {
                throw new ArgumentOutOfRangeException(nameof(targetDistanceMetres), "Target distance must be a positive finite number.");
            }

            Name = name.Trim();
            TargetDistanceMetres = targetDistanceMetres;
            ScoringRules = scoringRules ?? throw new ArgumentNullException(nameof(scoringRules));
            Ballistics = ballistics ?? throw new ArgumentNullException(nameof(ballistics));
        }

        public string Name { get; }

        public double TargetDistanceMetres { get; }

        public ScoringRules ScoringRules { get; }

        public BallisticSettings Ballistics { get; }
    }
}
