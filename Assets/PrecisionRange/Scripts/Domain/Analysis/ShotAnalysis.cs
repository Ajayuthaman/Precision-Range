using System.Collections.Generic;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Domain.Analysis
{
    /// <summary>
    /// Derived statistics for a completed session. Grouping measures (mean point of impact, spread, mean radius)
    /// use only shots inside the scoring area, so a single wild miss far off the target face doesn't distort them.
    /// Distances are in metres in target-local coordinates.
    /// </summary>
    public sealed class ShotAnalysis
    {
        public ShotAnalysis(
            int totalScore,
            int maximumPossibleScore,
            int shotCount,
            int hitCount,
            double averageScorePerShot,
            Vector2D? meanPointOfImpact,
            double? extremeSpread,
            double? meanRadius,
            double? averageDistanceFromCentre,
            IReadOnlyList<int> zoneShotCounts,
            ShotRecord bestShot,
            double? averageShotIntervalSeconds)
        {
            TotalScore = totalScore;
            MaximumPossibleScore = maximumPossibleScore;
            ShotCount = shotCount;
            HitCount = hitCount;
            AverageScorePerShot = averageScorePerShot;
            MeanPointOfImpact = meanPointOfImpact;
            ExtremeSpread = extremeSpread;
            MeanRadius = meanRadius;
            AverageDistanceFromCentre = averageDistanceFromCentre;
            ZoneShotCounts = zoneShotCounts;
            BestShot = bestShot;
            AverageShotIntervalSeconds = averageShotIntervalSeconds;
        }

        public int TotalScore { get; }

        /// <summary>Score if every allowed shot had hit the centre ring.</summary>
        public int MaximumPossibleScore { get; }

        public int ShotCount { get; }

        public int HitCount { get; }

        public int MissCount => ShotCount - HitCount;

        /// <summary>Hits divided by shots fired, 0..1; 0 when no shots were fired.</summary>
        public double HitRatio => ShotCount == 0 ? 0d : HitCount / (double)ShotCount;

        public double AverageScorePerShot { get; }

        /// <summary>Average position of all hits; null without hits.</summary>
        public Vector2D? MeanPointOfImpact { get; }

        /// <summary>Largest distance between any two hits; null with fewer than two hits.</summary>
        public double? ExtremeSpread { get; }

        /// <summary>Average distance of hits from their mean point of impact; null without hits.</summary>
        public double? MeanRadius { get; }

        /// <summary>Average distance of hits from the target centre; null without hits.</summary>
        public double? AverageDistanceFromCentre { get; }

        /// <summary>Index 0 = outside the scoring area (misses), index n = zone n.</summary>
        public IReadOnlyList<int> ZoneShotCounts { get; }

        /// <summary>Hit closest to the centre (earliest on ties); null without hits.</summary>
        public ShotRecord BestShot { get; }

        /// <summary>Average time between consecutive shots; null with fewer than two shots.</summary>
        public double? AverageShotIntervalSeconds { get; }
    }
}
