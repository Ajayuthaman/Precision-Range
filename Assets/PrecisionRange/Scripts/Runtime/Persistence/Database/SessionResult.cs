using System;
using System.Collections.Generic;
using System.Linq;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Persistence
{
    /// <summary>One row of the <c>sessions</c> table.</summary>
    public sealed class SessionResultRow
    {
        public Guid SessionId { get; set; }
        public string ShooterId { get; set; }
        public string ShooterName { get; set; }
        public string ScenarioName { get; set; }
        public double TargetDistanceMetres { get; set; }
        public DateTime StartedAtUtc { get; set; }
        public DateTime EndedAtUtc { get; set; }
        public double ActiveDurationSeconds { get; set; }
        public string EndReason { get; set; }
        public double TimeLimitSeconds { get; set; }
        public int MaxShots { get; set; }
        public int ShotCount { get; set; }
        public int HitCount { get; set; }
        public int TotalScore { get; set; }
    }

    /// <summary>One row of the <c>session_shots</c> table.</summary>
    public sealed class ShotResultRow
    {
        public int ShotNumber { get; set; }
        public Guid ShotId { get; set; }
        public double ElapsedSeconds { get; set; }
        public DateTime FiredAtUtc { get; set; }
        public bool IsHit { get; set; }
        public int ZoneNumber { get; set; }
        public int Points { get; set; }
    }

    /// <summary>
    /// The part of a session that goes to the database: totals and per-shot results only.
    /// Trajectories, aim positions and replay data stay in the local history file.
    /// </summary>
    public sealed class SessionResult
    {
        private SessionResult(SessionResultRow session, IReadOnlyList<ShotResultRow> shots)
        {
            Session = session;
            Shots = shots;
        }

        public SessionResultRow Session { get; }

        public IReadOnlyList<ShotResultRow> Shots { get; }

        public static SessionResult From(SessionSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            var session = new SessionResultRow
            {
                SessionId = snapshot.SessionId,
                ShooterId = snapshot.Shooter.ShooterId,
                ShooterName = snapshot.Shooter.DisplayName,
                ScenarioName = snapshot.Scenario.Name,
                TargetDistanceMetres = snapshot.Scenario.TargetDistanceMetres,
                StartedAtUtc = snapshot.StartedAtUtc,
                EndedAtUtc = snapshot.EndedAtUtc,
                ActiveDurationSeconds = snapshot.ActiveDurationSeconds,
                EndReason = snapshot.EndReason.ToString(),
                TimeLimitSeconds = snapshot.Settings.TimeLimitSeconds,
                MaxShots = snapshot.Settings.MaxShots,
                ShotCount = snapshot.ShotCount,
                HitCount = snapshot.HitCount,
                TotalScore = snapshot.TotalScore,
            };

            ShotResultRow[] shots = snapshot.Shots.Select(ToRow).ToArray();
            return new SessionResult(session, Array.AsReadOnly(shots));
        }

        private static ShotResultRow ToRow(ShotRecord shot) => new ShotResultRow
        {
            ShotNumber = shot.ShotNumber,
            ShotId = shot.ShotId,
            ElapsedSeconds = shot.ElapsedSeconds,
            FiredAtUtc = shot.FiredAtUtc,
            IsHit = shot.IsHit,
            ZoneNumber = shot.ZoneNumber,
            Points = shot.Points,
        };
    }
}
