using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using PrecisionRange.Domain.Geometry;

namespace PrecisionRange.Domain.Scoring
{
    /// <summary>
    /// Concentric scoring rings of the circle target, ordered from the centre outwards.
    /// An impact exactly on a ring boundary scores the inner (higher) ring.
    /// </summary>
    public sealed class ScoringRules
    {
        private readonly ScoringZone[] _zones;

        public ScoringRules(IEnumerable<ScoringZone> zones)
        {
            if (zones == null)
            {
                throw new ArgumentNullException(nameof(zones));
            }

            _zones = zones.ToArray();
            Validate(_zones);
            Zones = Array.AsReadOnly(_zones);
        }

        public ReadOnlyCollection<ScoringZone> Zones { get; }

        public int ZoneCount => _zones.Length;

        /// <summary>Radius of the whole scoring area in metres.</summary>
        public double TargetRadius => _zones[_zones.Length - 1].OuterRadius;

        public int MaximumPointsPerShot => _zones.Max(zone => zone.Points);

        /// <summary>Five equal-width rings across a 0.5 m radius face, worth 10, 8, 6, 4 and 2 points.</summary>
        public static ScoringRules CreateDefault() => new ScoringRules(new[]
        {
            new ScoringZone(0.10, 10),
            new ScoringZone(0.20, 8),
            new ScoringZone(0.30, 6),
            new ScoringZone(0.40, 4),
            new ScoringZone(0.50, 2),
        });

        public ZoneScore Score(Vector2D targetLocalImpact) => ScoreRadialDistance(targetLocalImpact.Magnitude);

        public ZoneScore ScoreRadialDistance(double distanceFromCentre)
        {
            if (double.IsNaN(distanceFromCentre) || distanceFromCentre < 0d)
            {
                return ZoneScore.Outside;
            }

            for (int i = 0; i < _zones.Length; i++)
            {
                if (distanceFromCentre <= _zones[i].OuterRadius)
                {
                    return new ZoneScore(i + 1, _zones[i].Points);
                }
            }

            return ZoneScore.Outside;
        }

        private static void Validate(IReadOnlyList<ScoringZone> zones)
        {
            if (zones.Count == 0)
            {
                throw new ArgumentException("At least one scoring zone is required.", nameof(zones));
            }

            double previousRadius = 0d;
            for (int i = 0; i < zones.Count; i++)
            {
                ScoringZone zone = zones[i];
                if (double.IsNaN(zone.OuterRadius) || double.IsInfinity(zone.OuterRadius) || zone.OuterRadius <= previousRadius)
                {
                    throw new ArgumentException(
                        $"Zone {i + 1} radius must be finite and larger than the previous zone radius ({previousRadius}).",
                        nameof(zones));
                }

                if (zone.Points < 0)
                {
                    throw new ArgumentException($"Zone {i + 1} points must not be negative.", nameof(zones));
                }

                previousRadius = zone.OuterRadius;
            }
        }
    }
}
