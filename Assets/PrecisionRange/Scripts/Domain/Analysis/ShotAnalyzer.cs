using System;
using System.Collections.Generic;
using System.Linq;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Domain.Analysis
{
    public static class ShotAnalyzer
    {
        public static ShotAnalysis Analyze(SessionSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            IReadOnlyList<ShotRecord> shots = snapshot.Shots;
            Vector2D[] hitPositions = shots
                .Where(shot => shot.IsHit)
                .Select(shot => shot.ImpactLocal.Value)
                .ToArray();

            Vector2D? meanPoint = null;
            double? meanRadius = null;
            double? averageFromCentre = null;
            if (hitPositions.Length > 0)
            {
                Vector2D sum = hitPositions.Aggregate(Vector2D.Zero, (total, point) => total + point);
                Vector2D mean = sum / hitPositions.Length;
                meanPoint = mean;
                meanRadius = hitPositions.Average(point => Vector2D.Distance(point, mean));
                averageFromCentre = hitPositions.Average(point => point.Magnitude);
            }

            int maximumPossible = snapshot.Settings.MaxShots * snapshot.Scenario.ScoringRules.MaximumPointsPerShot;

            return new ShotAnalysis(
                snapshot.TotalScore,
                maximumPossible,
                snapshot.ShotCount,
                snapshot.HitCount,
                snapshot.ShotCount == 0 ? 0d : snapshot.TotalScore / (double)snapshot.ShotCount,
                meanPoint,
                hitPositions.Length >= 2 ? ExtremeSpread(hitPositions) : (double?)null,
                meanRadius,
                averageFromCentre,
                CountZones(shots, snapshot.Scenario.ScoringRules.ZoneCount),
                FindBestShot(shots),
                AverageInterval(shots));
        }

        private static double ExtremeSpread(IReadOnlyList<Vector2D> points)
        {
            // O(n²) is fine: a session holds at most a handful of shots.
            double widest = 0d;
            for (int i = 0; i < points.Count; i++)
            {
                for (int j = i + 1; j < points.Count; j++)
                {
                    widest = Math.Max(widest, Vector2D.Distance(points[i], points[j]));
                }
            }

            return widest;
        }

        private static IReadOnlyList<int> CountZones(IEnumerable<ShotRecord> shots, int zoneCount)
        {
            var counts = new int[zoneCount + 1];
            foreach (ShotRecord shot in shots)
            {
                counts[shot.ZoneNumber]++;
            }

            return Array.AsReadOnly(counts);
        }

        private static ShotRecord FindBestShot(IEnumerable<ShotRecord> shots)
        {
            ShotRecord best = null;
            double bestDistance = double.MaxValue;
            foreach (ShotRecord shot in shots)
            {
                if (!shot.IsHit)
                {
                    continue;
                }

                double distance = shot.ImpactLocal.Value.Magnitude;
                if (distance < bestDistance)
                {
                    best = shot;
                    bestDistance = distance;
                }
            }

            return best;
        }

        private static double? AverageInterval(IReadOnlyList<ShotRecord> shots)
        {
            if (shots.Count < 2)
            {
                return null;
            }

            return (shots[shots.Count - 1].ElapsedSeconds - shots[0].ElapsedSeconds) / (shots.Count - 1);
        }
    }
}
