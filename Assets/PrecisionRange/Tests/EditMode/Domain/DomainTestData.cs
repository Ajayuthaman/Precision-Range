using System;
using System.Collections.Generic;
using PrecisionRange.Domain.Ballistics;
using PrecisionRange.Domain.Geometry;
using PrecisionRange.Domain.Scoring;
using PrecisionRange.Domain.Session;
using PrecisionRange.Domain.Shots;

namespace PrecisionRange.Tests.EditMode.Domain
{
    /// <summary>Builders for deterministic domain test data.</summary>
    internal static class DomainTestData
    {
        public const double TargetDistance = 10d;

        public static readonly DateTime StartTimeUtc = new DateTime(2026, 1, 1, 9, 0, 0, DateTimeKind.Utc);

        public static readonly MousePosition AnyMouse = new MousePosition(new Vector2D(960, 540), new Vector2D(0.5, 0.5));

        public static ScoringRules Rules { get; } = ScoringRules.CreateDefault();

        public static RangeScenario Scenario { get; } =
            new RangeScenario("Test range", TargetDistance, Rules, BallisticSettings.CreateDefault());

        /// <summary>Target centred at (0, 1, 10) facing a shooter who looks along +Z.</summary>
        public static TargetPlane CreateTargetPlane() =>
            new TargetPlane(new Vector3D(0d, 1d, TargetDistance), new Vector3D(0d, 0d, -1d), Vector3D.Up);

        /// <summary>A shot that landed at the given target-local position (metres) and was scored with the default rules.</summary>
        public static ShotOutcome OutcomeAt(double x, double y)
        {
            var local = new Vector2D(x, y);
            var world = new Vector3D(x, 1d + y, TargetDistance);
            var path = new[]
            {
                new TrajectoryPoint(0d, new Vector3D(0d, 1d, 0d)),
                new TrajectoryPoint(0.03d, world),
            };
            return new ShotOutcome(world, path, 0.03d, world, local, Rules.Score(local));
        }

        /// <summary>A shot that never reached the target plane.</summary>
        public static ShotOutcome OutcomeWithoutImpact()
        {
            var aim = new Vector3D(0d, 50d, TargetDistance);
            var path = new[]
            {
                new TrajectoryPoint(0d, new Vector3D(0d, 1d, 0d)),
                new TrajectoryPoint(2d, new Vector3D(0d, 30d, 5d)),
            };
            return new ShotOutcome(aim, path, 2d, null, null, ZoneScore.Outside);
        }

        public static SessionRecorder CreateRecorder(SessionSettings settings = null)
        {
            var clock = new ManualUtcClock(StartTimeUtc);
            var ids = new SequentialIds();
            return new SessionRecorder(
                settings ?? SessionSettings.CreateDefault(),
                ShooterIdentity.CreatePlaceholder(),
                Scenario,
                clock.Now,
                ids.Next);
        }

        /// <summary>Builds a completed snapshot directly from target-local impact positions (null = no impact), fired 2 s apart.</summary>
        public static SessionSnapshot CreateSnapshot(params Vector2D?[] impacts)
        {
            var sessionId = new Guid("11111111-1111-1111-1111-111111111111");
            var shots = new List<ShotRecord>();
            for (int i = 0; i < impacts.Length; i++)
            {
                ShotOutcome outcome = impacts[i].HasValue
                    ? OutcomeAt(impacts[i].Value.X, impacts[i].Value.Y)
                    : OutcomeWithoutImpact();
                shots.Add(new ShotRecord(Guid.NewGuid(), sessionId, i + 1, 2d * (i + 1), StartTimeUtc.AddSeconds(2d * (i + 1)), AnyMouse, outcome));
            }

            return new SessionSnapshot(
                sessionId,
                ShooterIdentity.CreatePlaceholder(),
                Scenario,
                SessionSettings.CreateDefault(),
                StartTimeUtc,
                StartTimeUtc.AddSeconds(30d),
                30d,
                SessionEndReason.EndedByShooter,
                shots);
        }

        public sealed class ManualUtcClock
        {
            private DateTime _now;

            public ManualUtcClock(DateTime start) => _now = start;

            public DateTime Now() => _now;

            public void Advance(double seconds) => _now = _now.AddSeconds(seconds);
        }

        public sealed class SequentialIds
        {
            private int _next = 1;

            public Guid Next() => new Guid(_next++, 0, 0, new byte[8]);
        }
    }
}
