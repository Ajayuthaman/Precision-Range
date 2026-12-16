namespace PrecisionRange.Domain.Scoring
{
    /// <summary>One ring of the circle target: every impact at or inside <see cref="OuterRadius"/> (and outside the previous ring) scores <see cref="Points"/>.</summary>
    public readonly struct ScoringZone
    {
        public ScoringZone(double outerRadius, int points)
        {
            OuterRadius = outerRadius;
            Points = points;
        }

        /// <summary>Outer radius of the ring in metres, measured from the target centre.</summary>
        public double OuterRadius { get; }

        public int Points { get; }
    }
}
