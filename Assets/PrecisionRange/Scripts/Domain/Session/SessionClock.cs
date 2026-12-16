using System;

namespace PrecisionRange.Domain.Session
{
    /// <summary>
    /// Active session time. It only moves when advanced explicitly, so pausing is simply "not advancing"
    /// and the clock can be tested without a game loop.
    /// </summary>
    public sealed class SessionClock
    {
        public SessionClock(double limitSeconds)
        {
            if (double.IsNaN(limitSeconds) || double.IsInfinity(limitSeconds) || limitSeconds <= 0d)
            {
                throw new ArgumentOutOfRangeException(nameof(limitSeconds), "Time limit must be a positive finite number.");
            }

            LimitSeconds = limitSeconds;
        }

        public double LimitSeconds { get; }

        public double ElapsedSeconds { get; private set; }

        public double RemainingSeconds => Math.Max(0d, LimitSeconds - ElapsedSeconds);

        public bool IsExpired => ElapsedSeconds >= LimitSeconds;

        /// <summary>Adds time, clamped so elapsed never passes the limit. Returns the time actually added.</summary>
        public double Advance(double deltaSeconds)
        {
            if (double.IsNaN(deltaSeconds) || deltaSeconds < 0d)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaSeconds), "Delta time must be zero or positive.");
            }

            double previous = ElapsedSeconds;
            ElapsedSeconds = Math.Min(LimitSeconds, ElapsedSeconds + deltaSeconds);
            return ElapsedSeconds - previous;
        }

        public void Reset() => ElapsedSeconds = 0d;
    }
}
