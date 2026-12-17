using System;
using System.Collections.Generic;
using PrecisionRange.Domain.Geometry;

namespace PrecisionRange.Domain.Shots
{
    /// <summary>One recorded shot within a session. Immutable once created.</summary>
    public sealed class ShotRecord
    {
        public ShotRecord(
            Guid shotId,
            Guid sessionId,
            int shotNumber,
            double elapsedSeconds,
            DateTime firedAtUtc,
            MousePosition mousePosition,
            ShotOutcome outcome,
            bool wasScoped = false)
        {
            if (shotNumber < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(shotNumber), "Shot numbers start at 1.");
            }

            if (elapsedSeconds < 0d)
            {
                throw new ArgumentOutOfRangeException(nameof(elapsedSeconds), "Elapsed time must not be negative.");
            }

            ShotId = shotId;
            SessionId = sessionId;
            ShotNumber = shotNumber;
            ElapsedSeconds = elapsedSeconds;
            FiredAtUtc = firedAtUtc;
            MousePosition = mousePosition;
            Outcome = outcome ?? throw new ArgumentNullException(nameof(outcome));
            WasScoped = wasScoped;
        }

        public Guid ShotId { get; }

        public Guid SessionId { get; }

        /// <summary>Position in firing order, starting at 1.</summary>
        public int ShotNumber { get; }

        /// <summary>Active session time (excluding pauses) when the shot was fired.</summary>
        public double ElapsedSeconds { get; }

        public DateTime FiredAtUtc { get; }

        public MousePosition MousePosition { get; }

        public ShotOutcome Outcome { get; }

        /// <summary>Whether the shot was fired looking through the scope; replay uses it to show the same view.</summary>
        public bool WasScoped { get; }

        public IReadOnlyList<TrajectoryPoint> Trajectory => Outcome.Trajectory;

        public bool HasImpact => Outcome.ImpactPoint.HasValue;

        public Vector2D? ImpactLocal => Outcome.ImpactLocal;

        public bool IsHit => Outcome.Score.IsInScoringArea;

        public int ZoneNumber => Outcome.Score.ZoneNumber;

        public int Points => Outcome.Score.Points;
    }
}
