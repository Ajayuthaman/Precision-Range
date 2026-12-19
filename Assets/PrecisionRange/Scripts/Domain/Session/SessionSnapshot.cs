using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using PrecisionRange.Domain.Scoring;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Domain.Session
{
    /// <summary>
    /// Immutable record of a completed session. This is the single source of truth for results, analysis,
    /// replay, local history, database persistence and reports; none of them keep their own copy of the totals.
    /// </summary>
    public sealed class SessionSnapshot
    {
        public SessionSnapshot(
            Guid sessionId,
            ShooterIdentity shooter,
            RangeScenario scenario,
            SessionSettings settings,
            DateTime startedAtUtc,
            DateTime endedAtUtc,
            double activeDurationSeconds,
            SessionEndReason endReason,
            IEnumerable<ShotRecord> shots)
        {
            if (sessionId == Guid.Empty)
            {
                throw new ArgumentException("Session id is required.", nameof(sessionId));
            }

            if (shots == null)
            {
                throw new ArgumentNullException(nameof(shots));
            }

            if (endReason == SessionEndReason.None)
            {
                throw new ArgumentException("A completed session needs an end reason.", nameof(endReason));
            }

            if (endedAtUtc < startedAtUtc)
            {
                throw new ArgumentException("Session cannot end before it starts.", nameof(endedAtUtc));
            }

            if (double.IsNaN(activeDurationSeconds) || activeDurationSeconds < 0d)
            {
                throw new ArgumentOutOfRangeException(nameof(activeDurationSeconds), "Duration must not be negative.");
            }

            SessionId = sessionId;
            Shooter = shooter ?? throw new ArgumentNullException(nameof(shooter));
            Scenario = scenario ?? throw new ArgumentNullException(nameof(scenario));
            Settings = settings ?? throw new ArgumentNullException(nameof(settings));

            ShotRecord[] shotArray = shots.ToArray();
            ValidateShots(sessionId, shotArray, settings, scenario.ScoringRules);
            if (endReason == SessionEndReason.ShotLimitReached && shotArray.Length != settings.MaxShots)
            {
                throw new ArgumentException($"Session ended at the shot limit but has {shotArray.Length} of {settings.MaxShots} shots.", nameof(endReason));
            }

            StartedAtUtc = startedAtUtc;
            EndedAtUtc = endedAtUtc;
            ActiveDurationSeconds = activeDurationSeconds;
            EndReason = endReason;
            Shots = Array.AsReadOnly(shotArray);
            TotalScore = shotArray.Sum(shot => shot.Points);
            HitCount = shotArray.Count(shot => shot.IsHit);
        }

        public Guid SessionId { get; }

        public ShooterIdentity Shooter { get; }

        public RangeScenario Scenario { get; }

        public SessionSettings Settings { get; }

        public DateTime StartedAtUtc { get; }

        public DateTime EndedAtUtc { get; }

        /// <summary>Session time excluding pauses.</summary>
        public double ActiveDurationSeconds { get; }

        public SessionEndReason EndReason { get; }

        public ReadOnlyCollection<ShotRecord> Shots { get; }

        /// <summary>Always derived from the shots, so it cannot disagree with them.</summary>
        public int TotalScore { get; }

        public int ShotCount => Shots.Count;

        public int HitCount { get; }

        public int MissCount => ShotCount - HitCount;

        // A snapshot can also be rebuilt from local history files, so it re-checks every invariant
        // instead of trusting that the data came from SessionRecorder.
        private static void ValidateShots(Guid sessionId, IReadOnlyList<ShotRecord> shots, SessionSettings settings, ScoringRules rules)
        {
            if (shots.Count > settings.MaxShots)
            {
                throw new ArgumentException($"Session has {shots.Count} shots but allows at most {settings.MaxShots}.", nameof(shots));
            }

            for (int i = 0; i < shots.Count; i++)
            {
                ShotRecord shot = shots[i];
                if (shot == null)
                {
                    throw new ArgumentException($"Shot at index {i} is null.", nameof(shots));
                }

                if (shot.SessionId != sessionId)
                {
                    throw new ArgumentException($"Shot {shot.ShotNumber} belongs to a different session.", nameof(shots));
                }

                if (shot.ShotNumber != i + 1)
                {
                    throw new ArgumentException($"Shots must be numbered 1..n in firing order; found {shot.ShotNumber} at position {i + 1}.", nameof(shots));
                }

                if (i > 0 && shot.ElapsedSeconds < shots[i - 1].ElapsedSeconds)
                {
                    throw new ArgumentException($"Shot {shot.ShotNumber} was fired earlier than the shot before it.", nameof(shots));
                }

                if (shot.ZoneNumber < 0 || shot.ZoneNumber > rules.ZoneCount)
                {
                    throw new ArgumentException($"Shot {shot.ShotNumber} has zone {shot.ZoneNumber}, which the scoring rules do not define.", nameof(shots));
                }

                int expectedPoints = shot.ZoneNumber == 0 ? 0 : rules.Zones[shot.ZoneNumber - 1].Points;
                if (shot.Points != expectedPoints)
                {
                    throw new ArgumentException($"Shot {shot.ShotNumber} scored {shot.Points} points but zone {shot.ZoneNumber} is worth {expectedPoints}.", nameof(shots));
                }
            }
        }
    }
}
