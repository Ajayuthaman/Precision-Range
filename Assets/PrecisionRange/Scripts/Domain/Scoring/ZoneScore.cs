namespace PrecisionRange.Domain.Scoring
{
    /// <summary>The scoring result for one impact.</summary>
    public readonly struct ZoneScore
    {
        /// <summary>Result for an impact outside every scoring ring, or a shot that never reached the target.</summary>
        public static readonly ZoneScore Outside = new ZoneScore(0, 0);

        public ZoneScore(int zoneNumber, int points)
        {
            ZoneNumber = zoneNumber;
            Points = points;
        }

        /// <summary>1 for the centre ring, increasing outwards; 0 when outside the scoring area.</summary>
        public int ZoneNumber { get; }

        public int Points { get; }

        public bool IsInScoringArea => ZoneNumber > 0;
    }
}
