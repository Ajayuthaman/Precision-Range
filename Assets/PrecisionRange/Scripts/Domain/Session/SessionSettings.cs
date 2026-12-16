using System;

namespace PrecisionRange.Domain.Session
{
    public sealed class SessionSettings
    {
        public const double DefaultTimeLimitSeconds = 60d;
        public const int DefaultMaxShots = 10;

        public SessionSettings(double timeLimitSeconds, int maxShots)
        {
            if (double.IsNaN(timeLimitSeconds) || double.IsInfinity(timeLimitSeconds) || timeLimitSeconds <= 0d)
            {
                throw new ArgumentOutOfRangeException(nameof(timeLimitSeconds), "Time limit must be a positive finite number.");
            }

            if (maxShots < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(maxShots), "At least one shot must be allowed.");
            }

            TimeLimitSeconds = timeLimitSeconds;
            MaxShots = maxShots;
        }

        public double TimeLimitSeconds { get; }

        public int MaxShots { get; }

        public static SessionSettings CreateDefault() => new SessionSettings(DefaultTimeLimitSeconds, DefaultMaxShots);
    }
}
